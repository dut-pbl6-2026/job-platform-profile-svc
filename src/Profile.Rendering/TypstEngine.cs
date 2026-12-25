using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Profile.Rendering;

/// <summary>
/// Runs one Typst compilation in a throwaway root: curated fonts only, no packages, no network
/// proxy, a timeout, size limits and a cap on concurrent processes.
/// </summary>
public sealed partial class TypstEngine(TypstRendererOptions options) : IDisposable
{
    // Nothing listens here, so a template that imports a package cannot download it.
    private const string BlackholeProxy = "http://127.0.0.1:9";

    private static readonly string[] PassedThroughVariables = ["PATH", "SystemRoot", "TEMP", "TMP", "TMPDIR"];

    private readonly SemaphoreSlim _slots = new(options.MaxConcurrency, options.MaxConcurrency);

    [GeneratedRegex("^[a-z][a-z0-9-]{1,48}$", RegexOptions.CultureInvariant)]
    private static partial Regex TemplateCodePattern();

    public async Task<byte[]> CompileAsync(
        string templateCode,
        string locale,
        string format,
        ReadOnlyMemory<byte> data,
        string? styleJson,
        CancellationToken cancellationToken)
    {
        if (!TemplateCodePattern().IsMatch(templateCode))
            throw new TypstException(TypstFailure.InvalidRequest, "Invalid template code.");

        if (locale is not ("vi" or "en"))
            throw new TypstException(TypstFailure.InvalidRequest, "Unsupported CV locale.");

        if (format is not (RenderFormats.Pdf or RenderFormats.Svg))
            throw new TypstException(TypstFailure.InvalidRequest, "Unsupported output format.");

        var entryRelative = Path.Combine(templateCode, locale + ".typ");
        if (!File.Exists(Path.Combine(options.TemplateRoot, entryRelative)))
            throw new TypstException(TypstFailure.InvalidRequest, $"Template '{templateCode}/{locale}' was not found.");

        if (data.Length > options.MaxInputBytes)
            throw new TypstException(TypstFailure.InputTooLarge, "CV data exceeds the render input limit.");

        var style = RequireObject(styleJson);

        if (!await _slots.WaitAsync(options.QueueTimeout, cancellationToken))
            throw new TypstException(TypstFailure.Unavailable, "All render slots are busy.");

        try
        {
            return await CompileInSandboxAsync(entryRelative, format, data, style, cancellationToken);
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>Fails when the executable or the templates are missing.</summary>
    public async Task VerifyAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(options.TemplateRoot))
            throw new TypstException(TypstFailure.Unavailable, $"Template root '{options.TemplateRoot}' was not found.");

        Directory.CreateDirectory(options.WorkRoot);
        await RunTypstAsync(["--version"], options.WorkRoot, cancellationToken);
    }

    public void Dispose() => _slots.Dispose();

    private async Task<byte[]> CompileInSandboxAsync(
        string entryRelative,
        string format,
        ReadOnlyMemory<byte> data,
        string style,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(options.WorkRoot);
        var workDir = Path.Combine(Path.GetFullPath(options.WorkRoot), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);

        try
        {
            var templates = Path.Combine(workDir, "templates");
            CopyTemplates(options.TemplateRoot, templates);
            await File.WriteAllBytesAsync(Path.Combine(workDir, "cv.json"), data, cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(workDir, "style.json"), style, cancellationToken);

            var output = Path.Combine(workDir, "cv." + format);
            var packages = Path.Combine(workDir, "packages");
            Directory.CreateDirectory(packages);

            var arguments = new List<string>
            {
                "compile",
                "--root", workDir,
                "--ignore-system-fonts",
                "--package-path", packages,
                "--package-cache-path", packages,
                "--format", format,
            };

            if (!string.IsNullOrWhiteSpace(options.FontPath))
            {
                arguments.Add("--font-path");
                arguments.Add(Path.GetFullPath(options.FontPath));
            }

            arguments.Add(Path.Combine(templates, entryRelative));
            arguments.Add(output);

            await RunTypstAsync(arguments, workDir, cancellationToken);

            var produced = new FileInfo(output);
            if (!produced.Exists || produced.Length == 0 || produced.Length > options.MaxOutputBytes)
                throw new TypstException(TypstFailure.Failed, "Typst output is missing, empty or exceeds the render output limit.");

            return await File.ReadAllBytesAsync(output, cancellationToken);
        }
        finally
        {
            TryDelete(workDir);
        }
    }

    private async Task RunTypstAsync(
        IReadOnlyList<string> arguments,
        string workDir,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = options.ExecutablePath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workDir,
        };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        RestrictEnvironment(startInfo);

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
                throw new TypstException(TypstFailure.Unavailable, "Typst could not be started.");
        }
        catch (Win32Exception ex)
        {
            throw new TypstException(TypstFailure.Unavailable, "Typst could not be started.", ex);
        }

        var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Timeout);

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            cancellationToken.ThrowIfCancellationRequested();

            throw new TypstException(
                TypstFailure.Failed, $"Typst timed out after {options.Timeout.TotalSeconds:0.#} seconds.");
        }

        var error = await stderr;
        _ = await stdout;

        if (process.ExitCode != 0)
            throw new TypstException(TypstFailure.Failed, $"Typst failed: {Truncate(error)}");
    }

    // The child needs none of the host's settings, and the host may hold database and encryption secrets.
    private static void RestrictEnvironment(ProcessStartInfo startInfo)
    {
        var kept = PassedThroughVariables
            .Select(name => (name, value: Environment.GetEnvironmentVariable(name)))
            .Where(pair => pair.value is not null)
            .ToArray();

        startInfo.Environment.Clear();
        foreach (var (name, value) in kept)
            startInfo.Environment[name] = value;

        startInfo.Environment["HTTP_PROXY"] = BlackholeProxy;
        startInfo.Environment["HTTPS_PROXY"] = BlackholeProxy;
    }

    private static string RequireObject(string? styleJson)
    {
        if (string.IsNullOrWhiteSpace(styleJson))
            return "{}";

        try
        {
            using var document = JsonDocument.Parse(styleJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? styleJson
                : throw new TypstException(TypstFailure.InvalidRequest, "Style must be a JSON object.");
        }
        catch (JsonException ex)
        {
            throw new TypstException(TypstFailure.InvalidRequest, "Style must be valid JSON.", ex);
        }
    }

    private static void CopyTemplates(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static string Truncate(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= 500 ? trimmed : trimmed[..500];
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
        catch (NotSupportedException)
        {
        }
    }

    private static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

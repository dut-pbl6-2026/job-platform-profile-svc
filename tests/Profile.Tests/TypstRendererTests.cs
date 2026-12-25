using System.Text;
using Profile.Core.Cv;
using Profile.Infrastructure.Rendering;
using Profile.Rendering;
using Xunit;

namespace Profile.Tests;

public class TypstRendererTests
{
    private static TypstRenderer Renderer(TypstRendererOptions options) => new(new TypstEngine(options));

    internal static string TemplateRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "templates", "typst")))
            directory = directory.Parent;

        return directory is null
            ? throw new InvalidOperationException("templates/typst not found above the test output directory.")
            : Path.Combine(directory.FullName, "templates", "typst");
    }

    private static TypstRendererOptions Options(
        string? templateRoot = null,
        TimeSpan? timeout = null,
        int maxInputBytes = 256 * 1024,
        int maxOutputBytes = 5 * 1024 * 1024,
        string? workRoot = null) => new()
        {
            ExecutablePath = Environment.GetEnvironmentVariable("TYPST_PATH") ?? "typst",
            TemplateRoot = templateRoot ?? TemplateRoot(),
            WorkRoot = workRoot ?? Path.Combine(Path.GetTempPath(), "job-platform-typst-tests", Guid.NewGuid().ToString("N")),
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
            MaxInputBytes = maxInputBytes,
            MaxOutputBytes = maxOutputBytes,
        };

    internal static CvDataDto Cv(string code = "ats-single", string locale = "vi")
    {
        var experience = new CvEntryDto(
            "1", "profile", "Kỹ sư Backend", "Công ty Acme", "2022-01-01", null, true,
            "Xây dựng API .NET.\nTối ưu truy vấn PostgreSQL.", null,
            new Dictionary<string, string?> { ["proficiency"] = "5" });
        var supplement = new CvEntryDto(
            "2", "supplement", "Rust", null, null, null, false, null,
            "https://example.com", new Dictionary<string, string?> { ["cvOnly"] = "true" });

        return new CvDataDto(
            1,
            locale,
            DateTimeOffset.UnixEpoch,
            new CvTemplateDto(code, code, 1, "{}"),
            ["summary", "experience", "skills"],
            new CvPersonalDto(
                "Nguyễn Văn An", "Kỹ sư phần mềm", "Tóm tắt ngắn.",
                "0901 234 567", "Đà Nẵng", "1998-05-20", null),
            [
                new CvSectionDto(
                    "summary",
                    locale == "vi" ? "Giới thiệu" : "Summary",
                    [
                        new CvEntryDto("profile-summary", "profile", "Giới thiệu", null, null, null,
                            false, "Tóm tắt ngắn.", null, new Dictionary<string, string?>()),
                    ]),
                new CvSectionDto("experience", locale == "vi" ? "Kinh nghiệm làm việc" : "Work Experience", [experience]),
                new CvSectionDto("skills", locale == "vi" ? "Kỹ năng" : "Skills", [supplement]),
            ]);
    }

    private static string SandboxTemplate(string code, string content)
    {
        var root = Path.Combine(
            Path.GetTempPath(), "job-platform-typst-sandbox", Guid.NewGuid().ToString("N"));
        var directory = Path.Combine(root, code);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "vi.typ"), content);
        return root;
    }

    [Theory]
    [InlineData("ats-single", "vi")]
    [InlineData("ats-single", "en")]
    [InlineData("modern-two-column", "vi")]
    [InlineData("modern-two-column", "en")]
    [InlineData("minimal-academic", "vi")]
    [InlineData("minimal-academic", "en")]
    public async Task RenderPdf_ProducesAPdf(string code, string locale)
    {
        var renderer = Renderer(Options());

        var result = await renderer.RenderAsync(Cv(code, locale), CvOutputFormat.Pdf, CancellationToken.None);

        Assert.Equal(CvOutputFormat.Pdf, result.Format);
        Assert.Equal(code, result.TemplateCode);
        Assert.Equal(locale, result.Locale);
        Assert.True(result.Content.Length > 1_000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(result.Content, 0, 5));
        Assert.Contains("/Page", Encoding.ASCII.GetString(result.Content), StringComparison.Ordinal);
        Assert.Equal(64, result.ContentHash.Length);
    }

    [Fact]
    public async Task RenderSvg_ProducesSvg()
    {
        var renderer = Renderer(Options());

        var result = await renderer.RenderAsync(Cv(), CvOutputFormat.Svg, CancellationToken.None);
        var svg = Encoding.UTF8.GetString(result.Content);

        Assert.Equal(CvOutputFormat.Svg, result.Format);
        Assert.StartsWith("<svg", svg, StringComparison.Ordinal);
        Assert.Contains("<path", svg, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Render_AppliesStyleJson()
    {
        var cv = Cv() with
        {
            Template = new CvTemplateDto(
                "ats-single", "ATS", 1,
                "{\"accent\":\"#b42318\",\"fontSizePt\":11,\"marginCm\":2}"),
        };

        var result = await Renderer(Options())
            .RenderAsync(cv, CvOutputFormat.Pdf, CancellationToken.None);

        Assert.Equal("%PDF-", Encoding.ASCII.GetString(result.Content, 0, 5));
    }

    [Fact]
    public async Task Render_CleansTheWorkDirectory()
    {
        var workRoot = Path.Combine(Path.GetTempPath(), "job-platform-typst-tests", Guid.NewGuid().ToString("N"));
        var renderer = Renderer(Options(workRoot: workRoot));

        await renderer.RenderAsync(Cv(), CvOutputFormat.Pdf, CancellationToken.None);

        Assert.Empty(Directory.GetDirectories(workRoot));
    }

    [Fact]
    public async Task Render_MissingTemplate_Fails()
    {
        var root = SandboxTemplate("present", "Hello");

        var renderer = Renderer(Options(templateRoot: root));

        await Assert.ThrowsAsync<CvRenderException>(
            () => renderer.RenderAsync(Cv("missing"), CvOutputFormat.Pdf, CancellationToken.None));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../templates")]
    [InlineData("ATS")]
    public async Task Render_InvalidTemplateCode_Fails(string code)
    {
        var renderer = Renderer(Options());

        await Assert.ThrowsAsync<CvRenderException>(
            () => renderer.RenderAsync(Cv(code), CvOutputFormat.Pdf, CancellationToken.None));
    }

    [Fact]
    public async Task Render_UnsupportedLocale_Fails()
    {
        var renderer = Renderer(Options());

        await Assert.ThrowsAsync<CvRenderException>(
            () => renderer.RenderAsync(Cv(locale: "fr"), CvOutputFormat.Pdf, CancellationToken.None));
    }

    [Fact]
    public async Task Render_OversizedInput_Fails()
    {
        var renderer = Renderer(Options(maxInputBytes: 10));

        await Assert.ThrowsAsync<CvRenderException>(
            () => renderer.RenderAsync(Cv(), CvOutputFormat.Pdf, CancellationToken.None));
    }

    [Fact]
    public async Task Render_OversizedOutput_Fails()
    {
        var renderer = Renderer(Options(maxOutputBytes: 10));

        await Assert.ThrowsAsync<CvRenderException>(
            () => renderer.RenderAsync(Cv(), CvOutputFormat.Pdf, CancellationToken.None));
    }

    [Fact]
    public async Task Render_Timeout_KillsTheProcess()
    {
        var renderer = Renderer(Options(timeout: TimeSpan.FromMilliseconds(1)));
        var started = DateTime.UtcNow;

        var error = await Assert.ThrowsAsync<CvRenderException>(
            () => renderer.RenderAsync(Cv(), CvOutputFormat.Pdf, CancellationToken.None));

        Assert.Contains("timed out", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task Render_TemplateCannotReadOutsideTheRoot()
    {
        var outside = Path.Combine(Path.GetTempPath(), $"outside-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(outside, "secret");
        try
        {
            var root = SandboxTemplate("escape", $"#read(\"{outside.Replace('\\', '/')}\")");
            var renderer = Renderer(Options(templateRoot: root));

            var error = await Assert.ThrowsAsync<CvRenderException>(
                () => renderer.RenderAsync(Cv("escape"), CvOutputFormat.Pdf, CancellationToken.None));

            Assert.Contains("Typst failed", error.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(outside);
        }
    }

    [Fact]
    public async Task Render_TemplateError_IsReported()
    {
        var root = SandboxTemplate("panic", "#panic(\"boom\")");
        var renderer = Renderer(Options(templateRoot: root));

        var error = await Assert.ThrowsAsync<CvRenderException>(
            () => renderer.RenderAsync(Cv("panic"), CvOutputFormat.Pdf, CancellationToken.None));

        Assert.Contains("boom", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Render_CancelledToken_Throws()
    {
        var renderer = Renderer(Options());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => renderer.RenderAsync(Cv(), CvOutputFormat.Pdf, cancelled.Token));
    }
}

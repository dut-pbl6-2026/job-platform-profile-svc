using System.Globalization;

namespace Profile.Rendering;

public sealed record TypstRendererOptions
{
    public const int MaxTimeoutSeconds = 10;
    public const int DefaultMaxInputBytes = 256 * 1024;
    public const int DefaultMaxOutputBytes = 5 * 1024 * 1024;

    public required string ExecutablePath { get; init; }
    public required string TemplateRoot { get; init; }
    public required string WorkRoot { get; init; }
    public string? FontPath { get; init; }
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(MaxTimeoutSeconds);
    public int MaxInputBytes { get; init; } = DefaultMaxInputBytes;
    public int MaxOutputBytes { get; init; } = DefaultMaxOutputBytes;
    public int MaxConcurrency { get; init; } = 2;
    public TimeSpan QueueTimeout { get; init; } = TimeSpan.FromSeconds(5);

    public static TypstRendererOptions FromSettings(Func<string, string?> setting)
    {
        string Required(string key) =>
            setting(key) is { } value && !string.IsNullOrWhiteSpace(value)
                ? value
                : throw new InvalidOperationException($"{key} is required for CV rendering.");

        int Number(string key, int fallback, int max)
        {
            var raw = setting(key);
            if (string.IsNullOrWhiteSpace(raw))
                return fallback;

            return int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                   && value >= 1 && value <= max
                ? value
                : throw new InvalidOperationException($"{key} must be a whole number from 1 to {max}.");
        }

        return new TypstRendererOptions
        {
            ExecutablePath = Required("TYPST_PATH"),
            TemplateRoot = Required("TYPST_TEMPLATE_ROOT"),
            WorkRoot = Required("TYPST_WORK_ROOT"),
            FontPath = setting("TYPST_FONT_PATH"),
            Timeout = TimeSpan.FromSeconds(Number("TYPST_TIMEOUT_SECONDS", MaxTimeoutSeconds, MaxTimeoutSeconds)),
            MaxInputBytes = Number("TYPST_MAX_INPUT_BYTES", DefaultMaxInputBytes, 4 * 1024 * 1024),
            MaxOutputBytes = Number("TYPST_MAX_OUTPUT_BYTES", DefaultMaxOutputBytes, 50 * 1024 * 1024),
            MaxConcurrency = Number("TYPST_MAX_CONCURRENCY", 2, 32),
        };
    }
}

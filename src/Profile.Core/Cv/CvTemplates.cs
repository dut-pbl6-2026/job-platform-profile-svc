namespace Profile.Core.Cv;

public sealed record CvTemplate(string Code, string Name, int Version);

public static class CvTemplates
{
    public const string DefaultCode = "ats-single";
    public const string Vietnamese = "vi";
    public const string English = "en";

    public static readonly IReadOnlyList<CvTemplate> All =
    [
        new("ats-single", "ATS-friendly single column", 1),
        new("modern-two-column", "Modern two-column", 1),
        new("minimal-academic", "Minimal academic", 1),
    ];

    public static CvTemplate? Find(string? code) =>
        All.FirstOrDefault(template => string.Equals(template.Code, code, StringComparison.Ordinal));

    public static bool IsSupportedLocale(string? locale) =>
        locale is Vietnamese or English;
}

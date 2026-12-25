namespace Profile.Core.Cv;

public static class CvSectionKeys
{
    public const string Summary = "summary";
    public const string Experience = "experience";
    public const string Education = "education";
    public const string Skills = "skills";
    public const string Projects = "projects";
    public const string Certifications = "certifications";
    public const string Languages = "languages";
    public const string Awards = "awards";
    public const string Volunteer = "volunteer";
    public const string Publications = "publications";
    public const string Links = "links";
    public const string Custom = "custom";

    public static readonly IReadOnlyList<string> All =
    [
        Summary, Experience, Education, Skills, Projects, Certifications,
        Languages, Awards, Volunteer, Publications, Links, Custom,
    ];

    public static readonly IReadOnlyList<string> DefaultOrder = All;

    public static bool IsKnown(string? key) => key is not null && All.Contains(key, StringComparer.Ordinal);

    public static bool SupportsPromotion(string key) => key != Summary;
}

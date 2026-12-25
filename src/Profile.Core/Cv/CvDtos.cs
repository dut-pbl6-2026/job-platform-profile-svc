using Profile.Core.Entities;

namespace Profile.Core.Cv;

public sealed record CvDocumentConfig(
    string TemplateCode,
    int TemplateVersion,
    string TemplateName,
    string StyleJson,
    IReadOnlyList<string> SectionOrder,
    string Locale)
{
    public static CvDocumentConfig Default => new(
        CvTemplates.DefaultCode,
        CvTemplates.All[0].Version,
        CvTemplates.All[0].Name,
        "{}",
        CvSectionKeys.DefaultOrder,
        CvTemplates.Vietnamese);
}

public sealed record CvPersonalDto(
    string FullName,
    string? Headline,
    string? Summary,
    string? Phone,
    string? Address,
    string? DateOfBirth,
    string? AvatarUrl);

public sealed record CvEntryDto(
    string Id,
    string Source,
    string Title,
    string? Subtitle,
    string? StartDate,
    string? EndDate,
    bool IsCurrent,
    string? Description,
    string? Url,
    IReadOnlyDictionary<string, string?> Meta);

public sealed record CvSectionDto(string Type, string Title, IReadOnlyList<CvEntryDto> Items);

public sealed record CvTemplateDto(string Code, string Name, int Version, string StyleJson);

public sealed record CvDataDto(
    int SchemaVersion,
    string Locale,
    DateTimeOffset GeneratedAt,
    CvTemplateDto Template,
    IReadOnlyList<string> SectionOrder,
    CvPersonalDto Personal,
    IReadOnlyList<CvSectionDto> Sections,
    int DocumentVersion = 0);

public sealed record CvInput(
    UserProfile? Profile,
    CvDocument? Document,
    IReadOnlyList<Skill> Skills,
    IReadOnlyList<WorkExperience> Experiences,
    IReadOnlyList<Education> Educations,
    IReadOnlyList<Project> Projects,
    IReadOnlyList<Certification> Certifications,
    IReadOnlyList<Language> Languages,
    IReadOnlyList<Award> Awards,
    IReadOnlyList<VolunteerExperience> VolunteerExperiences,
    IReadOnlyList<Publication> Publications,
    IReadOnlyList<ProfileLink> Links,
    IReadOnlyList<CustomSection> CustomSections,
    IReadOnlyList<CvSupplementItem> Supplements,
    string? Phone,
    string? Address,
    string? DateOfBirth,
    DateTimeOffset GeneratedAt);

public sealed record CvConfigUpdateDto
{
    public string? TemplateCode { get; init; }
    public string? StyleJson { get; init; }
    public IReadOnlyList<string>? SectionOrder { get; init; }
    public string? Locale { get; init; }
    public int? Version { get; init; }
}

public sealed record CvSupplementWriteDto
{
    public string SectionType { get; init; } = "";
    public string Title { get; init; } = "";
    public string? Subtitle { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public bool IsCurrent { get; init; }
    public string? Description { get; init; }
    public string? Url { get; init; }
    public string? PayloadJson { get; init; }
}

public sealed record CvSupplementDto(
    Guid Id,
    string SectionType,
    string Title,
    string? Subtitle,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsCurrent,
    string? Description,
    string? Url,
    string PayloadJson,
    bool IsPromoted,
    Guid? PromotedEntityId)
{
    public static CvSupplementDto From(CvSupplementItem x) => new(
        x.Id, x.SectionType, x.Title, x.Subtitle, x.StartDate, x.EndDate, x.IsCurrent,
        x.Description, x.Url, x.PayloadJson, x.IsPromoted, x.PromotedEntityId);
}

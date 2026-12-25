using Profile.Core.Entities;

namespace Profile.Core.DTOs;

public sealed record ProjectWriteDto(
    string Name, string? Role, string? Description, string? Url,
    DateOnly? StartDate, DateOnly? EndDate, bool IsCurrent);

public sealed record CertificationWriteDto(
    string Name, string? Issuer, string? CredentialId, string? CredentialUrl,
    DateOnly? IssuedOn, DateOnly? ExpiresOn);

public sealed record LanguageWriteDto(string Name, string Level);

public sealed record AwardWriteDto(string Title, string? Issuer, DateOnly? AwardedOn, string? Description);

public sealed record VolunteerWriteDto(
    string Organization, string? Role, DateOnly? StartDate, DateOnly? EndDate, bool IsCurrent, string? Description);

public sealed record PublicationWriteDto(
    string Title, string? Venue, DateOnly? PublishedOn, string? Url, string? Doi, string? Description);

public sealed record ProfileLinkWriteDto(string Label, string Url);

public sealed record CustomSectionWriteDto(string Title);

public sealed record CustomSectionEntryWriteDto(
    string Title, string? Subtitle, DateOnly? StartDate, DateOnly? EndDate, string? Description);

public sealed record ReorderDto(IReadOnlyList<Guid>? Ids);

public sealed record ProjectDto(
    Guid Id, int SortOrder, string Name, string? Role, string? Description, string? Url,
    DateOnly? StartDate, DateOnly? EndDate, bool IsCurrent)
{
    public static ProjectDto From(Project x) =>
        new(x.Id, x.SortOrder, x.Name, x.Role, x.Description, x.Url, x.StartDate, x.EndDate, x.IsCurrent);
}

public sealed record CertificationDto(
    Guid Id, int SortOrder, string Name, string? Issuer, string? CredentialId, string? CredentialUrl,
    DateOnly? IssuedOn, DateOnly? ExpiresOn)
{
    public static CertificationDto From(Certification x) =>
        new(x.Id, x.SortOrder, x.Name, x.Issuer, x.CredentialId, x.CredentialUrl, x.IssuedOn, x.ExpiresOn);
}

public sealed record LanguageDto(Guid Id, int SortOrder, string Name, string Level)
{
    public static LanguageDto From(Language x) => new(x.Id, x.SortOrder, x.Name, x.Level);
}

public sealed record AwardDto(
    Guid Id, int SortOrder, string Title, string? Issuer, DateOnly? AwardedOn, string? Description)
{
    public static AwardDto From(Award x) =>
        new(x.Id, x.SortOrder, x.Title, x.Issuer, x.AwardedOn, x.Description);
}

public sealed record VolunteerDto(
    Guid Id, int SortOrder, string Organization, string? Role,
    DateOnly? StartDate, DateOnly? EndDate, bool IsCurrent, string? Description)
{
    public static VolunteerDto From(VolunteerExperience x) =>
        new(x.Id, x.SortOrder, x.Organization, x.Role, x.StartDate, x.EndDate, x.IsCurrent, x.Description);
}

public sealed record PublicationDto(
    Guid Id, int SortOrder, string Title, string? Venue, DateOnly? PublishedOn,
    string? Url, string? Doi, string? Description)
{
    public static PublicationDto From(Publication x) =>
        new(x.Id, x.SortOrder, x.Title, x.Venue, x.PublishedOn, x.Url, x.Doi, x.Description);
}

public sealed record ProfileLinkDto(Guid Id, int SortOrder, string Label, string Url)
{
    public static ProfileLinkDto From(ProfileLink x) => new(x.Id, x.SortOrder, x.Label, x.Url);
}

public sealed record CustomSectionEntryDto(
    Guid Id, int SortOrder, string Title, string? Subtitle,
    DateOnly? StartDate, DateOnly? EndDate, string? Description)
{
    public static CustomSectionEntryDto From(CustomSectionEntry x) =>
        new(x.Id, x.SortOrder, x.Title, x.Subtitle, x.StartDate, x.EndDate, x.Description);
}

public sealed record CustomSectionDto(
    Guid Id, int SortOrder, string Title, IReadOnlyList<CustomSectionEntryDto> Entries)
{
    public static CustomSectionDto From(CustomSection x) => new(
        x.Id,
        x.SortOrder,
        x.Title,
        x.Entries.OrderBy(e => e.SortOrder).ThenBy(e => e.CreatedAt).Select(CustomSectionEntryDto.From).ToList());
}

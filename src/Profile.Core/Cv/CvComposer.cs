using System.Globalization;
using Profile.Core.Entities;

namespace Profile.Core.Cv;

public static class CvComposer
{
    public const int SchemaVersion = 1;
    public const string ProfileSource = "profile";
    public const string SupplementSource = "supplement";

    public static CvDataDto Compose(CvInput input)
    {
        var config = input.Document?.ToConfig() ?? CvDocumentConfig.Default;
        var fullName = input.Profile?.FullName;
        var personal = new CvPersonalDto(
            fullName is null or UserProfile.PlaceholderFullName ? "" : fullName,
            input.Profile?.Headline,
            input.Profile?.Summary,
            input.Phone,
            input.Address,
            input.DateOfBirth,
            input.Profile?.AvatarUrl);

        var fromProfile = ProfileEntries(input)
            .GroupBy(entry => entry.Section, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(entry => entry.Entry).ToList(),
                StringComparer.Ordinal);

        var fromSupplements = SupplementEntries(input.Supplements)
            .GroupBy(entry => entry.Section, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(entry => entry.Entry).ToList(),
                StringComparer.Ordinal);

        var sections = new List<CvSectionDto>();

        foreach (var type in config.SectionOrder.Distinct(StringComparer.Ordinal))
        {
            if (type == CvSectionKeys.Custom)
            {
                sections.AddRange(CustomSections(input, config.Locale));
                continue;
            }

            var items = new List<CvEntryDto>();

            // Untitled: the section heading already says "Summary".
            if (type == CvSectionKeys.Summary && !string.IsNullOrWhiteSpace(personal.Summary))
                items.Add(new CvEntryDto(
                    "profile-summary", ProfileSource, "", null, null, null,
                    false, personal.Summary, null, Meta()));

            if (fromProfile.TryGetValue(type, out var profileItems))
                items.AddRange(profileItems);

            if (fromSupplements.TryGetValue(type, out var supplementItems))
                items.AddRange(supplementItems);

            if (type is CvSectionKeys.Experience or CvSectionKeys.Education)
                items = NewestFirst(items);

            if (items.Count > 0)
                sections.Add(new CvSectionDto(type, Label(type, config.Locale), items));
        }

        return new CvDataDto(
            SchemaVersion,
            config.Locale,
            input.GeneratedAt,
            new CvTemplateDto(config.TemplateCode, config.TemplateName, config.TemplateVersion, config.StyleJson),
            config.SectionOrder,
            personal,
            sections,
            input.Document?.Version ?? 0);
    }

    // Reverse chronological, CV-only entries included: ongoing first, then by end and start date.
    // Dates are ISO strings, so ordinal order is date order.
    private static List<CvEntryDto> NewestFirst(IEnumerable<CvEntryDto> items) =>
        items
            .OrderByDescending(item => item.IsCurrent)
            .ThenByDescending(item => item.EndDate ?? item.StartDate, StringComparer.Ordinal)
            .ThenByDescending(item => item.StartDate, StringComparer.Ordinal)
            .ToList();

    private sealed record SectionEntry(string Section, CvEntryDto Entry);

    private static IEnumerable<SectionEntry> ProfileEntries(CvInput input)
    {
        foreach (var experience in input.Experiences)
            yield return Entry(
                CvSectionKeys.Experience, experience.Id,
                experience.Title, experience.Company,
                experience.StartDate, experience.EndDate, experience.IsCurrent,
                experience.Description, null);

        foreach (var education in input.Educations)
            yield return Entry(
                CvSectionKeys.Education, education.Id,
                education.Institution,
                Join(education.Degree, education.Field),
                education.StartDate, education.EndDate, education.EndDate is null,
                education.Description, null,
                ("grade", education.Grade));

        foreach (var skill in input.Skills)
            yield return Entry(
                CvSectionKeys.Skills, skill.Id,
                skill.Name, null, null, null, false, null, null,
                ("proficiency", skill.Proficiency.ToString(CultureInfo.InvariantCulture)),
                ("yearsOfExperience", skill.YearsOfExperience.ToString(CultureInfo.InvariantCulture)));

        foreach (var project in input.Projects)
            yield return Entry(
                CvSectionKeys.Projects, project.Id,
                project.Name, project.Role,
                project.StartDate, project.EndDate, project.IsCurrent,
                project.Description, project.Url);

        foreach (var certification in input.Certifications)
            yield return Entry(
                CvSectionKeys.Certifications, certification.Id,
                certification.Name, certification.Issuer, null, null, false,
                null, certification.CredentialUrl,
                ("credentialId", certification.CredentialId),
                ("issuedOn", Date(certification.IssuedOn)),
                ("expiresOn", Date(certification.ExpiresOn)));

        foreach (var language in input.Languages)
            yield return Entry(
                CvSectionKeys.Languages, language.Id,
                language.Name, language.Level, null, null, false, null, null);

        foreach (var award in input.Awards)
            yield return Entry(
                CvSectionKeys.Awards, award.Id,
                award.Title, award.Issuer, null, null, false,
                award.Description, null,
                ("awardedOn", Date(award.AwardedOn)));

        foreach (var volunteer in input.VolunteerExperiences)
            yield return Entry(
                CvSectionKeys.Volunteer, volunteer.Id,
                volunteer.Organization, volunteer.Role,
                volunteer.StartDate, volunteer.EndDate, volunteer.IsCurrent,
                volunteer.Description, null);

        foreach (var publication in input.Publications)
            yield return Entry(
                CvSectionKeys.Publications, publication.Id,
                publication.Title, publication.Venue,
                publication.PublishedOn, null, false,
                publication.Description, publication.Url,
                ("doi", publication.Doi));

        foreach (var link in input.Links)
            yield return Entry(
                CvSectionKeys.Links, link.Id,
                link.Label, null, null, null, false, null, link.Url);
    }

    // One CV section per custom section, headed by the user's title. CV-only entries join the
    // section named in their "section" payload value.
    private static IEnumerable<CvSectionDto> CustomSections(CvInput input, string locale)
    {
        var sections = new List<(string Title, List<CvEntryDto> Items)>();

        List<CvEntryDto> ItemsOf(string title)
        {
            var existing = sections.FirstOrDefault(section => section.Title == title).Items;
            if (existing is not null)
                return existing;

            var items = new List<CvEntryDto>();
            sections.Add((title, items));
            return items;
        }

        foreach (var section in input.CustomSections.OrderBy(x => x.SortOrder).ThenBy(x => x.CreatedAt))
            ItemsOf(section.Title).AddRange(section.Entries
                .OrderBy(x => x.SortOrder).ThenBy(x => x.CreatedAt)
                .Select(item => Entry(
                    CvSectionKeys.Custom, item.Id,
                    item.Title, item.Subtitle,
                    item.StartDate, item.EndDate, false,
                    item.Description, null,
                    ("section", section.Title)).Entry));

        foreach (var (_, entry) in SupplementEntries(input.Supplements)
                     .Where(entry => entry.Section == CvSectionKeys.Custom))
        {
            var title = entry.Meta.GetValueOrDefault("section")?.Trim();
            ItemsOf(string.IsNullOrEmpty(title) ? Label(CvSectionKeys.Custom, locale) : title).Add(entry);
        }

        return sections
            .Where(section => section.Items.Count > 0)
            .Select(section => new CvSectionDto(CvSectionKeys.Custom, section.Title, section.Items));
    }

    private static IEnumerable<SectionEntry> SupplementEntries(IReadOnlyList<CvSupplementItem> supplements) =>
        supplements
            .Where(item => !item.IsPromoted)
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.CreatedAt)
            .Select(item => new SectionEntry(
                item.SectionType,
                new CvEntryDto(
                    item.Id.ToString(),
                    SupplementSource,
                    item.Title,
                    item.Subtitle,
                    Date(item.StartDate),
                    Date(item.EndDate),
                    item.IsCurrent,
                    item.Description,
                    item.Url,
                    Meta(item.Payload
                        .Select(pair => (pair.Key, (string?)pair.Value))
                        .Append(("cvOnly", (string?)"true"))
                        .ToArray()))));

    private static SectionEntry Entry(
        string section,
        Guid id,
        string title,
        string? subtitle,
        DateOnly? startDate,
        DateOnly? endDate,
        bool isCurrent,
        string? description,
        string? url,
        params (string Key, string? Value)[] meta) =>
        new(section, new CvEntryDto(
            id.ToString(),
            ProfileSource,
            title,
            subtitle,
            Date(startDate),
            Date(endDate),
            isCurrent,
            description,
            url,
            Meta(meta)));

    private static IReadOnlyDictionary<string, string?> Meta(params (string Key, string? Value)[] values) =>
        values
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    private static string? Date(DateOnly? date) =>
        date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? Join(params string?[] values)
    {
        var parts = values.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        return parts.Length == 0 ? null : string.Join(" · ", parts);
    }

    private static string Label(string section, string locale)
    {
        var english = locale == CvTemplates.English;
        return section switch
        {
            CvSectionKeys.Summary => english ? "Summary" : "Giới thiệu",
            CvSectionKeys.Experience => english ? "Work Experience" : "Kinh nghiệm làm việc",
            CvSectionKeys.Education => english ? "Education" : "Học vấn",
            CvSectionKeys.Skills => english ? "Skills" : "Kỹ năng",
            CvSectionKeys.Projects => english ? "Projects" : "Dự án",
            CvSectionKeys.Certifications => english ? "Certifications" : "Chứng chỉ",
            CvSectionKeys.Languages => english ? "Languages" : "Ngôn ngữ",
            CvSectionKeys.Awards => english ? "Awards" : "Giải thưởng",
            CvSectionKeys.Volunteer => english ? "Volunteer" : "Hoạt động cộng đồng",
            CvSectionKeys.Publications => english ? "Publications" : "Công bố khoa học",
            CvSectionKeys.Links => english ? "Links" : "Liên kết",
            CvSectionKeys.Custom => english ? "Other" : "Khác",
            _ => section,
        };
    }
}

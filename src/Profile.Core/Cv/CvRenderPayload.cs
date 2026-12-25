using System.Globalization;

namespace Profile.Core.Cv;

/// <param name="Period">Dates shown in the date column, empty when the entry has none.</param>
/// <param name="Detail">The one-line level of a skill or language.</param>
public sealed record CvRenderEntry(
    string Title,
    string? Subtitle,
    string Period,
    string? Url,
    string? UrlLabel,
    string Detail,
    IReadOnlyList<CvRichBlock> Blocks,
    IReadOnlyList<string> Facts);

public sealed record CvRenderSection(string Type, string Title, IReadOnlyList<CvRenderEntry> Items);

public sealed record CvRenderPerson(string FullName, string? Headline, IReadOnlyList<string> Contact);

/// <summary>
/// What a template reads: descriptions already parsed, dates and levels already worded, so
/// templates only place plain strings and never evaluate user text.
/// </summary>
public sealed record CvRenderPayload(
    string Locale,
    CvTemplateDto Template,
    CvRenderPerson Personal,
    IReadOnlyList<CvRenderSection> Sections)
{
    private const int MaxUrlLabelLength = 48;

    public static CvRenderPayload From(CvDataDto cv)
    {
        var english = cv.Locale == CvTemplates.English;

        return new CvRenderPayload(
            cv.Locale,
            cv.Template,
            new CvRenderPerson(cv.Personal.FullName, cv.Personal.Headline, Contact(cv.Personal, english)),
            cv.Sections
                .Select(section => new CvRenderSection(
                    section.Type,
                    section.Title,
                    section.Items.Select(item => Entry(section.Type, item, english)).ToArray()))
                .ToArray());
    }

    private static string[] Contact(CvPersonalDto personal, bool english)
    {
        var born = DateOnly.TryParseExact(
            personal.DateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? $"{(english ? "Born" : "Sinh ngày")} {date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}"
            : personal.DateOfBirth;

        return new[] { personal.Phone, personal.Address, born }
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .ToArray();
    }

    private static CvRenderEntry Entry(string section, CvEntryDto item, bool english)
    {
        var period = CvLabels.Period(item.StartDate, item.EndDate, item.IsCurrent, english);
        var shownAsPeriod = Array.Empty<string>();

        // Certifications and awards keep their dates in metadata: move them into the date column.
        if (period is null)
        {
            var issued = item.Meta.GetValueOrDefault("issuedOn");
            if (issued is not null)
            {
                period = CvLabels.Period(issued, item.Meta.GetValueOrDefault("expiresOn"), false, english);
                shownAsPeriod = ["issuedOn", "expiresOn"];
            }
            else if (item.Meta.GetValueOrDefault("awardedOn") is { } awarded)
            {
                period = CvLabels.Month(awarded);
                shownAsPeriod = ["awardedOn"];
            }
        }

        // Skills and languages are set compactly, so everything they say goes into one line.
        var detail = section switch
        {
            CvSectionKeys.Skills => Line(
                item.Subtitle,
                CvLabels.ProficiencyName(item.Meta.GetValueOrDefault("proficiency"), english),
                CvLabels.Years(item.Meta.GetValueOrDefault("yearsOfExperience"), english),
                period),
            CvSectionKeys.Languages => Line(
                CvLabels.LanguageLevel(item.Subtitle ?? item.Meta.GetValueOrDefault("level"), english),
                period),
            _ => "",
        };

        return new CvRenderEntry(
            item.Title,
            item.Subtitle,
            period ?? "",
            item.Url,
            UrlLabel(item.Url),
            detail,
            CvRichText.Parse(item.Description),
            CvLabels.Facts(item, english, shownAsPeriod));
    }

    private static string Line(params string?[] parts) =>
        string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string? UrlLabel(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var label = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? url[8..] : url;
        label = label.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? label[4..] : label;
        label = label.TrimEnd('/');
        if (label.Length <= MaxUrlLabelLength)
            return label;

        // The link keeps the full address: a long one is shown as its site, not cut mid-word.
        var path = label.IndexOf('/', StringComparison.Ordinal);
        return path is > 0 and < MaxUrlLabelLength ? label[..path] + "/…" : label[..(MaxUrlLabelLength - 1)] + "…";
    }
}

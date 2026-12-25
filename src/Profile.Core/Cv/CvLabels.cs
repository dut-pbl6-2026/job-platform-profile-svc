using System.Globalization;

namespace Profile.Core.Cv;

/// <summary>Localized wording shared by the PDF and Markdown exports.</summary>
public static class CvLabels
{
    private static readonly (string Key, string Vi, string En)[] Meta =
    [
        ("degree", "Bằng cấp", "Degree"),
        ("field", "Chuyên ngành", "Major"),
        ("grade", "Điểm", "Grade"),
        ("level", "Trình độ", "Level"),
        ("proficiency", "Mức độ", "Level"),
        ("yearsOfExperience", "Kinh nghiệm", "Experience"),
        ("credentialId", "Mã chứng chỉ", "Credential ID"),
        ("issuedOn", "Cấp ngày", "Issued"),
        ("expiresOn", "Hết hạn", "Expires"),
        ("awardedOn", "Ngày trao", "Awarded"),
        ("publishedOn", "Xuất bản", "Published"),
        ("doi", "DOI", "DOI"),
    ];

    private static readonly (string Vi, string En)[] Proficiency =
    [
        ("Mới bắt đầu", "Beginner"),
        ("Cơ bản", "Elementary"),
        ("Khá", "Intermediate"),
        ("Thành thạo", "Advanced"),
        ("Chuyên gia", "Expert"),
    ];

    private static readonly Dictionary<string, string> VietnameseLanguageLevels =
        new(StringComparer.Ordinal)
        {
            ["Basic"] = "Cơ bản",
            ["Intermediate"] = "Trung cấp",
            ["Advanced"] = "Nâng cao",
            ["Fluent"] = "Thành thạo",
            ["Native"] = "Bản ngữ",
        };

    public static string? LanguageLevel(string? level, bool english) =>
        !english && level is not null && VietnameseLanguageLevels.TryGetValue(level, out var translated)
            ? translated
            : level;

    public static string? ProficiencyName(string? value, bool english) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var level)
        && level >= 1 && level <= Proficiency.Length
            ? (english ? Proficiency[level - 1].En : Proficiency[level - 1].Vi)
            : null;

    public static string? Years(string? value, bool english)
    {
        if (string.IsNullOrWhiteSpace(value) || value == "0")
            return null;

        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var years))
            return value.ReplaceLineEndings(" ").Trim();

        return english ? $"{years} {(years == 1 ? "year" : "years")}" : $"{years} năm";
    }

    public static string? Period(string? startDate, string? endDate, bool isCurrent, bool english)
    {
        var start = Month(startDate);
        var end = isCurrent ? (english ? "Present" : "Hiện tại") : Month(endDate);

        return (start, end) switch
        {
            (null, null) => null,
            (not null, null) => start,
            (null, not null) => end,
            _ when start == end => start,
            _ => $"{start} – {end}",
        };
    }

    /// <summary>Labelled facts for an entry's metadata. Keys without a label are not shown.</summary>
    public static IReadOnlyList<string> Facts(CvEntryDto entry, bool english, params string[] without)
    {
        var facts = new List<string>();

        foreach (var (key, vi, en) in Meta)
        {
            if (without.Contains(key)
                || !entry.Meta.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
                continue;

            var value = raw.ReplaceLineEndings(" ").Trim();
            if (string.Equals(value, entry.Subtitle, StringComparison.OrdinalIgnoreCase))
                continue;

            if (key == "proficiency" && value is "1" or "2" or "3" or "4" or "5")
                value += "/5";

            if (key == "level")
                value = LanguageLevel(value, english)!;

            if (key == "yearsOfExperience")
            {
                if (Years(value, english) is not { } years)
                    continue;

                value = years;
            }

            facts.Add($"{(english ? en : vi)}: {Month(value)}");
        }

        return facts;
    }

    public static string? Month(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("MM/yyyy", CultureInfo.InvariantCulture)
            : value;
}

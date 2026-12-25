using System.Text;

namespace Profile.Core.Cv;

public static class CvMarkdownRenderer
{
    public static string Render(CvDataDto cv)
    {
        var english = cv.Locale == CvTemplates.English;
        var builder = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(cv.Personal.FullName))
            builder.Append("# ").AppendLine(Inline(cv.Personal.FullName));

        if (!string.IsNullOrWhiteSpace(cv.Personal.Headline))
            builder.AppendLine().AppendLine(NotAMarker(Inline(cv.Personal.Headline)));

        var contact = new[] { cv.Personal.Phone, cv.Personal.Address, cv.Personal.DateOfBirth }
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => Inline(value!))
            .ToArray();

        if (contact.Length > 0)
            builder.AppendLine().AppendLine(NotAMarker(string.Join(" · ", contact)));

        foreach (var section in cv.Sections)
        {
            builder.AppendLine().Append("## ").AppendLine(Inline(section.Title));

            foreach (var item in section.Items)
                RenderItem(builder, section.Type == CvSectionKeys.Languages
                    ? item with { Subtitle = CvLabels.LanguageLevel(item.Subtitle, english) }
                    : item, english);
        }

        builder.AppendLine().AppendLine(FormattableString.Invariant(
            $"<!-- template: {cv.Template.Code} v{cv.Template.Version} -->"));

        return builder.ToString().Trim().ReplaceLineEndings("\n") + "\n";
    }

    private static void RenderItem(StringBuilder builder, CvEntryDto item, bool english)
    {
        builder.AppendLine();

        if (!string.IsNullOrWhiteSpace(item.Title))
            builder.Append("### ").AppendLine(Inline(item.Title));

        var facts = new List<string>();

        if (!string.IsNullOrWhiteSpace(item.Subtitle))
            facts.Add(Inline(item.Subtitle));

        var range = CvLabels.Period(item.StartDate, item.EndDate, item.IsCurrent, english);
        if (range is not null)
            facts.Add(range);

        if (!string.IsNullOrWhiteSpace(item.Url))
            facts.Add($"<{Link(item.Url)}>");

        facts.AddRange(CvLabels.Facts(item, english).Select(Inline));

        if (facts.Count > 0)
            builder.AppendLine().AppendLine(NotAMarker(string.Join(" · ", facts)));

        RenderDescription(builder, CvRichText.Parse(item.Description));
    }

    private static void RenderDescription(StringBuilder builder, IReadOnlyList<CvRichBlock> blocks)
    {
        var previousWasBullet = false;

        foreach (var block in blocks)
        {
            if (!block.Bullet || !previousWasBullet)
                builder.AppendLine();

            var line = string.Concat(block.Runs.Select(Run));
            builder.AppendLine(block.Bullet ? "- " + line : NotAMarker(line));
            previousWasBullet = block.Bullet;
        }
    }

    private static string Run(CvRichRun run)
    {
        var core = run.Text.Trim();
        if (core.Length == 0)
            return run.Text;

        // Entities rather than backslashes for angle brackets, so raw HTML stays inert everywhere.
        var marked = string.Join("&lt;", core.Split('<').Select(part => string.Join("&gt;", part.Split('>').Select(Escape))));
        if (run.Italic)
            marked = $"_{marked}_";
        if (run.Bold)
            marked = $"**{marked}**";

        // Markdown only recognises emphasis when the delimiters touch the text.
        var lead = run.Text[..(run.Text.Length - run.Text.TrimStart().Length)];
        var trail = run.Text[run.Text.TrimEnd().Length..];
        return lead + marked + trail;
    }

    // A paragraph must not turn into a list, quote-like or setext construct.
    private static string NotAMarker(string line)
    {
        if (line[0] is '-' or '+' or '=' or '|' or '~')
            return "\\" + line;

        var digits = line.TakeWhile(char.IsAsciiDigit).Count();
        return digits > 0 && digits < line.Length && line[digits] is '.' or ')'
            ? line.Insert(digits, "\\")
            : line;
    }

    private static string Link(string url) =>
        url.ReplaceLineEndings("")
            .Replace(" ", "%20", StringComparison.Ordinal)
            .Replace("<", "%3C", StringComparison.Ordinal)
            .Replace(">", "%3E", StringComparison.Ordinal);

    private static string Inline(string value) => Escape(value.ReplaceLineEndings(" ").Trim());

    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            if (character is '\\' or '`' or '*' or '_' or '#' or '[' or ']' or '<' or '>')
                builder.Append('\\');

            builder.Append(character);
        }

        return builder.ToString();
    }
}

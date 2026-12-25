using System.Text;

namespace Profile.Core.Cv;

public sealed record CvRichRun(string Text, bool Bold, bool Italic);

public sealed record CvRichBlock(bool Bullet, IReadOnlyList<CvRichRun> Runs);

/// <summary>
/// The rich-text subset of descriptions: lines starting with "- ", "* " or "• " are bullets,
/// **text** is bold and _text_ is italic. Everything else is literal text.
/// </summary>
public static class CvRichText
{
    private static readonly string[] BulletMarkers = ["- ", "* ", "• "];

    public static IReadOnlyList<CvRichBlock> Parse(string? value)
    {
        var blocks = new List<CvRichBlock>();
        if (string.IsNullOrWhiteSpace(value))
            return blocks;

        foreach (var line in value.ReplaceLineEndings("\n").Split('\n'))
        {
            var text = line.Trim();
            var marker = BulletMarkers.FirstOrDefault(candidate => text.StartsWith(candidate, StringComparison.Ordinal));
            if (marker is not null)
                text = text[marker.Length..].Trim();

            if (text.Length == 0)
                continue;

            var runs = new List<CvRichRun>();
            ParseRuns(text, false, false, runs);
            blocks.Add(new CvRichBlock(marker is not null, runs));
        }

        return blocks;
    }

    private static void ParseRuns(string text, bool bold, bool italic, List<CvRichRun> runs)
    {
        var literal = new StringBuilder();
        var index = 0;

        while (index < text.Length)
        {
            var delimiter = OpensAt(text, index, bold, italic);
            var close = delimiter is null ? -1 : FindClose(text, index + delimiter.Length, delimiter);

            if (close < 0)
            {
                literal.Append(text[index]);
                index++;
                continue;
            }

            Flush();
            var isBold = delimiter == "**";
            ParseRuns(text[(index + delimiter!.Length)..close], bold || isBold, italic || !isBold, runs);
            index = close + delimiter.Length;
        }

        Flush();

        void Flush()
        {
            if (literal.Length == 0)
                return;

            runs.Add(new CvRichRun(literal.ToString(), bold, italic));
            literal.Clear();
        }
    }

    private static string? OpensAt(string text, int index, bool bold, bool italic)
    {
        if (!bold && At(text, index, "**") && !IsSpace(text, index + 2))
            return "**";

        // Word boundaries keep identifiers such as snake_case literal.
        return !italic && text[index] == '_' && !IsWord(text, index - 1) && !IsSpace(text, index + 1)
            ? "_"
            : null;
    }

    private static int FindClose(string text, int start, string delimiter)
    {
        for (var index = start + 1; index <= text.Length - delimiter.Length; index++)
        {
            if (!At(text, index, delimiter) || IsSpace(text, index - 1))
                continue;

            if (delimiter == "_" && IsWord(text, index + 1))
                continue;

            return index;
        }

        return -1;
    }

    private static bool At(string text, int index, string value) =>
        string.CompareOrdinal(text, index, value, 0, value.Length) == 0;

    private static bool IsSpace(string text, int index) =>
        index < 0 || index >= text.Length || char.IsWhiteSpace(text[index]);

    private static bool IsWord(string text, int index) =>
        index >= 0 && index < text.Length && char.IsLetterOrDigit(text[index]);
}

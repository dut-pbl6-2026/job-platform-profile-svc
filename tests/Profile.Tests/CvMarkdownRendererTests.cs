using Profile.Core.Cv;
using Xunit;

namespace Profile.Tests;

public class CvMarkdownRendererTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);

    private static CvDataDto Data(
        string locale = "vi",
        IReadOnlyList<CvSectionDto>? sections = null,
        string? summary = null) =>
        new(
            1,
            locale,
            GeneratedAt,
            new CvTemplateDto("ats-single", "ATS", 1, "{}"),
            ["experience"],
            new CvPersonalDto(
                "Nguyen Van A", "Backend Dev", summary, "0901", "Da Nang", null, null),
            sections ?? []);

    [Fact]
    public void Render_IncludesHeaderContactAndSection()
    {
        var cv = Data(sections:
        [
            new CvSectionDto("experience", "Kinh nghiệm làm việc",
            [
                new CvEntryDto(
                    "id-1", "profile", "Backend Dev", "Acme", "2022-01-01", null, true,
                    "Built APIs", null, new Dictionary<string, string?>()),
            ]),
        ]);

        var markdown = CvMarkdownRenderer.Render(cv);

        Assert.Contains("# Nguyen Van A", markdown, StringComparison.Ordinal);
        Assert.Contains("Backend Dev", markdown, StringComparison.Ordinal);
        Assert.Contains("0901 · Da Nang", markdown, StringComparison.Ordinal);
        Assert.Contains("## Kinh nghiệm làm việc", markdown, StringComparison.Ordinal);
        Assert.Contains("### Backend Dev", markdown, StringComparison.Ordinal);
        Assert.Contains("Acme · 01/2022 – Hiện tại", markdown, StringComparison.Ordinal);
        Assert.Contains("Built APIs", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_UsesTheEnglishPresentLabel()
    {
        var cv = Data(locale: "en", sections:
        [
            new CvSectionDto("experience", "Work Experience",
            [
                new CvEntryDto("1", "profile", "Dev", "Acme", "2022-01-01", null, true, null, null,
                    new Dictionary<string, string?>()),
            ]),
        ]);

        Assert.Contains("01/2022 – Present", CvMarkdownRenderer.Render(cv), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_EscapesInlineMarkdownAndHtml()
    {
        var cv = Data(sections:
        [
            new CvSectionDto("awards", "Giải thưởng",
            [
                new CvEntryDto("1", "profile", "Best *Paper* #1", "<script>alert(1)</script>",
                    null, null, false, "Line <b>one</b>\nLine two", null, new Dictionary<string, string?>()),
            ]),
        ]);

        var markdown = CvMarkdownRenderer.Render(cv);

        Assert.Contains("### Best \\*Paper\\* \\#1", markdown, StringComparison.Ordinal);
        Assert.Contains("\\<script\\>alert(1)\\</script\\>", markdown, StringComparison.Ordinal);
        Assert.Contains("Line &lt;b&gt;one&lt;/b&gt;", markdown, StringComparison.Ordinal);
        Assert.Contains("Line two", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_FormatsKnownMetaAndDropsCvOnly()
    {
        var cv = Data(sections:
        [
            new CvSectionDto("skills", "Kỹ năng",
            [
                new CvEntryDto("1", "supplement", "C#", null, null, null, false, null, null,
                    new Dictionary<string, string?>
                    {
                        ["proficiency"] = "5",
                        ["cvOnly"] = "true",
                        ["unknown"] = "x",
                    }),
            ]),
        ]);

        var markdown = CvMarkdownRenderer.Render(cv);

        Assert.Contains("Mức độ: 5", markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("cvOnly", markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("unknown", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_WrapsUrlsAndDatesEducation()
    {
        var cv = Data(sections:
        [
            new CvSectionDto("publications", "Công bố khoa học",
            [
                new CvEntryDto("1", "profile", "Paper", "Conf", "2024-05-01", null, false, null,
                    "https://example.com/p", new Dictionary<string, string?> { ["doi"] = "10.1/x" }),
            ]),
        ]);

        var markdown = CvMarkdownRenderer.Render(cv);

        Assert.Contains("<https://example.com/p>", markdown, StringComparison.Ordinal);
        Assert.Contains("Conf · 05/2024 · <https://example.com/p> · DOI: 10.1/x", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_IsDeterministic()
    {
        var cv = Data(summary: "Hello", sections:
        [
            new CvSectionDto("summary", "Giới thiệu",
            [
                new CvEntryDto("profile-summary", "profile", "Giới thiệu", null, null, null,
                    false, "Hello", null, new Dictionary<string, string?>()),
            ]),
        ]);

        Assert.Equal(CvMarkdownRenderer.Render(cv), CvMarkdownRenderer.Render(cv));
        Assert.EndsWith("\n", CvMarkdownRenderer.Render(cv), StringComparison.Ordinal);
    }
}

using Profile.Core.Cv;
using Profile.Core.Entities;
using Xunit;

namespace Profile.Tests;

public class CvRichTextTests
{
    private static string Describe(IReadOnlyList<CvRichBlock> blocks) =>
        string.Join("|", blocks.Select(block => (block.Bullet ? "•" : "") + string.Concat(block.Runs.Select(run =>
            run switch
            {
                { Bold: true, Italic: true } => $"<bi>{run.Text}</bi>",
                { Bold: true } => $"<b>{run.Text}</b>",
                { Italic: true } => $"<i>{run.Text}</i>",
                _ => run.Text,
            }))));

    [Theory]
    [InlineData("plain text", "plain text")]
    [InlineData("- one\n* two\n• three\nafter", "•one|•two|•three|after")]
    [InlineData("a **bold** and _italic_ word", "a <b>bold</b> and <i>italic</i> word")]
    [InlineData("**bold _both_**", "<b>bold </b><bi>both</bi>")]
    [InlineData("_italic **both**_", "<i>italic </i><bi>both</bi>")]
    [InlineData("snake_case_name stays", "snake_case_name stays")]
    [InlineData("2 ** 3 = 8 and a_", "2 ** 3 = 8 and a_")]
    [InlineData("unclosed **bold", "unclosed **bold")]
    [InlineData("#panic(\"x\") $y$ [z]", "#panic(\"x\") $y$ [z]")]
    [InlineData("\n\n  \n", "")]
    public void Parse_ReadsTheSupportedSubset(string input, string expected)
    {
        Assert.Equal(expected, Describe(CvRichText.Parse(input)));
    }

    private static string Markdown(string description)
    {
        var profile = new UserProfile(Guid.NewGuid(), "A");
        profile.Update("A", null, description, null, null, null, null);
        return CvMarkdownRenderer.Render(CvComposer.Compose(new CvInput(
            profile, null, [], [], [], [], [], [], [], [], [], [], [], [], null, null, null, DateTimeOffset.UnixEpoch)));
    }

    [Fact]
    public void Markdown_KeepsTheSubsetAndEscapesEverythingElse()
    {
        var markdown = Markdown("Intro **bold** _it_\n- [link](https://evil.example)\n- `code`\n1. not a list\n<img src=x>");

        Assert.Contains("Intro **bold** _it_", markdown, StringComparison.Ordinal);
        Assert.Contains("- \\[link\\](https://evil.example)\n- \\`code\\`", markdown, StringComparison.Ordinal);
        Assert.Contains("1\\. not a list", markdown, StringComparison.Ordinal);
        Assert.Contains("&lt;img src=x&gt;", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Markdown_HasOneSummaryHeadingAndTheTemplateVersion()
    {
        var markdown = Markdown("Hello");

        Assert.Equal("# A\n\n## Giới thiệu\n\n\nHello\n\n<!-- template: ats-single v1 -->\n", markdown);
    }

    [Theory]
    [InlineData("vi", "Mức độ: 4/5", "Kinh nghiệm: 3 năm", "Cấp ngày: 05/2024")]
    [InlineData("en", "Level: 4/5", "Experience: 3 years", "Issued: 05/2024")]
    public void Facts_AreLabelledAndUnknownKeysDropped(string locale, string level, string years, string issued)
    {
        var entry = new CvEntryDto("1", "profile", "T", null, null, null, false, null, null,
            new Dictionary<string, string?>
            {
                ["proficiency"] = "4",
                ["yearsOfExperience"] = "3",
                ["issuedOn"] = "2024-05-01",
                ["section"] = "Teaching",
                ["cvOnly"] = "true",
                ["whatever"] = "raw",
            });

        Assert.Equal(new[] { level, years, issued }, CvLabels.Facts(entry, locale == "en"));
    }

    [Fact]
    public void Compose_CustomSections_UseTheirTitlesAndSortOrder()
    {
        var profileId = Guid.NewGuid();
        var second = new CustomSection(profileId, "Teaching");
        second.Reorder(1);
        var first = new CustomSection(profileId, "Speaking");
        var late = new CustomSectionEntry(second.Id, "Late", null, null, null, null);
        late.Reorder(1);
        second.Entries.Add(late);
        second.Entries.Add(new CustomSectionEntry(second.Id, "Early", null, null, null, null));
        first.Entries.Add(new CustomSectionEntry(first.Id, "Talk", null, null, null, null));
        var joined = new CvSupplementItem(
            profileId, "custom", "Keynote", null, null, null, false, null, null, "{\"section\":\"Speaking\"}");
        var loose = new CvSupplementItem(
            profileId, "custom", "Loose", null, null, null, false, null, null, null);

        var cv = CvComposer.Compose(new CvInput(
            new UserProfile(Guid.NewGuid(), "A"), null, [], [], [], [], [], [], [], [], [], [],
            [second, first], [joined, loose], null, null, null, DateTimeOffset.UnixEpoch));

        Assert.All(cv.Sections, section => Assert.Equal("custom", section.Type));
        Assert.Equal(
            new[] { "Speaking: Talk, Keynote", "Teaching: Early, Late", "Khác: Loose" },
            cv.Sections.Select(s => $"{s.Title}: {string.Join(", ", s.Items.Select(i => i.Title))}").ToArray());
    }

    [Theory]
    [InlineData("{\"accent\":\"#AbC123\",\"fontSizePt\":8,\"marginCm\":3}")]
    [InlineData("{}")]
    public void Style_Valid_IsKept(string style)
    {
        Assert.Equal(style, CvStyle.Normalize(style));
    }

    [Theory]
    [InlineData("{\"accent\":\"#123\"}")]
    [InlineData("{\"accent\":\"#123456\\n\"}")]
    [InlineData("{\"accent\":123}")]
    [InlineData("{\"fontSizePt\":7.9}")]
    [InlineData("{\"fontSizePt\":15}")]
    [InlineData("{\"marginCm\":0.4}")]
    [InlineData("{\"marginCm\":null}")]
    [InlineData("{\"font\":\"Comic Sans\"}")]
    public void Style_Invalid_Throws(string style)
    {
        var error = Assert.Throws<ArgumentException>(() => CvStyle.Normalize(style));

        Assert.Equal("styleJson", error.ParamName);
    }
}

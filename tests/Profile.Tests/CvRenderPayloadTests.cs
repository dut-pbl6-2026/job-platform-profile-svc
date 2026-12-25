using Profile.Core.Cv;
using Profile.Core.Entities;
using Xunit;

namespace Profile.Tests;

/// <summary>The wording and ordering the templates rely on.</summary>
public class CvRenderPayloadTests
{
    private static CvRenderEntry Entry(string section, CvEntryDto item, string locale = "en") =>
        CvRenderPayload.From(TypstRendererTests.Cv("ats-single") with
        {
            Locale = locale,
            Sections = [new CvSectionDto(section, "S", [item])],
        }).Sections[0].Items[0];

    private static CvEntryDto Item(
        string? subtitle = null,
        string? start = null,
        string? end = null,
        bool current = false,
        string? url = null,
        params (string Key, string Value)[] meta) =>
        new("1", "profile", "T", subtitle, start, end, current, null, url,
            meta.ToDictionary(pair => pair.Key, pair => (string?)pair.Value));

    [Theory]
    [InlineData("2022-01-05", "2023-03-01", false, "en", "01/2022 – 03/2023")]
    [InlineData("2022-01-05", null, true, "en", "01/2022 – Present")]
    [InlineData("2022-01-05", null, true, "vi", "01/2022 – Hiện tại")]
    [InlineData("2022-01-05", "2022-01-30", false, "en", "01/2022")]
    [InlineData(null, null, false, "en", "")]
    public void Period_IsWordedForTheDateColumn(
        string? start, string? end, bool current, string locale, string expected)
    {
        Assert.Equal(expected, Entry("experience", Item(start: start, end: end, current: current), locale).Period);
    }

    [Fact]
    public void CertificationDates_MoveToTheDateColumn()
    {
        var entry = Entry("certifications", Item(meta:
            [("credentialId", "X-1"), ("issuedOn", "2024-05-01"), ("expiresOn", "2027-05-01")]));

        Assert.Equal("05/2024 – 05/2027", entry.Period);
        Assert.Equal(new[] { "Credential ID: X-1" }, entry.Facts);
    }

    [Theory]
    [InlineData("skills", null, "Expert · 1 year")]
    [InlineData("languages", "Native", "Bản ngữ")]
    public void CompactEntries_SayTheirLevelInOneLine(string section, string? subtitle, string expected)
    {
        var item = section == "skills"
            ? Item(meta: [("proficiency", "5"), ("yearsOfExperience", "1")])
            : Item(subtitle: subtitle);

        Assert.Equal(expected, Entry(section, item, section == "skills" ? "en" : "vi").Detail);
    }

    [Theory]
    [InlineData("https://www.linkedin.com/in/someone/", "linkedin.com/in/someone")]
    [InlineData("https://training.example.org/certification/verify/long/path/0001", "training.example.org/…")]
    public void Links_AreShownShortAndKeptWhole(string url, string label)
    {
        var entry = Entry("projects", Item(url: url));

        Assert.Equal(url, entry.Url);
        Assert.Equal(label, entry.UrlLabel);
    }

    [Fact]
    public void Contact_WordsTheBirthDate()
    {
        var cv = TypstRendererTests.Cv("ats-single") with
        {
            Locale = "vi",
            Personal = new CvPersonalDto("A", null, null, "0900", null, "1995-03-14", null),
        };

        Assert.Equal(new[] { "0900", "Sinh ngày 14/03/1995" }, CvRenderPayload.From(cv).Personal.Contact);
    }

    [Fact]
    public void Compose_OrdersExperienceNewestFirst_WithCvOnlyEntriesInPlace()
    {
        var profileId = Guid.NewGuid();
        var oldest = new WorkExperience(
            profileId, "C", "Oldest", new DateOnly(2018, 1, 1), new DateOnly(2019, 1, 1), false, null);
        var current = new WorkExperience(profileId, "C", "Current", new DateOnly(2023, 1, 1), null, true, null);
        var between = new CvSupplementItem(
            profileId, "experience", "Between", "C", new DateOnly(2020, 1, 1), new DateOnly(2021, 1, 1), false,
            null, null, null);

        var cv = CvComposer.Compose(new CvInput(
            new UserProfile(Guid.NewGuid(), "A"), null, [], [oldest, current], [], [], [], [], [], [], [], [], [],
            [between], null, null, null, DateTimeOffset.UnixEpoch));

        Assert.Equal(
            new[] { "Current", "Between", "Oldest" },
            Assert.Single(cv.Sections).Items.Select(item => item.Title).ToArray());
    }
}

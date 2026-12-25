using Profile.Core.Cv;
using Profile.Core.Entities;
using Xunit;

namespace Profile.Tests;

public class CvComposerTests
{
    private static readonly Guid ProfileId = Guid.NewGuid();
    private static readonly DateTimeOffset GeneratedAt = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);

    private static CvInput Input(
        UserProfile? profile = null,
        CvDocument? document = null,
        IReadOnlyList<Skill>? skills = null,
        IReadOnlyList<WorkExperience>? experiences = null,
        IReadOnlyList<Education>? educations = null,
        IReadOnlyList<Project>? projects = null,
        IReadOnlyList<Certification>? certifications = null,
        IReadOnlyList<Language>? languages = null,
        IReadOnlyList<Award>? awards = null,
        IReadOnlyList<VolunteerExperience>? volunteer = null,
        IReadOnlyList<Publication>? publications = null,
        IReadOnlyList<ProfileLink>? links = null,
        IReadOnlyList<CustomSection>? custom = null,
        IReadOnlyList<CvSupplementItem>? supplements = null,
        string? phone = null,
        string? address = null,
        string? dateOfBirth = null) =>
        new(
            profile ?? new UserProfile(Guid.NewGuid(), "Nguyen Van A"),
            document,
            skills ?? [],
            experiences ?? [],
            educations ?? [],
            projects ?? [],
            certifications ?? [],
            languages ?? [],
            awards ?? [],
            volunteer ?? [],
            publications ?? [],
            links ?? [],
            custom ?? [],
            supplements ?? [],
            phone,
            address,
            dateOfBirth,
            GeneratedAt);

    private static CvDocument Document(
        IReadOnlyList<string>? order = null,
        string locale = "vi",
        string template = "ats-single")
    {
        var document = new CvDocument(ProfileId);
        document.Update(template, null, order, locale);
        return document;
    }

    [Fact]
    public void Compose_Defaults()
    {
        var cv = CvComposer.Compose(Input(phone: "0901", address: "Da Nang", dateOfBirth: "1998-05-20"));

        Assert.Equal(CvComposer.SchemaVersion, cv.SchemaVersion);
        Assert.Equal("vi", cv.Locale);
        Assert.Equal("ats-single", cv.Template.Code);
        Assert.Equal("Nguyen Van A", cv.Personal.FullName);
        Assert.Equal("0901", cv.Personal.Phone);
        Assert.Equal("Da Nang", cv.Personal.Address);
        Assert.Equal(GeneratedAt, cv.GeneratedAt);
        Assert.Empty(cv.Sections);
    }

    [Fact]
    public void Compose_SummaryBecomesItsOwnSection()
    {
        var profile = new UserProfile(Guid.NewGuid(), "Nguyen Van A");
        profile.Update("Nguyen Van A", "Backend Dev", "Hello CV", null, null, null, null);

        var cv = CvComposer.Compose(Input(profile: profile));

        var section = Assert.Single(cv.Sections);
        Assert.Equal("summary", section.Type);
        Assert.Equal("Giới thiệu", section.Title);
        var entry = Assert.Single(section.Items);
        Assert.Equal("profile-summary", entry.Id);
        Assert.Equal("Hello CV", entry.Description);
        Assert.Equal("profile", entry.Source);
    }

    [Fact]
    public void Compose_OrdersSectionsAsConfiguredAndOmitsEmptyOnes()
    {
        var experience = new WorkExperience(
            ProfileId, "Acme", "Backend Dev", new DateOnly(2022, 1, 1), null, true, "Built APIs");
        var skill = new Skill(ProfileId, "C#", 5, 4);

        var cv = CvComposer.Compose(Input(
            document: Document(["experience", "skills", "awards"]),
            skills: [skill],
            experiences: [experience]));

        Assert.Equal(new[] { "experience", "skills" }, cv.Sections.Select(section => section.Type).ToArray());

        var experienceEntry = cv.Sections[0].Items[0];
        Assert.Equal("Backend Dev", experienceEntry.Title);
        Assert.Equal("Acme", experienceEntry.Subtitle);
        Assert.Equal("2022-01-01", experienceEntry.StartDate);
        Assert.True(experienceEntry.IsCurrent);
        Assert.Equal("profile", experienceEntry.Source);

        var skillEntry = cv.Sections[1].Items[0];
        Assert.Equal("5", skillEntry.Meta["proficiency"]);
        Assert.Equal("4", skillEntry.Meta["yearsOfExperience"]);
    }

    [Theory]
    [InlineData("vi", "Kỹ năng")]
    [InlineData("en", "Skills")]
    public void Compose_LocalizesSectionTitles(string locale, string expected)
    {
        var cv = CvComposer.Compose(Input(
            document: Document(["skills"], locale),
            skills: [new Skill(ProfileId, "C#", 5, 0)]));

        Assert.Equal(expected, cv.Sections[0].Title);
    }

    [Fact]
    public void Compose_AppendsSupplementsAfterProfileEntriesWithProvenance()
    {
        var supplement = new CvSupplementItem(
            ProfileId, "skills", "Rust", null, null, null, false, null, null,
            "{\"proficiency\":\"4\"}");

        var cv = CvComposer.Compose(Input(
            skills: [new Skill(ProfileId, "C#", 5, 2)],
            supplements: [supplement]));

        var items = cv.Sections.Single(section => section.Type == "skills").Items;
        Assert.Equal(2, items.Count);
        Assert.Equal("C#", items[0].Title);
        Assert.Equal("Rust", items[1].Title);
        Assert.Equal("supplement", items[1].Source);
        Assert.Equal("true", items[1].Meta["cvOnly"]);
        Assert.Equal("4", items[1].Meta["proficiency"]);
    }

    [Fact]
    public void Compose_ExcludesPromotedSupplements()
    {
        var supplement = new CvSupplementItem(
            ProfileId, "awards", "Best Paper", null, null, null, false, null, null, null);
        supplement.MarkPromoted(Guid.NewGuid());

        var cv = CvComposer.Compose(Input(supplements: [supplement]));

        Assert.Empty(cv.Sections);
    }

    [Fact]
    public void Compose_MapsEducation()
    {
        var education = new Education(
            ProfileId, "HUST", "BSc", "CS", new DateOnly(2018, 9, 1), new DateOnly(2022, 6, 1), "3.6");

        var cv = CvComposer.Compose(Input(educations: [education]));

        var entry = cv.Sections.Single(section => section.Type == "education").Items[0];
        Assert.Equal("HUST", entry.Title);
        Assert.Equal("BSc · CS", entry.Subtitle);
        Assert.Equal("3.6", entry.Meta["grade"]);
    }

    [Fact]
    public void Compose_MapsCustomSectionEntries()
    {
        var section = new CustomSection(ProfileId, "Teaching");
        section.Entries.Add(new CustomSectionEntry(
            section.Id, "TA", "Math", new DateOnly(2020, 1, 1), null, "Tutored"));

        var cv = CvComposer.Compose(Input(custom: [section]));

        var entry = cv.Sections.Single(s => s.Type == "custom").Items[0];
        Assert.Equal("TA", entry.Title);
        Assert.Equal("Math", entry.Subtitle);
        Assert.Equal("Teaching", entry.Meta["section"]);
    }

    [Fact]
    public void Compose_ReflectsTemplateConfiguration()
    {
        var cv = CvComposer.Compose(Input(
            document: Document(["skills"], "en", "modern-two-column"),
            skills: [new Skill(ProfileId, "C#", 5, 0)]));

        Assert.Equal("modern-two-column", cv.Template.Code);
        Assert.Equal("Modern two-column", cv.Template.Name);
        Assert.Equal(1, cv.Template.Version);
    }
}

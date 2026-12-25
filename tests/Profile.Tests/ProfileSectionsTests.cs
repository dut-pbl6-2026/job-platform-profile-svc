using Profile.Core.Entities;
using Xunit;

namespace Profile.Tests;

public class ProfileSectionsTests
{
    private static readonly Guid ProfileId = Guid.NewGuid();

    [Fact]
    public void Project_Valid_RoundTripsAndUpdates()
    {
        var project = new Project(ProfileId, "  Job Platform  ", "Backend",
            "Microservices", "https://github.com/example/job", new DateOnly(2025, 1, 1), null, true);

        Assert.Equal("Job Platform", project.Name);
        Assert.Equal("Backend", project.Role);
        Assert.True(project.IsCurrent);

        project.Update("Job Platform 2", "Lead", "Desc", "https://example.com", new DateOnly(2025, 2, 1), new DateOnly(2025, 3, 1), false);

        Assert.Equal("Job Platform 2", project.Name);
        Assert.Equal(new DateOnly(2025, 3, 1), project.EndDate);
    }

    [Fact]
    public void Project_EndBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Project(
            ProfileId, "P", null, null, null, new DateOnly(2025, 2, 1), new DateOnly(2025, 1, 1), false));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative")]
    [InlineData("https://user:secret@example.com")]
    public void Project_InvalidUrl_Throws(string url)
    {
        Assert.Throws<ArgumentException>(() =>
            new Project(ProfileId, "P", null, null, url, null, null, false));
    }

    [Fact]
    public void Project_Update_InvalidUrl_DoesNotMutate()
    {
        var project = new Project(ProfileId, "Original", null, null, null, null, null, false);

        Assert.Throws<ArgumentException>(() =>
            project.Update("Changed", null, null, "http://example.com", null, null, false));

        Assert.Equal("Original", project.Name);
    }

    [Fact]
    public void Certification_ExpiryBeforeIssue_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Certification(
            ProfileId, "Azure", "Microsoft", null, null,
            new DateOnly(2025, 1, 1), new DateOnly(2024, 1, 1)));
    }

    [Fact]
    public void Language_UnknownLevel_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Language(ProfileId, "English", "Native-ish"));
    }

    [Fact]
    public void Language_KnownLevel_Creates()
    {
        var language = new Language(ProfileId, "English", "Fluent");

        Assert.Equal("Fluent", language.Level);
    }

    [Fact]
    public void ProfileLink_RequiresHttpsUrl()
    {
        Assert.Throws<ArgumentException>(() => new ProfileLink(ProfileId, "GitHub", "http://github.com/me"));

        var link = new ProfileLink(ProfileId, "GitHub", "https://github.com/me");

        Assert.Equal("https://github.com/me", link.Url);
    }

    [Fact]
    public void CustomSectionEntry_EndBeforeStart_Throws()
    {
        var section = new CustomSection(ProfileId, "Teaching");

        Assert.Throws<ArgumentException>(() => new CustomSectionEntry(
            section.Id, "TA", null, new DateOnly(2025, 2, 1), new DateOnly(2025, 1, 1), null));
    }

    [Fact]
    public void Volunteer_CurrentAllowsNoEndDate()
    {
        var volunteer = new VolunteerExperience(
            ProfileId, "NGO", "Mentor", new DateOnly(2024, 1, 1), null, true, null);

        Assert.True(volunteer.IsCurrent);
        Assert.Null(volunteer.EndDate);
    }

    [Fact]
    public void Publication_Valid_RoundTrips()
    {
        var publication = new Publication(
            ProfileId, "A Paper", "Conf", new DateOnly(2024, 5, 1), "https://example.com/p", "10.1/abc", "Abstract");

        Assert.Equal("A Paper", publication.Title);
        Assert.Equal("10.1/abc", publication.Doi);
    }
}

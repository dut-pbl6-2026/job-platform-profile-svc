using Profile.Core.Cv;
using Profile.Core.Entities;
using Xunit;

namespace Profile.Tests;

public class CvDomainTests
{
    private static readonly Guid ProfileId = Guid.NewGuid();

    [Fact]
    public void Document_Defaults()
    {
        var document = new CvDocument(ProfileId);

        Assert.Equal("ats-single", document.TemplateCode);
        Assert.Equal("vi", document.Locale);
        Assert.Equal("{}", document.StyleJson);
        Assert.Equal(1, document.Version);
        Assert.Equal(CvSectionKeys.DefaultOrder, document.SectionOrder);
    }

    [Fact]
    public void Document_Update_ValidatesAndBumpsVersion()
    {
        var document = new CvDocument(ProfileId);

        document.Update("modern-two-column", "{\"accent\":\"#123456\"}", ["skills", "experience"], "en");

        Assert.Equal("modern-two-column", document.TemplateCode);
        Assert.Equal(1, document.TemplateVersion);
        Assert.Equal("en", document.Locale);
        Assert.Equal(2, document.Version);
        Assert.Equal(["skills", "experience"], document.SectionOrder);
    }

    [Fact]
    public void Document_UnknownTemplate_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new CvDocument(ProfileId).Update("missing", null, null, "vi"));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    public void Document_UnsupportedLocale_Throws(string locale)
    {
        Assert.Throws<ArgumentException>(() =>
            new CvDocument(ProfileId).Update("ats-single", null, null, locale));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    public void Document_InvalidStyle_Throws(string style)
    {
        Assert.Throws<ArgumentException>(() =>
            new CvDocument(ProfileId).Update("ats-single", style, null, "vi"));
    }

    [Fact]
    public void Document_UnknownSection_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new CvDocument(ProfileId).Update("ats-single", null, ["unknown"], "vi"));
    }

    [Fact]
    public void Document_EmptySectionOrder_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new CvDocument(ProfileId).Update("ats-single", null, [], "vi"));
    }

    [Fact]
    public void Supplement_RoundTripsPayload()
    {
        var item = new CvSupplementItem(
            ProfileId, "projects", "Side Project", "Role", new DateOnly(2025, 1, 1),
            null, true, "Desc", "https://example.com", "{\"tech\":\"C#\"}");

        Assert.Equal("Side Project", item.Title);
        Assert.Equal("C#", item.Payload["tech"]);
        Assert.False(item.IsPromoted);
    }

    [Fact]
    public void Supplement_UnknownSection_Throws()
    {
        Assert.Throws<ArgumentException>(() => new CvSupplementItem(
            ProfileId, "unknown", "Title", null, null, null, false, null, null, null));
    }

    [Fact]
    public void Supplement_InvalidUrl_Throws()
    {
        Assert.Throws<ArgumentException>(() => new CvSupplementItem(
            ProfileId, "projects", "Title", null, null, null, false, null, "http://example.com", null));
    }

    [Fact]
    public void Supplement_InvalidPayload_Throws()
    {
        Assert.Throws<ArgumentException>(() => new CvSupplementItem(
            ProfileId, "projects", "Title", null, null, null, false, null, null, "[]"));
    }

    [Fact]
    public void Supplement_MarkPromoted_OnlyOnce()
    {
        var item = new CvSupplementItem(
            ProfileId, "awards", "Best Paper", null, null, null, false, null, null, null);
        var entityId = Guid.NewGuid();

        item.MarkPromoted(entityId);

        Assert.True(item.IsPromoted);
        Assert.Equal(entityId, item.PromotedEntityId);
        Assert.Throws<InvalidOperationException>(() => item.MarkPromoted(Guid.NewGuid()));
    }

    [Fact]
    public void Supplement_Update_InvalidInput_DoesNotMutate()
    {
        var item = new CvSupplementItem(
            ProfileId, "awards", "Original", null, null, null, false, null, null, null);

        Assert.Throws<ArgumentException>(() =>
            item.Update("awards", "Changed", null, null, null, false, null, "http://example.com", null));

        Assert.Equal("Original", item.Title);
    }
}

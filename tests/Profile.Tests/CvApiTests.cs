using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Profile.Tests;

/// <summary>
/// DB-backed tests for the CV builder endpoints (SRS Part 11, CVB-01..08). Shares the
/// <see cref="ProfileApiFixture"/> database and isolates by fresh user id, like ProfileApiTests.
/// </summary>
[Collection("ProfileApi")]
public class CvApiTests(ProfileApiFixture fixture)
{
    private static string NewUser() => Guid.NewGuid().ToString();

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string userId, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(userId));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await fixture.Client.SendAsync(request);
    }

    private static async Task<JsonDocument> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private async Task CreateProfileAsync(string user)
    {
        var response = await SendAsync(HttpMethod.Put, "/api/profiles/me", user, new
        {
            fullName = "Nguyễn Văn An",
            phone = "0901234567",
            address = "Đà Nẵng",
            headline = "Backend Developer",
            summary = "Kỹ sư phần mềm.",
            dateOfBirth = "1998-05-20",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetCv_WithoutProfile_ReturnsAnEmptyDocument()
    {
        var user = NewUser();

        var response = await SendAsync(HttpMethod.Get, "/api/cv", user);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await JsonAsync(response);
        var root = document.RootElement;
        Assert.Equal("", root.GetProperty("personal").GetProperty("fullName").GetString());
        Assert.Equal("ats-single", root.GetProperty("template").GetProperty("code").GetString());
        Assert.Equal(0, root.GetProperty("documentVersion").GetInt32());
        Assert.Empty(root.GetProperty("sections").EnumerateArray());

        // Reading creates nothing.
        var profile = await SendAsync(HttpMethod.Get, "/api/profiles/me", user);
        Assert.Equal(HttpStatusCode.NotFound, profile.StatusCode);

        var export = await SendAsync(HttpMethod.Get, "/api/cv/export?format=markdown", user);
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/cv")]
    [InlineData("PUT", "/api/cv")]
    [InlineData("GET", "/api/cv/templates")]
    [InlineData("GET", "/api/cv/export?format=pdf")]
    [InlineData("GET", "/api/cv/supplements")]
    [InlineData("POST", "/api/cv/supplements")]
    [InlineData("PUT", "/api/cv/supplements/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/cv/supplements/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/cv/supplements/00000000-0000-0000-0000-000000000001/promote")]
    public async Task Cv_WithoutToken_Returns401(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "PUT" or "POST")
            request.Content = JsonContent.Create(new { });
        request.Headers.Add("X-User-Id", NewUser());

        var response = await fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Supplements_CanBeAddedBeforeTheProfileExists()
    {
        var user = NewUser();
        var create = await SendAsync(HttpMethod.Post, "/api/cv/supplements", user, new
        {
            sectionType = "awards",
            title = "Best paper",
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        using var cv = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/cv", user));

        // The auto-created profile's placeholder name never reaches the CV.
        Assert.Equal("", cv.RootElement.GetProperty("personal").GetProperty("fullName").GetString());
        Assert.Single(cv.RootElement.GetProperty("sections").EnumerateArray());

        using var list = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/cv/supplements", user));
        var item = Assert.Single(list.RootElement.EnumerateArray());
        Assert.Equal("awards", item.GetProperty("sectionType").GetString());
        Assert.False(item.GetProperty("isPromoted").GetBoolean());

        using var other = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/cv/supplements", NewUser()));
        Assert.Empty(other.RootElement.EnumerateArray());
    }

    [Theory]
    [InlineData("{\"colour\":\"#123456\"}")]
    [InlineData("{\"accent\":\"red\"}")]
    [InlineData("{\"fontSizePt\":\"11\"}")]
    [InlineData("{\"marginCm\":12}")]
    [InlineData("[]")]
    [InlineData("{")]
    public async Task PutCv_InvalidStyle_Returns400(string styleJson)
    {
        var response = await SendAsync(HttpMethod.Put, "/api/cv", NewUser(), new { styleJson });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await JsonAsync(response);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("styleJson", out _));
    }

    [Fact]
    public async Task Promote_Experience_And_Education_MoveIntoTheProfile()
    {
        var user = NewUser();
        var experience = await CreateSupplementAsync(user, new
        {
            sectionType = "experience",
            title = "Backend Developer",
            subtitle = "Acme",
            startDate = "2023-01-01",
            isCurrent = true,
            description = "- Built **APIs**",
        });
        var education = await CreateSupplementAsync(user, new
        {
            sectionType = "education",
            title = "HUST",
            subtitle = "BSc",
            startDate = "2018-09-01",
            endDate = "2022-06-01",
            description = "Thesis on _compilers_",
            payloadJson = "{\"field\":\"CS\",\"grade\":\"3.6\"}",
        });

        foreach (var id in new[] { experience, education })
        {
            var promote = await SendAsync(HttpMethod.Post, $"/api/cv/supplements/{id}/promote", user);
            Assert.Equal(HttpStatusCode.OK, promote.StatusCode);

            var again = await SendAsync(HttpMethod.Post, $"/api/cv/supplements/{id}/promote", user);
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        }

        using var me = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/profiles/me", user));
        var job = Assert.Single(me.RootElement.GetProperty("experiences").EnumerateArray());
        Assert.Equal("Acme", job.GetProperty("company").GetString());
        Assert.Equal("Backend Developer", job.GetProperty("title").GetString());
        Assert.Equal("- Built **APIs**", job.GetProperty("description").GetString());

        var school = Assert.Single(me.RootElement.GetProperty("educations").EnumerateArray());
        Assert.Equal("HUST", school.GetProperty("institution").GetString());
        Assert.Equal("BSc", school.GetProperty("degree").GetString());
        Assert.Equal("CS", school.GetProperty("field").GetString());
        Assert.Equal("3.6", school.GetProperty("grade").GetString());
        Assert.Equal("Thesis on _compilers_", school.GetProperty("description").GetString());
    }

    [Theory]
    [InlineData("experience", "Acme", null, "startDate")]
    [InlineData("experience", null, "2023-01-01", "subtitle")]
    [InlineData("education", null, null, "startDate")]
    [InlineData("summary", null, null, "sectionType")]
    public async Task Promote_WithoutRequiredData_Returns400(
        string sectionType, string? subtitle, string? startDate, string field)
    {
        var user = NewUser();
        var id = await CreateSupplementAsync(user, new { sectionType, title = "Entry", subtitle, startDate });

        var response = await SendAsync(HttpMethod.Post, $"/api/cv/supplements/{id}/promote", user);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await JsonAsync(response);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Promote_CustomEntries_GroupUnderTheirSectionTitle()
    {
        var user = NewUser();
        foreach (var title in new[] { "TA", "Grader" })
        {
            var id = await CreateSupplementAsync(user, new
            {
                sectionType = "custom",
                title,
                payloadJson = "{\"section\":\"Teaching\"}",
            });
            var promote = await SendAsync(HttpMethod.Post, $"/api/cv/supplements/{id}/promote", user);
            Assert.Equal(HttpStatusCode.OK, promote.StatusCode);
        }

        using var me = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/profiles/me", user));
        var section = Assert.Single(me.RootElement.GetProperty("customSections").EnumerateArray());
        Assert.Equal("Teaching", section.GetProperty("title").GetString());
        Assert.Equal(
            new[] { "TA", "Grader" },
            section.GetProperty("entries").EnumerateArray().Select(x => x.GetProperty("title").GetString()).ToArray());
    }

    private async Task<Guid> CreateSupplementAsync(string user, object body)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/cv/supplements", user, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var created = await JsonAsync(response);
        return created.RootElement.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task PutCv_CreatesTheDocument_AndGetReturnsIt()
    {
        var user = NewUser();
        await CreateProfileAsync(user);

        var put = await SendAsync(HttpMethod.Put, "/api/cv", user, new
        {
            templateCode = "modern-two-column",
            locale = "en",
            sectionOrder = new[] { "skills", "experience" },
            styleJson = "{\"accent\":\"#123456\",\"fontSizePt\":11}",
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var get = await SendAsync(HttpMethod.Get, "/api/cv", user);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        using var document = await JsonAsync(get);
        var root = document.RootElement;
        Assert.Equal("modern-two-column", root.GetProperty("template").GetProperty("code").GetString());
        Assert.Equal("en", root.GetProperty("locale").GetString());
        Assert.Equal(
            new[] { "skills", "experience" },
            root.GetProperty("sectionOrder").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal("Nguyễn Văn An", root.GetProperty("personal").GetProperty("fullName").GetString());
        Assert.Equal("0901234567", root.GetProperty("personal").GetProperty("phone").GetString());
        Assert.True(root.GetProperty("documentVersion").GetInt32() > 0);
    }

    [Fact]
    public async Task PutCv_StaleVersion_Returns409()
    {
        var user = NewUser();

        var first = await SendAsync(HttpMethod.Put, "/api/cv", user, new { templateCode = "ats-single" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var created = await JsonAsync(first);
        var version = created.RootElement.GetProperty("version").GetInt32();

        var stale = await SendAsync(HttpMethod.Put, "/api/cv", user, new
        {
            templateCode = "minimal-academic",
            version = version + 99,
        });

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task PutCv_UnknownTemplate_Returns400()
    {
        var response = await SendAsync(HttpMethod.Put, "/api/cv", NewUser(), new
        {
            templateCode = "does-not-exist",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Supplement_CreateAppearsInTheCv_ThenPromotesIntoTheProfile()
    {
        var user = NewUser();
        await CreateProfileAsync(user);

        var create = await SendAsync(HttpMethod.Post, "/api/cv/supplements", user, new
        {
            sectionType = "projects",
            title = "Side project",
            subtitle = "Developer",
            startDate = "2025-01-01",
            isCurrent = true,
            description = "A CV-only project.",
            url = "https://example.com/project",
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        using var created = await JsonAsync(create);
        var supplementId = created.RootElement.GetProperty("id").GetGuid();

        using (var before = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/cv", user)))
        {
            var types = before.RootElement.GetProperty("sections")
                .EnumerateArray()
                .Select(section => section.GetProperty("type").GetString())
                .ToArray();
            Assert.Contains("projects", types);

            var entry = ProjectsSection(before).GetProperty("items").EnumerateArray().First();
            Assert.Equal("Side project", entry.GetProperty("title").GetString());
            Assert.Equal("supplement", entry.GetProperty("source").GetString());
        }

        var promote = await SendAsync(
            HttpMethod.Post, $"/api/cv/supplements/{supplementId}/promote", user);
        Assert.Equal(HttpStatusCode.OK, promote.StatusCode);

        using (var after = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/cv", user)))
        {
            var items = ProjectsSection(after).GetProperty("items");
            Assert.Equal(1, items.GetArrayLength());
            var entry = items.EnumerateArray().First();
            Assert.Equal("Side project", entry.GetProperty("title").GetString());
            Assert.Equal("profile", entry.GetProperty("source").GetString());
        }

        var skillCreate = await SendAsync(HttpMethod.Post, "/api/cv/supplements", user, new
        {
            sectionType = "skills",
            title = "Rust",
            payloadJson = "{\"proficiency\":\"4\"}",
        });
        using var skillBody = await JsonAsync(skillCreate);
        var skillId = skillBody.RootElement.GetProperty("id").GetGuid();

        var skillPromote = await SendAsync(
            HttpMethod.Post, $"/api/cv/supplements/{skillId}/promote", user);
        Assert.Equal(HttpStatusCode.OK, skillPromote.StatusCode);

        using var withSkill = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/cv", user));
        var skills = withSkill.RootElement.GetProperty("sections").EnumerateArray()
            .Single(section => section.GetProperty("type").GetString() == "skills");
        Assert.Contains(
            skills.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("title").GetString() == "Rust"
                    && item.GetProperty("source").GetString() == "profile");
    }

    [Fact]
    public async Task Supplement_OfAnotherUser_Returns404()
    {
        var owner = NewUser();
        var create = await SendAsync(HttpMethod.Post, "/api/cv/supplements", owner, new
        {
            sectionType = "awards",
            title = "Best paper",
        });
        using var created = await JsonAsync(create);
        var supplementId = created.RootElement.GetProperty("id").GetGuid();

        var delete = await SendAsync(
            HttpMethod.Delete, $"/api/cv/supplements/{supplementId}", NewUser());

        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Export_JsonAndMarkdown_ReturnFiles()
    {
        var user = NewUser();
        await CreateProfileAsync(user);

        var json = await SendAsync(HttpMethod.Get, "/api/cv/export?format=json", user);
        Assert.Equal(HttpStatusCode.OK, json.StatusCode);
        Assert.Equal("application/json", json.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(json.Content.Headers.ContentDisposition?.FileName);
        using var document = await JsonAsync(json);
        Assert.Equal("Nguyễn Văn An", document.RootElement.GetProperty("personal").GetProperty("fullName").GetString());

        var markdown = await SendAsync(HttpMethod.Get, "/api/cv/export?format=markdown", user);
        Assert.Equal(HttpStatusCode.OK, markdown.StatusCode);
        var text = await markdown.Content.ReadAsStringAsync();
        Assert.Contains("# Nguyễn Văn An", text, StringComparison.Ordinal);
        Assert.Contains("## Giới thiệu", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Export_PdfWithoutRenderer_Returns503()
    {
        var user = NewUser();
        await CreateProfileAsync(user);

        var response = await SendAsync(HttpMethod.Get, "/api/cv/export?format=pdf", user);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Templates_ReturnsTheCatalogAndSectionKeys()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/cv/templates", NewUser());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await JsonAsync(response);
        var root = document.RootElement;
        Assert.Contains(
            "ats-single",
            root.GetProperty("templates").EnumerateArray().Select(item => item.GetProperty("code").GetString()));
        Assert.Contains(
            "projects",
            root.GetProperty("sections").EnumerateArray().Select(item => item.GetString()));
    }

    private static JsonElement ProjectsSection(JsonDocument cv) =>
        cv.RootElement.GetProperty("sections")
            .EnumerateArray()
            .Single(section => section.GetProperty("type").GetString() == "projects");
}

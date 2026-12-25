using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Profile.Tests;

/// <summary>DB-backed tests for the extended profile sections (CVB-01).</summary>
[Collection("ProfileApi")]
public class SectionApiTests(ProfileApiFixture fixture)
{
    /// <summary>Route segment, response property, a valid body, a changed body and the changed field.</summary>
    public static TheoryData<string, string, string, string, string> Sections => new()
    {
        {
            "projects", "projects",
            """{"name":"Platform","role":"Lead","description":"- **Fast**","url":"https://example.com/p","startDate":"2025-01-01","isCurrent":true}""",
            """{"name":"Changed","isCurrent":false}""", "name"
        },
        {
            "certifications", "certifications",
            """{"name":"AZ-204","issuer":"Microsoft","credentialId":"X1","credentialUrl":"https://example.com/c","issuedOn":"2025-01-01","expiresOn":"2027-01-01"}""",
            """{"name":"Changed"}""", "name"
        },
        { "languages", "languages", """{"name":"English","level":"Fluent"}""", """{"name":"Changed","level":"Native"}""", "name" },
        {
            "awards", "awards",
            """{"title":"Best paper","issuer":"ACM","awardedOn":"2024-05-01","description":"For work"}""",
            """{"title":"Changed"}""", "title"
        },
        {
            "volunteer", "volunteer",
            """{"organization":"Red Cross","role":"Mentor","startDate":"2024-01-01","isCurrent":true}""",
            """{"organization":"Changed","isCurrent":false}""", "organization"
        },
        {
            "publications", "publications",
            """{"title":"A paper","venue":"ICSE","publishedOn":"2024-05-01","url":"https://example.com/a","doi":"10.1/x"}""",
            """{"title":"Changed"}""", "title"
        },
        {
            "links", "links",
            """{"label":"GitHub","url":"https://github.com/me"}""",
            """{"label":"Changed","url":"https://github.com/you"}""", "label"
        },
        { "custom-sections", "customSections", """{"title":"Teaching"}""", """{"title":"Changed"}""", "title" },
    };

    private static string NewUser() => Guid.NewGuid().ToString();

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string? userId, string? json = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (userId is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(userId));
        if (json is not null)
            request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        return await fixture.Client.SendAsync(request);
    }

    private async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{(int)response.StatusCode}: {text}");
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private async Task<Guid> CreateAsync(string user, string url, string json) =>
        (await ReadAsync(await SendAsync(HttpMethod.Post, url, user, json), HttpStatusCode.Created))
        .GetProperty("id").GetGuid();

    private async Task<JsonElement[]> MineAsync(string user, string property) =>
        (await ReadAsync(await SendAsync(HttpMethod.Get, "/api/profiles/me", user), HttpStatusCode.OK))
        .GetProperty(property).EnumerateArray().ToArray();

    private static string Order(params Guid[] ids) => JsonSerializer.Serialize(new { ids });

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task Section_CreateUpdateDelete_ShowsInPrivateAndPublicProfile(
        string route, string property, string body, string changed, string changedField)
    {
        var user = NewUser();
        var url = $"/api/profiles/{route}";

        var id = await CreateAsync(user, url, body);

        var created = Assert.Single(await MineAsync(user, property));
        Assert.Equal(id, created.GetProperty("id").GetGuid());
        foreach (var expected in JsonDocument.Parse(body).RootElement.EnumerateObject())
            Assert.Equal(expected.Value.ToString(), created.GetProperty(expected.Name).ToString());

        var shared = await ReadAsync(
            await SendAsync(HttpMethod.Get, $"/api/profiles/{user}", NewUser()), HttpStatusCode.OK);
        Assert.Single(shared.GetProperty(property).EnumerateArray());

        var updated = await ReadAsync(
            await SendAsync(HttpMethod.Put, $"{url}/{id}", user, changed), HttpStatusCode.OK);
        Assert.Equal("Changed", updated.GetProperty(changedField).GetString());
        Assert.Equal("Changed", Assert.Single(await MineAsync(user, property)).GetProperty(changedField).GetString());

        var delete = await SendAsync(HttpMethod.Delete, $"{url}/{id}", user);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(await MineAsync(user, property));
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task Section_OfAnotherUser_IsNotFoundAndUntouched(
        string route, string property, string body, string changed, string changedField)
    {
        var owner = NewUser();
        var attacker = NewUser();
        var url = $"/api/profiles/{route}";
        var id = await CreateAsync(owner, url, body);
        var before = Assert.Single(await MineAsync(owner, property)).GetProperty(changedField).GetString();

        var update = await SendAsync(HttpMethod.Put, $"{url}/{id}", attacker, changed);
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        var delete = await SendAsync(HttpMethod.Delete, $"{url}/{id}", attacker);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        var reorder = await SendAsync(HttpMethod.Put, $"{url}/order", attacker, Order(id));
        Assert.Equal(HttpStatusCode.BadRequest, reorder.StatusCode);

        Assert.Equal(before, Assert.Single(await MineAsync(owner, property)).GetProperty(changedField).GetString());
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task Section_Reorder_ChangesTheOrder(
        string route, string property, string body, string changed, string changedField)
    {
        var user = NewUser();
        var url = $"/api/profiles/{route}";
        var first = await CreateAsync(user, url, body);
        var second = await CreateAsync(user, url, changed);
        Assert.Equal(new[] { first, second }, await IdsAsync());

        var reorder = await SendAsync(HttpMethod.Put, $"{url}/order", user, Order(second, first));
        Assert.Equal(HttpStatusCode.NoContent, reorder.StatusCode);
        Assert.Equal(new[] { second, first }, await IdsAsync());
        Assert.Equal("Changed", (await MineAsync(user, property))[0].GetProperty(changedField).GetString());

        foreach (var invalid in new[] { Order(first), Order(first, first), Order(first, Guid.NewGuid()), "{}" })
        {
            var rejected = await SendAsync(HttpMethod.Put, $"{url}/order", user, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        }

        async Task<Guid[]> IdsAsync() =>
            (await MineAsync(user, property)).Select(x => x.GetProperty("id").GetGuid()).ToArray();
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task Section_WithoutToken_Returns401(
        string route, string property, string body, string changed, string changedField)
    {
        var url = $"/api/profiles/{route}";
        var id = Guid.NewGuid();

        foreach (var response in new[]
                 {
                     await SendAsync(HttpMethod.Post, url, null, body),
                     await SendAsync(HttpMethod.Put, $"{url}/{id}", null, changed),
                     await SendAsync(HttpMethod.Delete, $"{url}/{id}", null),
                     await SendAsync(HttpMethod.Put, $"{url}/order", null, Order()),
                 })
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        Assert.NotEmpty(property + changedField);
    }

    [Theory]
    [InlineData("projects", """{"name":null}""", "name")]
    [InlineData("projects", """{"name":"P","url":"http://example.com"}""", "url")]
    [InlineData("languages", """{"name":"English","level":"Native-ish"}""", "level")]
    [InlineData("certifications", """{"name":"C","issuedOn":"2025-01-01","expiresOn":"2024-01-01"}""", "expiresOn")]
    [InlineData("links", """{"label":"GitHub"}""", "url")]
    [InlineData("custom-sections", """{"title":"  "}""", "title")]
    public async Task Section_InvalidInput_Returns400_AndCreatesNothing(string route, string body, string field)
    {
        var user = NewUser();

        var problem = await ReadAsync(
            await SendAsync(HttpMethod.Post, $"/api/profiles/{route}", user, body), HttpStatusCode.BadRequest);

        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
        var me = await SendAsync(HttpMethod.Get, "/api/profiles/me", user);
        Assert.Equal(HttpStatusCode.NotFound, me.StatusCode);
    }

    [Fact]
    public async Task CustomEntries_CrudReorderAndOwnership()
    {
        var owner = NewUser();
        var attacker = NewUser();
        var sectionId = await CreateAsync(owner, "/api/profiles/custom-sections", """{"title":"Teaching"}""");
        var url = $"/api/profiles/custom-sections/{sectionId}/entries";

        var first = await CreateAsync(owner, url, """{"title":"TA","subtitle":"Math","startDate":"2020-01-01"}""");
        var second = await CreateAsync(owner, url, """{"title":"Grader"}""");

        foreach (var response in new[]
                 {
                     await SendAsync(HttpMethod.Post, url, attacker, """{"title":"Intruder"}"""),
                     await SendAsync(HttpMethod.Put, $"{url}/{first}", attacker, """{"title":"Intruder"}"""),
                     await SendAsync(HttpMethod.Delete, $"{url}/{first}", attacker),
                     await SendAsync(HttpMethod.Put, $"{url}/order", attacker, Order(second, first)),
                 })
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var invalid = await SendAsync(
            HttpMethod.Put, $"{url}/{first}", owner, """{"title":"TA","startDate":"2021-01-01","endDate":"2020-01-01"}""");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var update = await SendAsync(HttpMethod.Put, $"{url}/{first}", owner, """{"title":"Lead TA"}""");
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var reorder = await SendAsync(HttpMethod.Put, $"{url}/order", owner, Order(second, first));
        Assert.Equal(HttpStatusCode.NoContent, reorder.StatusCode);

        var section = Assert.Single(await MineAsync(owner, "customSections"));
        Assert.Equal(
            new[] { "Grader", "Lead TA" },
            section.GetProperty("entries").EnumerateArray().Select(x => x.GetProperty("title").GetString()).ToArray());

        var delete = await SendAsync(HttpMethod.Delete, $"{url}/{second}", owner);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var deleteSection = await SendAsync(HttpMethod.Delete, $"/api/profiles/custom-sections/{sectionId}", owner);
        Assert.Equal(HttpStatusCode.NoContent, deleteSection.StatusCode);
        Assert.Empty(await MineAsync(owner, "customSections"));
    }

    [Fact]
    public async Task Education_DescriptionRoundTripsAndIsLengthChecked()
    {
        var user = NewUser();
        var id = await CreateAsync(
            user, "/api/profiles/educations",
            """{"institution":"HUST","startDate":"2018-09-01","description":"- Honours"}""");
        Assert.Equal("- Honours", Assert.Single(await MineAsync(user, "educations")).GetProperty("description").GetString());

        var tooLong = JsonSerializer.Serialize(new
        {
            institution = "HUST",
            startDate = "2018-09-01",
            description = new string('x', 2001),
        });
        var response = await SendAsync(HttpMethod.Put, $"/api/profiles/educations/{id}", user, tooLong);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

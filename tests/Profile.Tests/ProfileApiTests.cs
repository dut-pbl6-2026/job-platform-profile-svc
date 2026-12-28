using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Profile.Tests.Auth;
using Profile.Api.Bootstrap;
using Npgsql;
using Xunit;

namespace Profile.Tests;

/// <summary>
/// API integration tests — full stack (Minimal API → EF Npgsql → Postgres).
/// Shares one <see cref="ProfileApiFixture"/> (single test database);
/// tests isolate by using a fresh user id each.
/// Needs Postgres: local dev (localhost:5432) or CI service.
/// Env overrides: TEST_POSTGRES (server conn), TEST_PROFILE_DB (db name).
/// </summary>
[Collection("ProfileApi")]
public class ProfileApiTests(ProfileApiFixture fixture)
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

    private static async Task<JsonDocument> AsJsonAsync(HttpResponseMessage res)
    {
        var text = await res.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text);
    }

    // ── PROFILE-01-01 / 05 ────────────────────────────────────────────────
    [Fact]
    public async Task PutMe_ThenGetMe_ReturnsDecryptedPii()
    {
        var user = NewUser();

        var put = await SendAsync(HttpMethod.Put, "/api/profiles/me", user, new
        {
            fullName = "Nguyen Van A",
            phone = "0901234567",
            address = "123 Le Duan, Da Nang",
            headline = "Backend Dev",
            summary = (string?)null,
            avatarUrl = (string?)null,
            dateOfBirth = "1998-05-20",
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var get = await SendAsync(HttpMethod.Get, "/api/profiles/me", user);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        using var doc = await AsJsonAsync(get);
        var root = doc.RootElement;
        Assert.Equal("Nguyen Van A", root.GetProperty("fullName").GetString());
        Assert.Equal("0901234567", root.GetProperty("phone").GetString());
        Assert.Equal("123 Le Duan, Da Nang", root.GetProperty("address").GetString());
        Assert.Equal("1998-05-20", root.GetProperty("dateOfBirth").GetString());
    }

    [Fact]
    public async Task GetMe_WithoutToken_Returns401()
    {
        var res = await fixture.Client.GetAsync("/api/profiles/me");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task PutMe_WithoutToken_Returns401_AndWritesNothing()
    {
        var user = NewUser();
        var res = await fixture.Client.PutAsJsonAsync("/api/profiles/me", new { fullName = "Anonymous" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var get = await SendAsync(HttpMethod.Get, "/api/profiles/me", user);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    // ── PROFILE-01-01: avatar URL boundary validation (https only, max 512) ──
    [Theory]
    [InlineData("javascript:alert(document.cookie)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==")]
    [InlineData("http://example.com/avatar.png")]
    [InlineData("ftp://example.com/avatar.png")]
    [InlineData("/relative/avatar.png")]
    [InlineData("https://user:secret@example.com/avatar.png")]
    [InlineData("https://")]
    [InlineData("https://example.com/a b.png")]
    public async Task PutMe_AvatarUrlNotHttps_Returns400(string avatarUrl)
    {
        var res = await SendAsync(HttpMethod.Put, "/api/profiles/me", NewUser(), new
        {
            fullName = "Avatar Tester",
            avatarUrl,
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var text = await res.Content.ReadAsStringAsync();
        Assert.Contains("avatarurl", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PutMe_AvatarUrlTooLong_Returns400()
    {
        var res = await SendAsync(HttpMethod.Put, "/api/profiles/me", NewUser(), new
        {
            fullName = "Avatar Tester",
            avatarUrl = "https://example.com/" + new string('a', 513),
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PutMe_RejectedAvatar_KeepsPreviousProfile()
    {
        var user = NewUser();
        var good = await SendAsync(HttpMethod.Put, "/api/profiles/me", user, new
        {
            fullName = "Keeps Avatar",
            avatarUrl = "https://cdn.example.com/a.png",
        });
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);

        var bad = await SendAsync(HttpMethod.Put, "/api/profiles/me", user, new
        {
            fullName = "Changed Name",
            avatarUrl = "javascript:alert(1)",
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        using var doc = await AsJsonAsync(await SendAsync(HttpMethod.Get, "/api/profiles/me", user));
        Assert.Equal("Keeps Avatar", doc.RootElement.GetProperty("fullName").GetString());
        Assert.Equal("https://cdn.example.com/a.png", doc.RootElement.GetProperty("avatarUrl").GetString());
    }

    [Fact]
    public async Task PutMe_HttpsAvatar_IsStoredAndReturned()
    {
        var user = NewUser();
        var put = await SendAsync(HttpMethod.Put, "/api/profiles/me", user, new
        {
            fullName = "Avatar Owner",
            avatarUrl = "https://cdn.example.com/me.png",
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        using var doc = await AsJsonAsync(await SendAsync(HttpMethod.Get, "/api/profiles/me", user));
        Assert.Equal("https://cdn.example.com/me.png", doc.RootElement.GetProperty("avatarUrl").GetString());
    }

    [Fact]
    public async Task GetMe_WithUserIdHeaderOnly_Returns401()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/profiles/me");
        request.Headers.Add("X-User-Id", NewUser());

        var res = await fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task PutMe_WithUserIdHeaderOnly_Returns401_AndWritesNothing()
    {
        var victim = NewUser();
        await SendAsync(HttpMethod.Put, "/api/profiles/me", victim, new { fullName = "Victim" });

        var request = new HttpRequestMessage(HttpMethod.Put, "/api/profiles/me")
        {
            Content = JsonContent.Create(new { fullName = "Attacker" }),
        };
        request.Headers.Add("X-User-Id", victim);
        var res = await fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var get = await SendAsync(HttpMethod.Get, "/api/profiles/me", victim);
        using var doc = await AsJsonAsync(get);
        Assert.Equal("Victim", doc.RootElement.GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task GetMe_TokenUserWinsOverUserIdHeader()
    {
        var owner = NewUser();
        var caller = NewUser();
        await SendAsync(HttpMethod.Put, "/api/profiles/me", owner, new { fullName = "Owner" });

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/profiles/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(caller));
        request.Headers.Add("X-User-Id", owner);
        var res = await fixture.Client.SendAsync(request);

        // The caller has no profile; the spoofed header must not reveal the owner's.
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task PutMe_CannotModifyAnotherUsersProfile()
    {
        var owner = NewUser();
        var attacker = NewUser();
        await SendAsync(HttpMethod.Put, "/api/profiles/me", owner, new { fullName = "Owner" });

        var request = new HttpRequestMessage(HttpMethod.Put, "/api/profiles/me")
        {
            Content = JsonContent.Create(new { fullName = "Attacker" }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(attacker));
        request.Headers.Add("X-User-Id", owner);
        var put = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var ownerView = await SendAsync(HttpMethod.Get, "/api/profiles/me", owner);
        using var ownerDoc = await AsJsonAsync(ownerView);
        Assert.Equal("Owner", ownerDoc.RootElement.GetProperty("fullName").GetString());

        var attackerView = await SendAsync(HttpMethod.Get, "/api/profiles/me", attacker);
        using var attackerDoc = await AsJsonAsync(attackerView);
        Assert.Equal("Attacker", attackerDoc.RootElement.GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task GetMe_UnknownUser_Returns404()
    {
        var res = await SendAsync(HttpMethod.Get, "/api/profiles/me", NewUser());

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    // ── PROFILE-01-06: public hides PII ───────────────────────────────────
    [Fact]
    public async Task GetPublicProfile_ExcludesPii()
    {
        var user = NewUser();
        await SendAsync(HttpMethod.Put, "/api/profiles/me", user, new
        {
            fullName = "Public Person",
            phone = "0909999999",
            address = "Secret",
            dateOfBirth = "2000-01-01",
        });

        var res = await SendAsync(HttpMethod.Get, $"/api/profiles/{user}", NewUser());
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var text = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("0909999999", text);
        using var doc = JsonDocument.Parse(text);
        Assert.False(doc.RootElement.TryGetProperty("phone", out _));
        Assert.False(doc.RootElement.TryGetProperty("address", out _));
        Assert.False(doc.RootElement.TryGetProperty("dateOfBirth", out _));
        Assert.Equal("Public Person", doc.RootElement.GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task GetPublicProfile_WithoutToken_IsAnonymousAndPiiFree()
    {
        var user = NewUser();
        await SendAsync(HttpMethod.Put, "/api/profiles/me", user, new
        {
            fullName = "Someone",
            phone = "0901111222",
            address = "Private street",
        });

        var res = await fixture.Client.GetAsync($"/api/profiles/{user}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var text = await res.Content.ReadAsStringAsync();
        Assert.Contains("Someone", text);
        Assert.DoesNotContain("0901111222", text);
        Assert.DoesNotContain("Private street", text);
    }

    // ── PROFILE-01-02: skills ─────────────────────────────────────────────
    [Fact]
    public async Task AddSkill_Valid_Returns201()
    {
        var res = await SendAsync(HttpMethod.Post, "/api/profiles/skills", NewUser(), new
        {
            name = "C#",
            proficiency = 5,
            yearsOfExperience = 4,
        });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    [Fact]
    public async Task AddSkill_InvalidProficiency_Returns400()
    {
        var res = await SendAsync(HttpMethod.Post, "/api/profiles/skills", NewUser(), new
        {
            name = "C#",
            proficiency = 6,
            yearsOfExperience = 1,
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task DeleteSkill_Owner_Returns204_OtherUser_Returns404()
    {
        var owner = NewUser();
        var create = await SendAsync(HttpMethod.Post, "/api/profiles/skills", owner, new
        {
            name = "Go",
            proficiency = 2,
            yearsOfExperience = 1,
        });
        using var doc = await AsJsonAsync(create);
        var skillId = doc.RootElement.GetProperty("id").GetGuid();

        var forbidden = await SendAsync(HttpMethod.Delete, $"/api/profiles/skills/{skillId}", NewUser());
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);

        var deleted = await SendAsync(HttpMethod.Delete, $"/api/profiles/skills/{skillId}", owner);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task AddSkill_NameTooLong_Returns400_Not500()
    {
        var res = await SendAsync(HttpMethod.Post, "/api/profiles/skills", NewUser(), new
        {
            name = new string('x', 101),
            proficiency = 3,
            yearsOfExperience = 1,
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task DeleteSkill_UnknownId_Returns404()
    {
        var res = await SendAsync(HttpMethod.Delete, $"/api/profiles/skills/{Guid.NewGuid()}", NewUser());

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task DeleteSkill_MissingAndOtherUsersSkill_ReturnIdenticalResponse()
    {
        var owner = NewUser();
        var create = await SendAsync(HttpMethod.Post, "/api/profiles/skills", owner, new
        {
            name = "Rust",
            proficiency = 2,
            yearsOfExperience = 1,
        });
        using var doc = await AsJsonAsync(create);
        var skillId = doc.RootElement.GetProperty("id").GetGuid();

        var caller = NewUser();
        var missing = await SendAsync(HttpMethod.Delete, $"/api/profiles/skills/{Guid.NewGuid()}", caller);
        var notOwned = await SendAsync(HttpMethod.Delete, $"/api/profiles/skills/{skillId}", caller);

        Assert.Equal(missing.StatusCode, notOwned.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notOwned.StatusCode);
        Assert.Equal(
            await missing.Content.ReadAsStringAsync(),
            await notOwned.Content.ReadAsStringAsync());
    }

    // ── PROFILE-01-03: experiences ────────────────────────────────────────
    [Fact]
    public async Task AddExperience_EndBeforeStart_Returns400()
    {
        var res = await SendAsync(HttpMethod.Post, "/api/profiles/experiences", NewUser(), new
        {
            company = "Acme",
            title = "Dev",
            startDate = "2023-01-01",
            endDate = "2022-01-01",
            isCurrent = false,
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task AddExperience_CompanyTooLong_Returns400_Not500()
    {
        var res = await SendAsync(HttpMethod.Post, "/api/profiles/experiences", NewUser(), new
        {
            company = new string('x', 257),
            title = "Dev",
            startDate = "2022-01-01",
            endDate = (string?)null,
            isCurrent = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task UpdateExperience_OtherUser_Returns404()
    {
        var owner = NewUser();
        var create = await SendAsync(HttpMethod.Post, "/api/profiles/experiences", owner, new
        {
            company = "Acme",
            title = "Dev",
            startDate = "2022-01-01",
            endDate = (string?)null,
            isCurrent = true,
        });
        using var doc = await AsJsonAsync(create);
        var expId = doc.RootElement.GetProperty("id").GetGuid();

        var res = await SendAsync(HttpMethod.Put, $"/api/profiles/experiences/{expId}", NewUser(), new
        {
            company = "Acme",
            title = "Senior Dev",
            startDate = "2022-01-01",
            endDate = (string?)null,
            isCurrent = true,
        });

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    // ── PROFILE-01-04: educations ─────────────────────────────────────────
    [Fact]
    public async Task AddEducation_ThenUpdate_Returns200()
    {
        var user = NewUser();
        var create = await SendAsync(HttpMethod.Post, "/api/profiles/educations", user, new
        {
            institution = "HUST",
            degree = "BSc",
            field = "CS",
            startDate = "2018-09-01",
            endDate = "2022-06-01",
            grade = "3.6",
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var doc = await AsJsonAsync(create);
        var eduId = doc.RootElement.GetProperty("id").GetGuid();

        var update = await SendAsync(HttpMethod.Put, $"/api/profiles/educations/{eduId}", user, new
        {
            institution = "HUST",
            degree = "MSc",
            field = "CS",
            startDate = "2018-09-01",
            endDate = "2022-06-01",
            grade = "3.8",
        });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
    }

    [Fact]
    public async Task AddEducation_InstitutionTooLong_Returns400_Not500()
    {
        var res = await SendAsync(HttpMethod.Post, "/api/profiles/educations", NewUser(), new
        {
            institution = new string('x', 257),
            startDate = "2018-09-01",
            endDate = "2022-06-01",
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task DeleteEducation_OtherUser_Returns404()
    {
        var owner = NewUser();
        var create = await SendAsync(HttpMethod.Post, "/api/profiles/educations", owner, new
        {
            institution = "HUST",
            startDate = "2018-09-01",
            endDate = "2022-06-01",
        });
        using var doc = await AsJsonAsync(create);
        var eduId = doc.RootElement.GetProperty("id").GetGuid();

        var notOwned = await SendAsync(HttpMethod.Delete, $"/api/profiles/educations/{eduId}", NewUser());

        Assert.Equal(HttpStatusCode.NotFound, notOwned.StatusCode);
    }

    // ── Observability: /metrics is the Prometheus scrape target ────────────
    [Fact]
    public async Task GetMetrics_ReturnsPrometheusTextWithRuntimeAndHttpMetrics()
    {
        await fixture.Client.GetAsync("/health");

        var response = await fixture.Client.GetAsync("/metrics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/plain", response.Content.Headers.ContentType!.ToString());
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("dotnet_gc_last_collection_heap_size_bytes", content);
        Assert.Contains("http_server_request_duration_seconds_count", content);
    }
}

/// <summary>
/// Shared API fixture: spins up the real app (Development, JWT auth, DevAuth off)
/// against a dedicated Postgres database, migrated via EF.
/// </summary>
[CollectionDefinition("ProfileApi")]
public class ProfileApiCollection : ICollectionFixture<ProfileApiFixture>;

public class ProfileApiFixture : IAsyncLifetime
{
    public HttpClient Client { get; private set; } = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private readonly JwksStubHandler _jwks = new(healthy: true);
    private string _dbName = "";
    private string _serverConn = "";

    public async Task InitializeAsync()
    {
        _serverConn = Environment.GetEnvironmentVariable("TEST_POSTGRES")
            ?? "Host=localhost;Port=5432;Username=postgres;Password=postgres";
        _dbName = Environment.GetEnvironmentVariable("TEST_PROFILE_DB")
            ?? "job_platform_profile_test";

        // Create the test database if missing (via maintenance db).
        var maintBuilder = new NpgsqlConnectionStringBuilder(_serverConn) { Database = "postgres" };
        await using (var conn = new NpgsqlConnection(maintBuilder.ToString()))
        {
            await conn.OpenAsync();
            await using var check = new NpgsqlCommand(
                "SELECT 1 FROM pg_database WHERE datname = @db", conn);
            check.Parameters.AddWithValue("db", _dbName);
            var exists = await check.ExecuteScalarAsync();
            if (exists is null)
            {
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{_dbName}\"", conn);
                await create.ExecuteNonQueryAsync();
            }
        }

        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("Jwt__MetadataAddress", TestSigningKeys.MetadataAddress);
        // Program reads ConnectionStrings:ProfileDb first, then DATABASE_URL_PROFILE. Set both to the
        // test database so neither source can point the tests elsewhere.
        var testConn = new NpgsqlConnectionStringBuilder(_serverConn) { Database = _dbName }.ToString();
        Environment.SetEnvironmentVariable("ConnectionStrings__ProfileDb", testConn);
        Environment.SetEnvironmentVariable("DATABASE_URL_PROFILE", testConn);
        Environment.SetEnvironmentVariable("PROFILE_ENCRYPTION_KEY", RandomBase64(32));

        // The host no longer migrates on startup: apply the schema with the migrate command first.
        var exit = await MigrateCommand.RunAsync(["migrate"], testConn, TextWriter.Null, TextWriter.Null);
        Assert.Equal(0, exit);

        _factory = CreateFactory();
        Client = _factory.CreateClient();
    }

    /// <summary>
    /// The app against the fixture's database, with extra settings or services for one test.
    /// Validation keys come from the JWKS stub, the same discovery path a deployment uses.
    /// </summary>
    public WebApplicationFactory<Program> CreateFactory(
        Action<IServiceCollection>? services = null,
        params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            foreach (var (key, value) in settings)
                b.UseSetting(key, value);

            b.ConfigureTestServices(collection =>
            {
                collection.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme,
                    o => o.ConfigurationManager = _jwks.CreateConfigurationManager());
                services?.Invoke(collection);
            });
        });

    private static string RandomBase64(int byteCount) =>
        Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(byteCount));

    public async Task DisposeAsync()
    {
        _factory?.Dispose();
        var maintBuilder = new NpgsqlConnectionStringBuilder(_serverConn) { Database = "postgres" };
        await using var conn = new NpgsqlConnection(maintBuilder.ToString());
        await conn.OpenAsync();
        await using var drop = new NpgsqlCommand(
            $"DROP DATABASE IF EXISTS \"{_dbName}\" WITH (FORCE)", conn);
        await drop.ExecuteNonQueryAsync();
    }
}

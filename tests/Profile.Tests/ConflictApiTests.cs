using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Profile.Core.Entities;
using Profile.Infrastructure.Data;
using Xunit;

namespace Profile.Tests;

/// <summary>Lost write races answer 409. A save interceptor makes each race happen on demand.</summary>
[Collection("ProfileApi")]
public class ConflictApiTests(ProfileApiFixture fixture)
{
    private sealed class Race : SaveChangesInterceptor
    {
        private Func<ProfileDbContext, Task>? _competitor;

        /// <summary>Runs <paramref name="competitor"/> just before the next save.</summary>
        public void Arm(Func<ProfileDbContext, Task> competitor) => _competitor = competitor;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _competitor, null) is { } competitor)
            {
                var options = new DbContextOptionsBuilder<ProfileDbContext>()
                    .UseNpgsql(Environment.GetEnvironmentVariable("DATABASE_URL_PROFILE"))
                    .Options;
                await using var db = new ProfileDbContext(options);
                await competitor(db);
            }

            return result;
        }
    }

    private readonly Race _race = new();
    private readonly Guid _userId = Guid.NewGuid();

    private (WebApplicationFactory<Program> Factory, HttpClient Client) Host()
    {
        var factory = fixture.CreateFactory(
            services => services.ConfigureDbContext<ProfileDbContext>(options => options.AddInterceptors(_race)));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(_userId.ToString()));
        return (factory, client);
    }

    private static async Task<Guid> IdAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task FirstProfileCreation_Race_Returns409()
    {
        var (factory, client) = Host();
        using var _ = factory;
        _race.Arm(async db =>
        {
            db.Profiles.Add(new UserProfile(_userId, "Winner"));
            await db.SaveChangesAsync();
        });

        var response = await client.PutAsJsonAsync("/api/profiles/me", new { fullName = "Loser" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CvDocument_CreateAndUpdateRaces_Return409()
    {
        var (factory, client) = Host();
        using var _ = factory;
        var profileId = await IdAsync(await client.PutAsJsonAsync("/api/profiles/me", new { fullName = "A" }));

        _race.Arm(async db =>
        {
            db.CvDocuments.Add(new CvDocument(profileId));
            await db.SaveChangesAsync();
        });
        var create = await client.PutAsJsonAsync("/api/cv", new { locale = "en" });
        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);

        _race.Arm(db => db.CvDocuments.Where(x => x.ProfileId == profileId)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Version, x => x.Version + 1)));
        var update = await client.PutAsJsonAsync("/api/cv", new { locale = "en" });
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
    }

    [Fact]
    public async Task ConcurrentPromotion_Returns409_AndCreatesNothing()
    {
        var (factory, client) = Host();
        using var _ = factory;
        var supplementId = await IdAsync(await client.PostAsJsonAsync(
            "/api/cv/supplements", new { sectionType = "projects", title = "P" }));

        _race.Arm(db => db.CvSupplements.Where(x => x.Id == supplementId)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.IsPromoted, true)));
        var response = await client.PostAsync($"/api/cv/supplements/{supplementId}/promote", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/profiles/me");
        Assert.Empty(me.GetProperty("projects").EnumerateArray());
    }

    [Fact]
    public async Task UpdatingOrDeletingARowDeletedMeanwhile_Returns409()
    {
        var (factory, client) = Host();
        using var _ = factory;
        var body = new { company = "Acme", title = "Dev", startDate = "2022-01-01", isCurrent = true };
        var experienceId = await IdAsync(await client.PostAsJsonAsync("/api/profiles/experiences", body));

        _race.Arm(db => db.WorkExperiences.Where(x => x.Id == experienceId).ExecuteDeleteAsync());
        var update = await client.PutAsJsonAsync($"/api/profiles/experiences/{experienceId}", body);
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);

        var projectId = await IdAsync(await client.PostAsJsonAsync("/api/profiles/projects", new { name = "P" }));
        _race.Arm(db => db.Projects.Where(x => x.Id == projectId).ExecuteDeleteAsync());
        var delete = await client.DeleteAsync($"/api/profiles/projects/{projectId}");
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }
}

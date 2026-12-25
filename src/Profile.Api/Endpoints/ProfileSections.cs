using Microsoft.EntityFrameworkCore;
using Profile.Core.Entities;
using Profile.Infrastructure.Data;

namespace Profile.Api.Endpoints;

/// <summary>The profile sections of one profile, each in the user's order.</summary>
internal sealed record ProfileSections(
    IReadOnlyList<Project> Projects,
    IReadOnlyList<Certification> Certifications,
    IReadOnlyList<Language> Languages,
    IReadOnlyList<Award> Awards,
    IReadOnlyList<VolunteerExperience> Volunteer,
    IReadOnlyList<Publication> Publications,
    IReadOnlyList<ProfileLink> Links,
    IReadOnlyList<CustomSection> CustomSections)
{
    public static readonly ProfileSections Empty = new([], [], [], [], [], [], [], []);

    public static async Task<ProfileSections> LoadAsync(
        ProfileDbContext db,
        Guid profileId,
        CancellationToken cancellationToken) => new(
            await OrderedAsync(db.Projects, profileId, cancellationToken),
            await OrderedAsync(db.Certifications, profileId, cancellationToken),
            await OrderedAsync(db.Languages, profileId, cancellationToken),
            await OrderedAsync(db.Awards, profileId, cancellationToken),
            await OrderedAsync(db.VolunteerExperiences, profileId, cancellationToken),
            await OrderedAsync(db.Publications, profileId, cancellationToken),
            await OrderedAsync(db.ProfileLinks, profileId, cancellationToken),
            await db.CustomSections.AsNoTracking().Include(x => x.Entries)
                .Where(x => x.ProfileId == profileId)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.CreatedAt)
                .ToListAsync(cancellationToken));

    private static Task<List<T>> OrderedAsync<T>(
        DbSet<T> set, Guid profileId, CancellationToken cancellationToken)
        where T : ProfileSectionEntity =>
        set.AsNoTracking()
            .Where(x => x.ProfileId == profileId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
}

using Microsoft.EntityFrameworkCore;
using Profile.Core.DTOs;
using Profile.Core.Entities;
using Profile.Infrastructure.Data;
using SharedKernel;

namespace Profile.Api.Endpoints;

/// <summary>Create, update, delete and reorder for the extended profile sections (CVB-01).</summary>
public static class SectionEndpoints
{
    public static IEndpointRouteBuilder MapSectionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/profiles")
            .WithTags("Profile sections")
            .RequireAuthorization();

        MapSection<Project, ProjectWriteDto, ProjectDto>(
            group, "projects", db => db.Projects,
            (profileId, x) => new Project(
                profileId, x.Name, x.Role, x.Description, x.Url, x.StartDate, x.EndDate, x.IsCurrent),
            (item, x) => item.Update(x.Name, x.Role, x.Description, x.Url, x.StartDate, x.EndDate, x.IsCurrent),
            ProjectDto.From);

        MapSection<Certification, CertificationWriteDto, CertificationDto>(
            group, "certifications", db => db.Certifications,
            (profileId, x) => new Certification(
                profileId, x.Name, x.Issuer, x.CredentialId, x.CredentialUrl, x.IssuedOn, x.ExpiresOn),
            (item, x) => item.Update(x.Name, x.Issuer, x.CredentialId, x.CredentialUrl, x.IssuedOn, x.ExpiresOn),
            CertificationDto.From);

        MapSection<Language, LanguageWriteDto, LanguageDto>(
            group, "languages", db => db.Languages,
            (profileId, x) => new Language(profileId, x.Name, x.Level),
            (item, x) => item.Update(x.Name, x.Level),
            LanguageDto.From);

        MapSection<Award, AwardWriteDto, AwardDto>(
            group, "awards", db => db.Awards,
            (profileId, x) => new Award(profileId, x.Title, x.Issuer, x.AwardedOn, x.Description),
            (item, x) => item.Update(x.Title, x.Issuer, x.AwardedOn, x.Description),
            AwardDto.From);

        MapSection<VolunteerExperience, VolunteerWriteDto, VolunteerDto>(
            group, "volunteer", db => db.VolunteerExperiences,
            (profileId, x) => new VolunteerExperience(
                profileId, x.Organization, x.Role, x.StartDate, x.EndDate, x.IsCurrent, x.Description),
            (item, x) => item.Update(x.Organization, x.Role, x.StartDate, x.EndDate, x.IsCurrent, x.Description),
            VolunteerDto.From);

        MapSection<Publication, PublicationWriteDto, PublicationDto>(
            group, "publications", db => db.Publications,
            (profileId, x) => new Publication(
                profileId, x.Title, x.Venue, x.PublishedOn, x.Url, x.Doi, x.Description),
            (item, x) => item.Update(x.Title, x.Venue, x.PublishedOn, x.Url, x.Doi, x.Description),
            PublicationDto.From);

        MapSection<ProfileLink, ProfileLinkWriteDto, ProfileLinkDto>(
            group, "links", db => db.ProfileLinks,
            (profileId, x) => new ProfileLink(profileId, x.Label, x.Url),
            (item, x) => item.Update(x.Label, x.Url),
            ProfileLinkDto.From);

        MapSection<CustomSection, CustomSectionWriteDto, CustomSectionDto>(
            group, "custom-sections", db => db.CustomSections,
            (profileId, x) => new CustomSection(profileId, x.Title),
            (item, x) => item.Update(x.Title),
            CustomSectionDto.From,
            query => query.Include(x => x.Entries));

        MapCustomSectionEntries(group);

        return app;
    }

    private static void MapSection<TEntity, TWrite, TRead>(
        RouteGroupBuilder group,
        string path,
        Func<ProfileDbContext, DbSet<TEntity>> set,
        Func<Guid, TWrite, TEntity> create,
        Action<TEntity, TWrite> update,
        Func<TEntity, TRead> read,
        Func<IQueryable<TEntity>, IQueryable<TEntity>>? include = null)
        where TEntity : ProfileSectionEntity
        where TWrite : notnull
    {
        IQueryable<TEntity> OwnedBy(ProfileDbContext db, Guid userId) =>
            (include is null ? set(db) : include(set(db))).Where(x => x.Profile!.UserId == userId);

        group.MapPost($"/{path}", async (
                TWrite dto, HttpContext context, ProfileDbContext db,
                ILogger<Program> logger, CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                // Validate before a profile gets auto-created for a request that will be rejected.
                try
                {
                    _ = create(Guid.Empty, dto);
                }
                catch (ArgumentException ex)
                {
                    return DomainErrors.Validation(ex, path);
                }

                var profile = await ProfileEndpoints.GetOrCreateProfileAsync(db, userId, logger);
                var item = create(profile.Id, dto);
                item.Reorder(await NextSortOrderAsync(set(db), profile.Id, cancellationToken));
                set(db).Add(item);
                await db.SaveChangesAsync(cancellationToken);

                return Results.Created($"/api/profiles/{path}/{item.Id}", read(item));
            })
            .WithName($"Create-{path}")
            .Produces<TRead>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapPut($"/{path}/{{id:guid}}", async (
                Guid id, TWrite dto, HttpContext context, ProfileDbContext db,
                CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                var item = await OwnedBy(db, userId).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (item is null)
                    return ProfileEndpoints.NotFoundForCaller();

                try
                {
                    update(item, dto);
                }
                catch (ArgumentException ex)
                {
                    return DomainErrors.Validation(ex, path);
                }

                await db.SaveChangesAsync(cancellationToken);
                return Results.Ok(read(item));
            })
            .WithName($"Update-{path}")
            .Produces<TRead>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete($"/{path}/{{id:guid}}", async (
                Guid id, HttpContext context, ProfileDbContext db, CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                var item = await OwnedBy(db, userId).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (item is null)
                    return ProfileEndpoints.NotFoundForCaller();

                db.Remove(item);
                await db.SaveChangesAsync(cancellationToken);
                return Results.NoContent();
            })
            .WithName($"Delete-{path}")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut($"/{path}/order", async (
                ReorderDto dto, HttpContext context, ProfileDbContext db, CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                var items = await OwnedBy(db, userId).ToListAsync(cancellationToken);
                return await ReorderAsync(db, dto, items, x => x.Id, (x, order) => x.Reorder(order), cancellationToken);
            })
            .WithName($"Reorder-{path}")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem();
    }

    private static void MapCustomSectionEntries(RouteGroupBuilder group)
    {
        const string path = "/custom-sections/{sectionId:guid}/entries";

        group.MapPost(path, async (
                Guid sectionId, CustomSectionEntryWriteDto dto, HttpContext context, ProfileDbContext db,
                CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                if (!await db.CustomSections.AnyAsync(
                        x => x.Id == sectionId && x.Profile!.UserId == userId, cancellationToken))
                    return ProfileEndpoints.NotFoundForCaller();

                CustomSectionEntry entry;
                try
                {
                    entry = new CustomSectionEntry(
                        sectionId, dto.Title, dto.Subtitle, dto.StartDate, dto.EndDate, dto.Description);
                }
                catch (ArgumentException ex)
                {
                    return DomainErrors.Validation(ex, "entry");
                }

                var last = await db.CustomSectionEntries
                    .Where(x => x.CustomSectionId == sectionId)
                    .MaxAsync(x => (int?)x.SortOrder, cancellationToken);
                entry.Reorder((last ?? -1) + 1);
                db.CustomSectionEntries.Add(entry);
                await db.SaveChangesAsync(cancellationToken);

                return Results.Created(
                    $"/api/profiles/custom-sections/{sectionId}/entries/{entry.Id}",
                    CustomSectionEntryDto.From(entry));
            })
            .WithName("Create-custom-section-entry")
            .Produces<CustomSectionEntryDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut($"{path}/{{id:guid}}", async (
                Guid sectionId, Guid id, CustomSectionEntryWriteDto dto, HttpContext context,
                ProfileDbContext db, CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                var entry = await OwnedEntries(db, sectionId, userId)
                    .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (entry is null)
                    return ProfileEndpoints.NotFoundForCaller();

                try
                {
                    entry.Update(dto.Title, dto.Subtitle, dto.StartDate, dto.EndDate, dto.Description);
                }
                catch (ArgumentException ex)
                {
                    return DomainErrors.Validation(ex, "entry");
                }

                await db.SaveChangesAsync(cancellationToken);
                return Results.Ok(CustomSectionEntryDto.From(entry));
            })
            .WithName("Update-custom-section-entry")
            .Produces<CustomSectionEntryDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete($"{path}/{{id:guid}}", async (
                Guid sectionId, Guid id, HttpContext context, ProfileDbContext db,
                CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                var entry = await OwnedEntries(db, sectionId, userId)
                    .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (entry is null)
                    return ProfileEndpoints.NotFoundForCaller();

                db.CustomSectionEntries.Remove(entry);
                await db.SaveChangesAsync(cancellationToken);
                return Results.NoContent();
            })
            .WithName("Delete-custom-section-entry")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut($"{path}/order", async (
                Guid sectionId, ReorderDto dto, HttpContext context, ProfileDbContext db,
                CancellationToken cancellationToken) =>
            {
                var userId = ProfileEndpoints.GetCurrentUserId(context);
                if (userId == Guid.Empty)
                    return ProfileEndpoints.UnauthorizedIdentity();

                if (!await db.CustomSections.AnyAsync(
                        x => x.Id == sectionId && x.Profile!.UserId == userId, cancellationToken))
                    return ProfileEndpoints.NotFoundForCaller();

                var entries = await OwnedEntries(db, sectionId, userId).ToListAsync(cancellationToken);
                return await ReorderAsync(db, dto, entries, x => x.Id, (x, order) => x.Reorder(order), cancellationToken);
            })
            .WithName("Reorder-custom-section-entries")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static IQueryable<CustomSectionEntry> OwnedEntries(ProfileDbContext db, Guid sectionId, Guid userId) =>
        db.CustomSectionEntries.Where(x =>
            x.CustomSectionId == sectionId && x.CustomSection!.Profile!.UserId == userId);

    internal static async Task<int> NextSortOrderAsync<T>(
        DbSet<T> set, Guid profileId, CancellationToken cancellationToken)
        where T : ProfileSectionEntity
    {
        var last = await set.Where(x => x.ProfileId == profileId)
            .MaxAsync(x => (int?)x.SortOrder, cancellationToken);
        return (last ?? -1) + 1;
    }

    // The ids must name every one of the caller's items exactly once: a partial list would leave
    // the rest in an order nobody chose.
    private static async Task<IResult> ReorderAsync<T>(
        ProfileDbContext db,
        ReorderDto dto,
        IReadOnlyList<T> items,
        Func<T, Guid> idOf,
        Action<T, int> reorder,
        CancellationToken cancellationToken)
        where T : Entity
    {
        var byId = items.ToDictionary(idOf);
        if (dto.Ids is null
            || dto.Ids.Count != byId.Count
            || dto.Ids.Distinct().Count() != dto.Ids.Count
            || !dto.Ids.All(byId.ContainsKey))
            return DomainErrors.Invalid("ids", "List every item of this section exactly once.");

        for (var order = 0; order < dto.Ids.Count; order++)
            reorder(byId[dto.Ids[order]], order);

        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }
}

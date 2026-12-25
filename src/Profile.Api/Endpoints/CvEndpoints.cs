using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Profile.Api.Observability;
using Profile.Core.Cv;
using Profile.Core.Entities;
using Profile.Core.Interfaces;
using Profile.Infrastructure.Data;
using SharedKernel;

namespace Profile.Api.Endpoints;

public static class CvEndpoints
{
    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    public static IEndpointRouteBuilder MapCvEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/cv")
            .WithTags("CV")
            .RequireAuthorization();

        group.MapGet("/", GetCv)
            .WithName("GetCv")
            .WithSummary("Assemble the current user's CV from live profile data plus the CV supplement.")
            .Produces<CvDataDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/templates", ListTemplates)
            .WithName("ListCvTemplates")
            .WithSummary("List the CV templates the renderer supports.")
            .Produces(StatusCodes.Status200OK);

        group.MapPut("/", UpdateConfig)
            .WithName("UpdateCvConfig")
            .WithSummary("Update template, style, section order or locale. Version guards concurrent edits.")
            .Produces(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/supplements", ListSupplements)
            .WithName("ListCvSupplements")
            .WithSummary("List the CV-only entries, including promoted ones.")
            .Produces<IReadOnlyList<CvSupplementDto>>();

        group.MapPost("/supplements", CreateSupplement)
            .WithName("CreateCvSupplement")
            .Produces(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapPut("/supplements/{id:guid}", UpdateSupplement)
            .WithName("UpdateCvSupplement")
            .Produces(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/supplements/{id:guid}", DeleteSupplement)
            .WithName("DeleteCvSupplement")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/supplements/{id:guid}/promote", PromoteSupplement)
            .WithName("PromoteCvSupplement")
            .Produces(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/export", Export)
            .WithName("ExportCv")
            .WithSummary("Export the assembled CV as PDF, JSON or Markdown.")
            .Produces(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static IResult ListTemplates() =>
        Results.Ok(new
        {
            templates = CvTemplates.All.Select(template => new
            {
                code = template.Code,
                name = template.Name,
                version = template.Version,
            }),
            sections = CvSectionKeys.All,
        });

    private static async Task<IResult> GetCv(
        HttpContext context,
        ProfileDbContext db,
        IAesEncryptionService aes,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var input = await BuildInputAsync(db, userId, aes, cancellationToken);
        return Results.Ok(CvComposer.Compose(input));
    }

    private static async Task<IResult> ListSupplements(
        HttpContext context,
        ProfileDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var items = await db.CvSupplements.AsNoTracking()
            .Where(x => x.Profile!.UserId == userId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        return Results.Ok(items.Select(CvSupplementDto.From));
    }

    private static async Task<IResult> UpdateConfig(
        CvConfigUpdateDto dto,
        HttpContext context,
        ProfileDbContext db,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var profile = await ProfileEndpoints.GetOrCreateProfileAsync(db, userId, logger);
        var document = await db.CvDocuments
            .FirstOrDefaultAsync(candidate => candidate.ProfileId == profile.Id, cancellationToken);

        if (document is null)
        {
            document = new CvDocument(profile.Id);
            db.CvDocuments.Add(document);
        }
        else if (dto.Version is not null && dto.Version != document.Version)
        {
            return Results.Conflict(new
            {
                message = "CV was changed by another request. Reload and retry.",
                version = document.Version,
            });
        }

        try
        {
            document.Update(
                dto.TemplateCode ?? document.TemplateCode,
                dto.StyleJson ?? document.StyleJson,
                dto.SectionOrder ?? document.SectionOrder,
                dto.Locale ?? document.Locale);
        }
        catch (ArgumentException ex)
        {
            return DomainErrors.Validation(ex, "cv");
        }

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new
        {
            version = document.Version,
            templateCode = document.TemplateCode,
            templateVersion = document.TemplateVersion,
            locale = document.Locale,
            sectionOrder = document.SectionOrder,
        });
    }

    private static async Task<IResult> CreateSupplement(
        CvSupplementWriteDto dto,
        HttpContext context,
        ProfileDbContext db,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var profile = await ProfileEndpoints.GetOrCreateProfileAsync(db, userId, logger);

        CvSupplementItem item;
        try
        {
            item = new CvSupplementItem(
                profile.Id, dto.SectionType, dto.Title, dto.Subtitle,
                dto.StartDate, dto.EndDate, dto.IsCurrent, dto.Description, dto.Url, dto.PayloadJson);
        }
        catch (ArgumentException ex)
        {
            return DomainErrors.Validation(ex, "supplement");
        }

        db.CvSupplements.Add(item);
        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/cv/supplements/{item.Id}", new { id = item.Id });
    }

    private static async Task<IResult> UpdateSupplement(
        Guid id,
        CvSupplementWriteDto dto,
        HttpContext context,
        ProfileDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var item = await FindOwnedSupplementAsync(db, id, userId, cancellationToken);
        if (item is null)
            return ProfileEndpoints.NotFoundForCaller();

        try
        {
            item.Update(
                dto.SectionType, dto.Title, dto.Subtitle,
                dto.StartDate, dto.EndDate, dto.IsCurrent, dto.Description, dto.Url, dto.PayloadJson);
        }
        catch (ArgumentException ex)
        {
            return DomainErrors.Validation(ex, "supplement");
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { id = item.Id, sectionType = item.SectionType });
    }

    private static async Task<IResult> DeleteSupplement(
        Guid id,
        HttpContext context,
        ProfileDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var item = await FindOwnedSupplementAsync(db, id, userId, cancellationToken);
        if (item is null)
            return ProfileEndpoints.NotFoundForCaller();

        db.CvSupplements.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> PromoteSupplement(
        Guid id,
        HttpContext context,
        ProfileDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var item = await FindOwnedSupplementAsync(db, id, userId, cancellationToken);
        if (item is null)
            return ProfileEndpoints.NotFoundForCaller();

        if (item.IsPromoted)
            return Results.Conflict(new { message = "Supplement item is already promoted." });

        try
        {
            var promoted = await PromoteAsync(db, item, cancellationToken);
            db.Add(promoted);
            item.MarkPromoted(promoted.Id);
            await db.SaveChangesAsync(cancellationToken);

            return Results.Ok(new
            {
                id = item.Id,
                sectionType = item.SectionType,
                promotedEntityId = promoted.Id,
            });
        }
        catch (ArgumentException ex)
        {
            return DomainErrors.Validation(ex, item.SectionType);
        }
    }

    private static async Task<IResult> Export(
        HttpContext context,
        ProfileDbContext db,
        IAesEncryptionService aes,
        ILogger<Program> logger,
        string? format,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var input = await BuildInputAsync(db, userId, aes, cancellationToken);
        var cv = CvComposer.Compose(input);
        var normalized = (format ?? "json").Trim().ToLowerInvariant();
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd");

        return normalized switch
        {
            "pdf" => await RenderPdfAsync(context, cv, logger, cancellationToken),
            "json" => Results.File(
                JsonSerializer.SerializeToUtf8Bytes(cv, ExportJson),
                "application/json",
                $"cv-{stamp}.json"),
            "markdown" or "md" => Results.File(
                Encoding.UTF8.GetBytes(CvMarkdownRenderer.Render(cv)),
                "text/markdown; charset=utf-8",
                $"cv-{stamp}.md"),
            _ => Results.ValidationProblem(new Dictionary<string, string[]>
            {
                { "format", ["Format must be 'pdf', 'json' or 'markdown'."] },
            }),
        };
    }

    private static async Task<IResult> RenderPdfAsync(
        HttpContext context,
        CvDataDto cv,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        var renderer = context.RequestServices.GetService<ICvRenderer>();
        if (renderer is null)
            return Results.Problem(
                "PDF rendering is not configured on this deployment.",
                statusCode: StatusCodes.Status503ServiceUnavailable);

        var metrics = context.RequestServices.GetRequiredService<CvRenderMetrics>();
        var started = Stopwatch.GetTimestamp();
        var outcome = "cancelled";

        try
        {
            var result = await renderer.RenderAsync(cv, CvOutputFormat.Pdf, cancellationToken);
            outcome = "success";
            logger.LogInformation(
                "Rendered CV {Template}/{Locale} in {DurationMs} ms: {Bytes} bytes, hash {Hash}",
                result.TemplateCode, result.Locale, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                result.Content.Length, result.ContentHash);

            return Results.File(
                result.Content,
                "application/pdf",
                $"cv-{DateTime.UtcNow:yyyyMMdd}.pdf");
        }
        catch (CvRenderException ex)
        {
            outcome = "failed";
            logger.LogWarning(ex, "CV rendering failed for template {Template}", cv.Template.Code);
            return Results.Problem(
                "The CV could not be rendered.", statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (CvRendererUnavailableException ex)
        {
            outcome = "unavailable";
            logger.LogError(ex, "CV renderer unavailable");
            return Results.Problem(
                "PDF rendering is temporarily unavailable. Retry shortly.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        finally
        {
            metrics.Record(Stopwatch.GetElapsedTime(started), cv.Template.Code, cv.Locale, outcome);
        }
    }

    private static async Task<CvSupplementItem?> FindOwnedSupplementAsync(
        ProfileDbContext db,
        Guid id,
        Guid userId,
        CancellationToken cancellationToken) =>
        await db.CvSupplements
            .FirstOrDefaultAsync(item => item.Id == id && item.Profile!.UserId == userId, cancellationToken);

    private static async Task<Entity> PromoteAsync(
        ProfileDbContext db,
        CvSupplementItem item,
        CancellationToken cancellationToken)
    {
        var profileId = item.ProfileId;
        var section = item.SectionType;

        async Task<T> AppendedAsync<T>(DbSet<T> set, T entity) where T : ProfileSectionEntity
        {
            entity.Reorder(await SectionEndpoints.NextSortOrderAsync(set, profileId, cancellationToken));
            return entity;
        }

        DateOnly StartDate() => item.StartDate
            ?? throw new ArgumentException("A start date is required.", nameof(item.StartDate));

        switch (section)
        {
            case CvSectionKeys.Experience:
                return new WorkExperience(
                    profileId,
                    item.Subtitle ?? throw new ArgumentException(
                        "The company name (subtitle) is required.", nameof(item.Subtitle)),
                    item.Title, StartDate(), item.IsCurrent ? null : item.EndDate, item.IsCurrent, item.Description);

            case CvSectionKeys.Education:
                return new Education(
                    profileId, item.Title, PayloadValue(item, "degree") ?? item.Subtitle,
                    PayloadValue(item, "field"), StartDate(), item.IsCurrent ? null : item.EndDate,
                    PayloadValue(item, "grade"), item.Description);

            case CvSectionKeys.Skills:
                var proficiency = int.TryParse(PayloadValue(item, "proficiency"), out var value)
                    ? Math.Clamp(value, 1, 5)
                    : 3;
                var years = int.TryParse(PayloadValue(item, "yearsOfExperience"), out var parsedYears)
                    ? Math.Max(parsedYears, 0)
                    : 0;
                return new Skill(profileId, item.Title, proficiency, years);

            case CvSectionKeys.Projects:
                return await AppendedAsync(db.Projects, new Project(
                    profileId, item.Title, item.Subtitle, item.Description, item.Url,
                    item.StartDate, item.EndDate, item.IsCurrent));

            case CvSectionKeys.Certifications:
                return await AppendedAsync(db.Certifications, new Certification(
                    profileId, item.Title, item.Subtitle,
                    PayloadValue(item, "credentialId"), item.Url, item.StartDate, item.EndDate));

            case CvSectionKeys.Languages:
                var level = item.Subtitle ?? PayloadValue(item, "level")
                    ?? throw new ArgumentException("A language level is required.", nameof(item.Subtitle));
                return await AppendedAsync(db.Languages, new Language(profileId, item.Title, level));

            case CvSectionKeys.Awards:
                return await AppendedAsync(db.Awards, new Award(
                    profileId, item.Title, item.Subtitle, item.StartDate, item.Description));

            case CvSectionKeys.Volunteer:
                return await AppendedAsync(db.VolunteerExperiences, new VolunteerExperience(
                    profileId, item.Title, item.Subtitle,
                    item.StartDate, item.EndDate, item.IsCurrent, item.Description));

            case CvSectionKeys.Publications:
                return await AppendedAsync(db.Publications, new Publication(
                    profileId, item.Title, item.Subtitle, item.StartDate,
                    item.Url, PayloadValue(item, "doi"), item.Description));

            case CvSectionKeys.Links:
                return await AppendedAsync(db.ProfileLinks, new ProfileLink(
                    profileId, item.Title,
                    item.Url ?? throw new ArgumentException("A URL is required.", nameof(item.Url))));

            case CvSectionKeys.Custom:
                return await PromoteCustomAsync(db, item, cancellationToken);

            default:
                throw new ArgumentException($"Section '{section}' cannot be promoted.", nameof(item.SectionType));
        }
    }

    private static async Task<CustomSectionEntry> PromoteCustomAsync(
        ProfileDbContext db,
        CvSupplementItem item,
        CancellationToken cancellationToken)
    {
        var title = PayloadValue(item, "section")?.Trim();
        if (string.IsNullOrEmpty(title))
            title = "Other";

        var customSection = await db.CustomSections.Include(x => x.Entries)
            .FirstOrDefaultAsync(x => x.ProfileId == item.ProfileId && x.Title == title, cancellationToken);

        if (customSection is null)
        {
            customSection = new CustomSection(item.ProfileId, title);
            customSection.Reorder(await SectionEndpoints.NextSortOrderAsync(
                db.CustomSections, item.ProfileId, cancellationToken));
            db.CustomSections.Add(customSection);
        }

        var entry = new CustomSectionEntry(
            customSection.Id, item.Title, item.Subtitle,
            item.StartDate, item.EndDate, item.Description);
        entry.Reorder(customSection.Entries.Select(x => x.SortOrder + 1).DefaultIfEmpty(0).Max());
        return entry;
    }

    private static string? PayloadValue(CvSupplementItem item, string key) =>
        item.Payload.TryGetValue(key, out var value) ? value : null;

    // A user without a profile gets an empty CV rather than 404, so supplements can be added first.
    private static async Task<CvInput> BuildInputAsync(
        ProfileDbContext db,
        Guid userId,
        IAesEncryptionService aes,
        CancellationToken cancellationToken)
    {
        var profile = await db.Profiles
            .FirstOrDefaultAsync(candidate => candidate.UserId == userId, cancellationToken);

        if (profile is null)
        {
            var none = ProfileSections.Empty;
            return new CvInput(
                null, null, [], [], [], none.Projects, none.Certifications, none.Languages, none.Awards,
                none.Volunteer, none.Publications, none.Links, none.CustomSections, [],
                null, null, null, DateTimeOffset.UtcNow);
        }

        var document = await db.CvDocuments
            .FirstOrDefaultAsync(candidate => candidate.ProfileId == profile.Id, cancellationToken);

        var skills = await db.Skills.Where(x => x.ProfileId == profile.Id)
            .OrderBy(x => x.CreatedAt).ToListAsync(cancellationToken);
        var experiences = await db.WorkExperiences.Where(x => x.ProfileId == profile.Id)
            .OrderBy(x => x.StartDate).ToListAsync(cancellationToken);
        var educations = await db.Educations.Where(x => x.ProfileId == profile.Id)
            .OrderBy(x => x.StartDate).ToListAsync(cancellationToken);
        var sections = await ProfileSections.LoadAsync(db, profile.Id, cancellationToken);
        var supplements = await db.CvSupplements.Where(x => x.ProfileId == profile.Id)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.CreatedAt).ToListAsync(cancellationToken);

        return new CvInput(
            profile,
            document,
            skills,
            experiences,
            educations,
            sections.Projects,
            sections.Certifications,
            sections.Languages,
            sections.Awards,
            sections.Volunteer,
            sections.Publications,
            sections.Links,
            sections.CustomSections,
            supplements,
            aes.Decrypt(profile.PhoneEncrypted),
            aes.Decrypt(profile.AddressEncrypted),
            aes.Decrypt(profile.DateOfBirthEncrypted),
            DateTimeOffset.UtcNow);
    }
}

using Microsoft.EntityFrameworkCore;
using Profile.Core.Validation;
using Profile.Infrastructure.Data;

namespace Profile.Api.Endpoints;

/// <summary>
/// Avatar upload and delivery. POST/DELETE /api/profiles/me/avatar act on the caller's profile and
/// store the image bytes in the profile row; GET /api/profiles/avatars/{userId} serves the image
/// anonymously (the profile's AvatarUrl points at it with a ?v= cache-buster).
/// </summary>
public static class AvatarEndpoints
{
    public const string WebUrlKey = "WEB_URL";

    public static IEndpointRouteBuilder MapAvatarEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/profiles")
                       .WithTags("Profiles")
                       .RequireAuthorization();

        group.MapPost("/me/avatar", UploadAvatar)
             .WithName("UploadAvatar")
             .WithSummary("Upload the current user's avatar image (PNG, JPEG or WebP, max 2 MB).")
             .Produces(StatusCodes.Status200OK)
             .ProducesValidationProblem()
             .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapDelete("/me/avatar", DeleteAvatar)
             .WithName("DeleteAvatar")
             .WithSummary("Remove the current user's avatar image and URL.")
             .Produces(StatusCodes.Status204NoContent)
             .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapGet("/api/profiles/avatars/{userId:guid}", GetAvatar)
           .WithName("GetAvatar")
           .WithSummary("Public avatar image of a user; 404 when none was uploaded.")
           .AllowAnonymous()
           .Produces(StatusCodes.Status200OK)
           .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> UploadAvatar(
        HttpContext context,
        ProfileDbContext db,
        IConfiguration configuration,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var webUrl = configuration[WebUrlKey]?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(webUrl))
            return Results.Problem("Avatar uploads are not configured on this server.",
                statusCode: StatusCodes.Status503ServiceUnavailable);

        if (!context.Request.HasFormContentType)
            return FileError("Send the image as multipart/form-data in the 'file' field.");
        if (context.Request.ContentLength is > AvatarImage.MaxBytes + 64 * 1024)
            return FileError($"Image must not exceed {AvatarImage.MaxKilobytes} KB.");

        IFormCollection form;
        try
        {
            form = await context.Request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return FileError("The uploaded form is not valid multipart data.");
        }

        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
            return FileError("Choose an image to upload.");
        if (file.Length > AvatarImage.MaxBytes)
            return FileError($"Image must not exceed {AvatarImage.MaxKilobytes} KB.");

        byte[] bytes;
        await using (var buffer = new MemoryStream((int)file.Length))
        {
            await file.CopyToAsync(buffer, cancellationToken);
            bytes = buffer.ToArray();
        }
        if (bytes.Length == 0)
            return FileError("Choose an image to upload.");
        if (bytes.Length > AvatarImage.MaxBytes)
            return FileError($"Image must not exceed {AvatarImage.MaxKilobytes} KB.");
        if (!AvatarImage.TryDetectContentType(bytes, out var contentType))
            return FileError("Only PNG, JPEG or WebP images are supported.");

        var profile = await ProfileEndpoints.GetOrCreateProfileAsync(db, userId, logger);
        var version = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var avatarUrl = $"{webUrl}/api/profiles/avatars/{userId}?v={version}";
        profile.SetAvatarImage(bytes, contentType, avatarUrl);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Avatar uploaded for user {UserId} ({Bytes} bytes, {ContentType})",
            userId, bytes.Length, contentType);
        return Results.Ok(new { avatarUrl });
    }

    private static async Task<IResult> DeleteAvatar(
        HttpContext context,
        ProfileDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = ProfileEndpoints.GetCurrentUserId(context);
        if (userId == Guid.Empty)
            return ProfileEndpoints.UnauthorizedIdentity();

        var profile = await db.Profiles.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (profile is not null && (profile.AvatarBytes is not null || profile.AvatarUrl is not null))
        {
            profile.ClearAvatarImage();
            await db.SaveChangesAsync(cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> GetAvatar(
        Guid userId,
        HttpContext context,
        ProfileDbContext db,
        CancellationToken cancellationToken)
    {
        var avatar = await db.Profiles.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.AvatarBytes, p.AvatarContentType })
            .FirstOrDefaultAsync(cancellationToken);
        if (avatar?.AvatarBytes is null || avatar.AvatarBytes.Length == 0)
            return Results.NotFound();

        context.Response.Headers.CacheControl = "public, max-age=300";
        return Results.File(avatar.AvatarBytes, avatar.AvatarContentType ?? "application/octet-stream");
    }

    private static IResult FileError(string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["file"] = [message] });
}

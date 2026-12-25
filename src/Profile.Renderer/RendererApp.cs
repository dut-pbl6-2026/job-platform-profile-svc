using System.Diagnostics;
using Profile.Rendering;

namespace Profile.Renderer;

// An explicit Main keeps this assembly from emitting a second public `Program` next to the API's.
// Not static, so tests can name it as the entry point type.
public sealed class RendererApp
{
    private RendererApp()
    {
    }

    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        if (!builder.Environment.IsDevelopment())
        {
            builder.Logging.ClearProviders();
            builder.Logging.AddJsonConsole();
        }

        var options = TypstRendererOptions.FromSettings(key => builder.Configuration[key]);
        builder.Services.AddSingleton(_ => new TypstEngine(options));
        builder.Services.AddProblemDetails();
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Limits.MaxRequestBodySize = options.MaxInputBytes + 16 * 1024);

        var app = builder.Build();
        await app.Services.GetRequiredService<TypstEngine>().VerifyAsync(CancellationToken.None);

        app.UseExceptionHandler();
        app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "cv-renderer" }));
        app.MapPost("/render", RenderAsync);

        await app.RunAsync();
    }

    private static async Task<IResult> RenderAsync(
        RenderRequest request,
        TypstEngine engine,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (request.TemplateCode is null || request.Locale is null || request.Format is null
            || request.Data.ValueKind != System.Text.Json.JsonValueKind.Object)
            return Results.Problem("Invalid render request.", statusCode: StatusCodes.Status400BadRequest);

        var logger = loggers.CreateLogger("Profile.Renderer");
        var started = Stopwatch.GetTimestamp();

        try
        {
            var content = await engine.CompileAsync(
                request.TemplateCode,
                request.Locale,
                request.Format,
                System.Text.Encoding.UTF8.GetBytes(request.Data.GetRawText()),
                request.Style.ValueKind == System.Text.Json.JsonValueKind.Undefined ? null : request.Style.GetRawText(),
                cancellationToken);

            logger.LogInformation(
                "Rendered {Template}/{Locale} {Format}: {Bytes} bytes in {DurationMs} ms",
                request.TemplateCode, request.Locale, request.Format, content.Length,
                (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);

            return Results.Bytes(content, request.Format == RenderFormats.Pdf ? "application/pdf" : "image/svg+xml");
        }
        catch (TypstException ex)
        {
            logger.LogWarning(
                ex, "Render failed ({Failure}) after {DurationMs} ms",
                ex.Failure, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);

            var (status, detail) = ex.Failure switch
            {
                TypstFailure.InvalidRequest => (StatusCodes.Status400BadRequest, "Invalid render request."),
                TypstFailure.InputTooLarge => (StatusCodes.Status413PayloadTooLarge, "Render input is too large."),
                TypstFailure.Unavailable => (StatusCodes.Status503ServiceUnavailable, "The renderer is busy."),
                _ => (StatusCodes.Status422UnprocessableEntity, "The CV could not be rendered."),
            };

            return Results.Problem(detail, statusCode: status);
        }
    }
}

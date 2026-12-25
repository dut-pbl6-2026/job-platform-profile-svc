using Profile.Core.Cv;
using Profile.Infrastructure.Rendering;
using Profile.Rendering;

namespace Profile.Api.Configuration;

/// <summary>
/// CV PDF rendering (CVB-07, MCP-NFR-04): the renderer container named by CV_RENDERER_URL, or a
/// local Typst process (TYPST_PATH) for development and tests.
/// </summary>
public static class CvRendererRegistration
{
    public const string UrlVariable = "CV_RENDERER_URL";

    // Covers the renderer's queue wait and its render timeout.
    private static readonly TimeSpan HttpTimeout = TimeSpan.FromSeconds(20);

    public static void AddCvRenderer(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        var url = configuration[UrlVariable];

        if (!string.IsNullOrWhiteSpace(url))
        {
            if (!Uri.TryCreate(url.TrimEnd('/') + "/", UriKind.Absolute, out var address)
                || address.Scheme is not ("http" or "https"))
                throw new InvalidOperationException($"{UrlVariable} must be an absolute http or https URL.");

            builder.Services.AddHttpClient<ICvRenderer, HttpCvRenderer>(client =>
                {
                    client.BaseAddress = address;
                    client.Timeout = HttpTimeout;
                    client.MaxResponseContentBufferSize = TypstRendererOptions.DefaultMaxOutputBytes;
                })
                // An internal call: no proxy, and no redirect off the internal network.
                .ConfigurePrimaryHttpMessageHandler(() =>
                    new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false });
            return;
        }

        if (!string.IsNullOrWhiteSpace(configuration["TYPST_PATH"]))
        {
            var options = TypstRendererOptions.FromSettings(key => configuration[key]);
            builder.Services.AddSingleton(_ => new TypstEngine(options));
            builder.Services.AddSingleton<ICvRenderer, TypstRenderer>();
            return;
        }

        if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException(
                $"{UrlVariable} is required outside Development for CV rendering.");
    }
}

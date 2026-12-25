using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Profile.Core.Cv;
using Profile.Infrastructure.Rendering;
using Xunit;

namespace Profile.Tests;

/// <summary>PDF export through the API, in local-process and renderer-service mode.</summary>
[Collection("ProfileApi")]
public class CvExportApiTests(ProfileApiFixture fixture)
{
    private static async Task<HttpResponseMessage> ExportAsync(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(Guid.NewGuid().ToString()));
        var profile = await client.PutAsJsonAsync("/api/profiles/me", new
        {
            fullName = "Nguyễn Văn An",
            summary = "- **Kỹ sư** phần mềm",
        });
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);

        return await client.GetAsync("/api/cv/export?format=pdf");
    }

    private static async Task AssertPdfAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        var content = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(content, 0, 5));
        Assert.Contains("template:ats-single@1", Encoding.Latin1.GetString(content), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportPdf_WithALocalTypst_ReturnsThePdfAndRecordsItsDuration()
    {
        using var factory = fixture.CreateFactory(settings: CvRendererServiceTests.TypstSettings());

        await AssertPdfAsync(await ExportAsync(factory));

        var metrics = await factory.CreateClient().GetStringAsync("/metrics");
        Assert.Contains("cv_render_duration_seconds_count", metrics, StringComparison.Ordinal);
        Assert.Contains("outcome=\"success\"", metrics, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportPdf_ThroughTheRendererService_ReturnsThePdf()
    {
        using var renderer = CvRendererServiceTests.RendererHost(CvRendererServiceTests.TypstSettings());
        using var factory = fixture.CreateFactory(
            services => services.AddHttpClient<ICvRenderer, HttpCvRenderer>()
                .ConfigurePrimaryHttpMessageHandler(() => renderer.Server.CreateHandler()),
            ("CV_RENDERER_URL", "http://renderer.test:5008"));

        await AssertPdfAsync(await ExportAsync(factory));
    }

    [Fact]
    public async Task ExportPdf_TemplateFailure_Returns422WithoutDiagnostics()
    {
        var root = CvRendererServiceTests.SandboxTemplate("#panic(\"private-diagnostic\")");
        using var factory = fixture.CreateFactory(settings: CvRendererServiceTests.TypstSettings(root));

        var response = await ExportAsync(factory);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private-diagnostic", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Typst", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportPdf_OversizedOutput_Returns422()
    {
        using var factory = fixture.CreateFactory(
            settings: CvRendererServiceTests.TypstSettings(extra: ("TYPST_MAX_OUTPUT_BYTES", "10")));

        var response = await ExportAsync(factory);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task ExportPdf_UnreachableRenderer_Returns503()
    {
        using var factory = fixture.CreateFactory(settings: ("CV_RENDERER_URL", "http://127.0.0.1:9"));

        var response = await ExportAsync(factory);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Profile.Core.Cv;
using Profile.Infrastructure.Rendering;
using Profile.Renderer;
using Profile.Rendering;
using Xunit;

namespace Profile.Tests;

/// <summary>Sandbox behaviour, the renderer service and the HTTP client that calls it.</summary>
public class CvRendererServiceTests
{
    internal static (string Key, string Value)[] TypstSettings(
        string? templateRoot = null, params (string Key, string Value)[] extra) =>
    [
        ("TYPST_PATH", Environment.GetEnvironmentVariable("TYPST_PATH") ?? "typst"),
        ("TYPST_TEMPLATE_ROOT", templateRoot ?? TypstRendererTests.TemplateRoot()),
        ("TYPST_WORK_ROOT", Path.Combine(Path.GetTempPath(), "job-platform-typst-tests", Guid.NewGuid().ToString("N"))),
        .. extra,
    ];

    internal static WebApplicationFactory<RendererApp> RendererHost(params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<RendererApp>().WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
        });

    internal static string SandboxTemplate(string content)
    {
        var root = Path.Combine(Path.GetTempPath(), "job-platform-typst-sandbox", Guid.NewGuid().ToString("N"));
        var directory = Path.Combine(root, "ats-single");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "vi.typ"), content);
        return root;
    }

    private static TypstRendererOptions Options(string? templateRoot = null) =>
        TypstRendererOptions.FromSettings(
            key => TypstSettings(templateRoot).FirstOrDefault(setting => setting.Key == key).Value);

    private static TypstRenderer Local(string? templateRoot = null) => new(new TypstEngine(Options(templateRoot)));

    private static CvDataDto Plain(string description, string code = "ats-single")
    {
        var cv = TypstRendererTests.Cv(code);
        return cv with
        {
            Sections =
            [
                new CvSectionDto("projects", "Projects",
                [
                    new CvEntryDto("1", "profile", "Title", null, null, null, false, description, null,
                        new Dictionary<string, string?>()),
                ]),
            ],
        };
    }

    [Theory]
    [InlineData("ats-single")]
    [InlineData("modern-two-column")]
    [InlineData("minimal-academic")]
    public async Task Render_UserTextIsNeverEvaluated(string code)
    {
        const string hostile = "#panic(\"evaluated\") #read(\"/etc/passwd\") ] $x$ \\ <a> @b `c` \"";
        var entry = new CvEntryDto("1", "profile", hostile, hostile, hostile, null, true,
            $"- **{hostile}**\n_{hostile}_\n{hostile}", "https://example.com/#panic(1)",
            new Dictionary<string, string?> { ["grade"] = hostile });
        var cv = TypstRendererTests.Cv(code) with
        {
            Personal = new CvPersonalDto(hostile, hostile, hostile, hostile, hostile, hostile, null),
            // Every section type takes its own path through a layout.
            Sections = CvSectionKeys.DefaultOrder
                .Select(type => new CvSectionDto(type, hostile, [entry]))
                .ToArray(),
        };

        var result = await Local().RenderAsync(cv, CvOutputFormat.Pdf, CancellationToken.None);

        Assert.Equal("%PDF-", Encoding.ASCII.GetString(result.Content, 0, 5));
    }

    [Fact]
    public async Task Render_AppliesRichTextAndRecordsTheTemplateVersion()
    {
        var plain = await Local().RenderAsync(Plain("plain words"), CvOutputFormat.Pdf, CancellationToken.None);
        var rich = await Local().RenderAsync(Plain("- _slanted_ words"), CvOutputFormat.Pdf, CancellationToken.None);

        Assert.DoesNotContain("-Italic", Encoding.Latin1.GetString(plain.Content), StringComparison.Ordinal);
        var text = Encoding.Latin1.GetString(rich.Content);
        Assert.Contains("-Italic", text, StringComparison.Ordinal);
        Assert.Contains("template:ats-single@1", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Render_TemplatePackagesCannotBeDownloaded()
    {
        var root = SandboxTemplate("#import \"@preview/example:0.1.0\": *");

        var error = await Assert.ThrowsAsync<CvRenderException>(
            () => Local(root).RenderAsync(Plain("x"), CvOutputFormat.Pdf, CancellationToken.None));

        Assert.Contains("failed to download package", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Render_BeyondTheConcurrencyCap_IsUnavailable()
    {
        using var engine = new TypstEngine(Options() with { MaxConcurrency = 1, QueueTimeout = TimeSpan.Zero });
        var renderer = new TypstRenderer(engine);

        var first = renderer.RenderAsync(Plain("x"), CvOutputFormat.Pdf, CancellationToken.None);
        await Assert.ThrowsAsync<CvRendererUnavailableException>(
            () => renderer.RenderAsync(Plain("x"), CvOutputFormat.Pdf, CancellationToken.None));

        Assert.NotEmpty((await first).Content);
        Assert.NotEmpty((await renderer.RenderAsync(Plain("x"), CvOutputFormat.Pdf, CancellationToken.None)).Content);
    }

    [Fact]
    public async Task Service_HealthAndRender()
    {
        using var host = RendererHost(TypstSettings());
        using var client = host.CreateClient();

        var health = await client.GetFromJsonAsync<JsonElement>("/health");
        Assert.Equal("cv-renderer", health.GetProperty("service").GetString());

        var renderer = new HttpCvRenderer(client);
        var result = await renderer.RenderAsync(
            Plain("- Tiếng Việt **đậm**"), CvOutputFormat.Pdf, CancellationToken.None);

        Assert.Equal("%PDF-", Encoding.ASCII.GetString(result.Content, 0, 5));
        Assert.Equal(64, result.ContentHash.Length);
    }

    [Theory]
    [InlineData("""{"templateCode":"missing","locale":"vi","format":"pdf","data":{}}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"templateCode":"../x","locale":"vi","format":"pdf","data":{}}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"templateCode":"ats-single","locale":"vi","format":"png","data":{}}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"templateCode":"ats-single","locale":"vi","format":"pdf"}""", HttpStatusCode.BadRequest)]
    [InlineData("""{}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"templateCode":"ats-single","locale":"vi","format":"pdf","data":{}}""", HttpStatusCode.UnprocessableEntity)]
    public async Task Service_RejectsBadRequestsWithoutDiagnostics(string body, HttpStatusCode expected)
    {
        using var host = RendererHost(TypstSettings());
        using var client = host.CreateClient();

        var response = await client.PostAsync("/render", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(expected, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("error:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Typst", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Service_OversizedInput_Returns413()
    {
        using var host = RendererHost(TypstSettings(extra: ("TYPST_MAX_INPUT_BYTES", "20")));
        using var client = host.CreateClient();

        var response = await client.PostAsync("/render", new StringContent(
            """{"templateCode":"ats-single","locale":"vi","format":"pdf","data":{"long":"0123456789012345"}}""",
            Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, typeof(CvRenderException))]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, typeof(CvRenderException))]
    [InlineData(HttpStatusCode.ServiceUnavailable, typeof(CvRendererUnavailableException))]
    [InlineData(HttpStatusCode.InternalServerError, typeof(CvRendererUnavailableException))]
    [InlineData(HttpStatusCode.NotFound, typeof(CvRendererUnavailableException))]
    public async Task Client_MapsRendererFailures(HttpStatusCode status, Type expected)
    {
        var renderer = Client(_ => Task.FromResult(new HttpResponseMessage(status)));

        await Assert.ThrowsAsync(
            expected, () => renderer.RenderAsync(Plain("x"), CvOutputFormat.Pdf, CancellationToken.None));
    }

    [Fact]
    public async Task Client_ConnectionFailureAndTimeout_AreUnavailable()
    {
        foreach (var failure in new Exception[] { new HttpRequestException("refused"), new TaskCanceledException() })
        {
            var renderer = Client(_ => Task.FromException<HttpResponseMessage>(failure));

            await Assert.ThrowsAsync<CvRendererUnavailableException>(
                () => renderer.RenderAsync(Plain("x"), CvOutputFormat.Pdf, CancellationToken.None));
        }
    }

    [Fact]
    public async Task Client_SendsTheLabelledParsedPayload()
    {
        var body = "";
        var renderer = Client(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1]) };
        });

        await renderer.RenderAsync(Plain("- **Đà Nẵng**"), CvOutputFormat.Pdf, CancellationToken.None);

        using var sent = JsonDocument.Parse(body);
        Assert.Equal("pdf", sent.RootElement.GetProperty("format").GetString());
        var item = sent.RootElement.GetProperty("data").GetProperty("sections")[0].GetProperty("items")[0];
        Assert.True(item.GetProperty("blocks")[0].GetProperty("bullet").GetBoolean());
        Assert.Contains("Đà Nẵng", body, StringComparison.Ordinal);
    }

    private static HttpCvRenderer Client(Func<HttpRequestMessage, Task<HttpResponseMessage>> handle) =>
        new(new HttpClient(new StubHandler(handle)) { BaseAddress = new Uri("http://renderer.test/") });

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handle) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => handle(request);
    }
}

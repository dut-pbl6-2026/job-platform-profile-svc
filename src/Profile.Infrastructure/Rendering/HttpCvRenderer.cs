using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Profile.Core.Cv;
using Profile.Rendering;

namespace Profile.Infrastructure.Rendering;

/// <summary>Renders through the isolated renderer container.</summary>
public sealed class HttpCvRenderer(HttpClient client) : ICvRenderer
{
    public async Task<CvRenderResult> RenderAsync(
        CvDataDto cv,
        CvOutputFormat format,
        CancellationToken cancellationToken)
    {
        var request = new RenderRequest(
            cv.Template.Code,
            cv.Locale,
            format == CvOutputFormat.Pdf ? RenderFormats.Pdf : RenderFormats.Svg,
            ParseStyle(cv.Template.StyleJson),
            JsonSerializer.SerializeToElement(CvRenderPayload.From(cv), RenderJson.Options));

        try
        {
            using var response = await client.PostAsJsonAsync(
                "render", request, RenderJson.Options, cancellationToken);

            if (response.StatusCode is HttpStatusCode.BadRequest
                or HttpStatusCode.RequestEntityTooLarge
                or HttpStatusCode.UnprocessableEntity)
                throw new CvRenderException($"The renderer rejected the CV ({(int)response.StatusCode}).");

            if (response.StatusCode != HttpStatusCode.OK)
                throw new CvRendererUnavailableException($"The renderer answered {(int)response.StatusCode}.");

            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return CvRenderResult.Create(content, format, cv);
        }
        catch (HttpRequestException ex)
        {
            throw new CvRendererUnavailableException("The renderer request failed.", ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CvRendererUnavailableException("The renderer did not answer in time.", ex);
        }
    }

    private static JsonElement ParseStyle(string? styleJson)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(styleJson) ? "{}" : styleJson);
        return document.RootElement.Clone();
    }
}

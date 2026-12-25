using System.Text.Json;
using Profile.Core.Cv;
using Profile.Rendering;

namespace Profile.Infrastructure.Rendering;

/// <summary>Renders with a Typst process on this host: development and tests.</summary>
public sealed class TypstRenderer(TypstEngine engine) : ICvRenderer
{
    public async Task<CvRenderResult> RenderAsync(
        CvDataDto cv,
        CvOutputFormat format,
        CancellationToken cancellationToken)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(CvRenderPayload.From(cv), RenderJson.Options);

        try
        {
            var content = await engine.CompileAsync(
                cv.Template.Code,
                cv.Locale,
                format == CvOutputFormat.Pdf ? RenderFormats.Pdf : RenderFormats.Svg,
                data,
                cv.Template.StyleJson,
                cancellationToken);

            return CvRenderResult.Create(content, format, cv);
        }
        catch (TypstException ex) when (ex.Failure == TypstFailure.Unavailable)
        {
            throw new CvRendererUnavailableException(ex.Message, ex);
        }
        catch (TypstException ex)
        {
            throw new CvRenderException(ex.Message, ex);
        }
    }
}

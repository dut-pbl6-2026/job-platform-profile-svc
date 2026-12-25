using System.Text.Encodings.Web;
using System.Text.Json;

namespace Profile.Rendering;

public sealed record RenderRequest(
    string TemplateCode,
    string Locale,
    string Format,
    JsonElement Style,
    JsonElement Data);

public static class RenderJson
{
    // The output only ever reaches Typst or the renderer, never HTML. Relaxed escaping keeps
    // Vietnamese text at its UTF-8 size instead of six bytes a character against the input limit.
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

public static class RenderFormats
{
    public const string Pdf = "pdf";
    public const string Svg = "svg";
}

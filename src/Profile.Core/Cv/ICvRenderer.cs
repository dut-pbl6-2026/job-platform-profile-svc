using System.Security.Cryptography;

namespace Profile.Core.Cv;

public enum CvOutputFormat
{
    Pdf,
    Svg,
}

public sealed record CvRenderResult(
    byte[] Content,
    string ContentHash,
    CvOutputFormat Format,
    string TemplateCode,
    string Locale)
{
    public static CvRenderResult Create(byte[] content, CvOutputFormat format, CvDataDto cv) => new(
        content,
        Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(),
        format,
        cv.Template.Code,
        cv.Locale);
}

public interface ICvRenderer
{
    Task<CvRenderResult> RenderAsync(
        CvDataDto cv,
        CvOutputFormat format,
        CancellationToken cancellationToken);
}

/// <summary>This CV cannot be rendered. The message may carry diagnostics: log it, never return it.</summary>
public sealed class CvRenderException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>The renderer is unreachable, busy or misconfigured; the same request may succeed later.</summary>
public sealed class CvRendererUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

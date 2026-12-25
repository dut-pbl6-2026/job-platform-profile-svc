using System.Text.Json;

namespace Profile.Api.Endpoints;

internal static class DomainErrors
{
    /// <summary>Maps a domain argument failure to a 400 keyed by the offending field.</summary>
    public static IResult Validation(ArgumentException exception, string fallbackKey)
    {
        var message = exception.Message;
        var suffix = message.IndexOf(" (Parameter '", StringComparison.Ordinal);

        return Invalid(
            JsonNamingPolicy.CamelCase.ConvertName(exception.ParamName ?? fallbackKey),
            suffix < 0 ? message : message[..suffix]);
    }

    public static IResult Invalid(string key, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { { key, [message] } });
}

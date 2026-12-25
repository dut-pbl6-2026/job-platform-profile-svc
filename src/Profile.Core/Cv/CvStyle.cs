using System.Text.Json;
using System.Text.RegularExpressions;

namespace Profile.Core.Cv;

public static partial class CvStyle
{
    public const string Accent = "accent";
    public const string FontSizePt = "fontSizePt";
    public const string MarginCm = "marginCm";

    private const string ParameterName = "styleJson";

    private static readonly IReadOnlyDictionary<string, (double Min, double Max)> Ranges =
        new Dictionary<string, (double Min, double Max)>(StringComparer.Ordinal)
        {
            [FontSizePt] = (8, 14),
            [MarginCm] = (0.5, 3),
        };

    [GeneratedRegex(@"^#[0-9a-fA-F]{6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex HexColour();

    /// <summary>Returns the style with only known, type- and range-checked keys.</summary>
    public static string Normalize(string style)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(style);
        }
        catch (JsonException)
        {
            throw Invalid("Style must be valid JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw Invalid("Style must be a JSON object.");

            var values = new SortedDictionary<string, object>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
                values[property.Name] = Value(property);

            return JsonSerializer.Serialize(values);
        }
    }

    private static object Value(JsonProperty property)
    {
        if (property.Name == Accent)
        {
            return property.Value.ValueKind == JsonValueKind.String
                   && property.Value.GetString() is { } colour && HexColour().IsMatch(colour)
                ? colour
                : throw Invalid($"Style '{Accent}' must be a colour written as #RRGGBB.");
        }

        if (!Ranges.TryGetValue(property.Name, out var range))
            throw Invalid($"Unknown style key. Allowed keys: {Accent}, {FontSizePt}, {MarginCm}.");

        return property.Value.ValueKind == JsonValueKind.Number
               && property.Value.TryGetDouble(out var number)
               && number >= range.Min && number <= range.Max
            ? number
            : throw Invalid(FormattableString.Invariant(
                $"Style '{property.Name}' must be a number from {range.Min} to {range.Max}."));
    }

    private static ArgumentException Invalid(string message) => new(message, ParameterName);
}

using System.Text.Json;
using Profile.Core.Cv;
using SharedKernel;

namespace Profile.Core.Entities;

public class CvDocument : Entity
{
    public const int MaxStyleJsonLength = 4000;
    public const int MaxSectionOrderJsonLength = 1000;

    public Guid ProfileId { get; private set; }
    public UserProfile? Profile { get; private set; }
    public string TemplateCode { get; private set; } = CvTemplates.DefaultCode;
    public int TemplateVersion { get; private set; } = 1;
    public string StyleJson { get; private set; } = "{}";
    public string SectionOrderJson { get; private set; } = JsonSerializer.Serialize(CvSectionKeys.DefaultOrder);
    public string Locale { get; private set; } = CvTemplates.Vietnamese;
    public int Version { get; private set; } = 1;

    private CvDocument() { }

    public CvDocument(Guid profileId) => ProfileId = profileId;

    public IReadOnlyList<string> SectionOrder =>
        JsonSerializer.Deserialize<string[]>(SectionOrderJson) ?? CvSectionKeys.DefaultOrder;

    public void Update(string templateCode, string? styleJson, IReadOnlyList<string>? sectionOrder, string locale)
    {
        var template = CvTemplates.Find(templateCode)
            ?? throw new ArgumentException("Unknown template.", nameof(templateCode));

        if (!CvTemplates.IsSupportedLocale(locale))
            throw new ArgumentException("Locale must be 'vi' or 'en'.", nameof(locale));

        var style = string.IsNullOrWhiteSpace(styleJson) ? "{}" : styleJson.Trim();
        if (style.Length > MaxStyleJsonLength)
            throw new ArgumentException($"Style must not exceed {MaxStyleJsonLength} characters.", nameof(styleJson));
        style = CvStyle.Normalize(style);

        var order = (sectionOrder ?? CvSectionKeys.DefaultOrder)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (order.Length == 0 || order.Any(key => !CvSectionKeys.IsKnown(key)))
            throw new ArgumentException("Section order contains an unknown section.", nameof(sectionOrder));

        var orderJson = JsonSerializer.Serialize(order);
        if (orderJson.Length > MaxSectionOrderJsonLength)
            throw new ArgumentException(
                $"Section order must not exceed {MaxSectionOrderJsonLength} characters.", nameof(sectionOrder));

        TemplateCode = template.Code;
        TemplateVersion = template.Version;
        StyleJson = style;
        SectionOrderJson = orderJson;
        Locale = locale;
        Version++;
        Touch();
    }

    public CvDocumentConfig ToConfig() => new(
        TemplateCode,
        CvTemplates.Find(TemplateCode)?.Version ?? TemplateVersion,
        CvTemplates.Find(TemplateCode)?.Name ?? TemplateCode,
        StyleJson,
        SectionOrder,
        Locale);
}

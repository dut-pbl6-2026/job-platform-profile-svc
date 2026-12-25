using System.Text.Json;
using Profile.Core.Cv;
using SharedKernel;

namespace Profile.Core.Entities;

public class CvSupplementItem : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxSubtitleLength = 200;
    public const int MaxDescriptionLength = 2000;
    public const int MaxUrlLength = 512;
    public const int MaxPayloadJsonLength = 4000;

    public Guid ProfileId { get; private set; }
    public UserProfile? Profile { get; private set; }
    public string SectionType { get; private set; } = "";
    public string Title { get; private set; } = "";
    public string? Subtitle { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public bool IsCurrent { get; private set; }
    public string? Description { get; private set; }
    public string? Url { get; private set; }
    public string PayloadJson { get; private set; } = "{}";
    public int SortOrder { get; private set; }
    public bool IsPromoted { get; private set; }
    public Guid? PromotedEntityId { get; private set; }

    private CvSupplementItem() { }

    public CvSupplementItem(
        Guid profileId,
        string sectionType,
        string title,
        string? subtitle,
        DateOnly? startDate,
        DateOnly? endDate,
        bool isCurrent,
        string? description,
        string? url,
        string? payloadJson)
    {
        Validate(sectionType, title, subtitle, description, startDate, endDate, isCurrent);
        ProfileId = profileId;
        SectionType = sectionType;
        Title = title.Trim();
        Subtitle = subtitle?.Trim();
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        Description = description?.Trim();
        Url = NormalizeUrl(url);
        PayloadJson = NormalizePayload(payloadJson);
    }

    public IReadOnlyDictionary<string, string> Payload =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(PayloadJson) ?? [];

    public void Update(
        string sectionType,
        string title,
        string? subtitle,
        DateOnly? startDate,
        DateOnly? endDate,
        bool isCurrent,
        string? description,
        string? url,
        string? payloadJson)
    {
        Validate(sectionType, title, subtitle, description, startDate, endDate, isCurrent);
        var normalizedUrl = NormalizeUrl(url);
        var normalizedPayload = NormalizePayload(payloadJson);

        SectionType = sectionType;
        Title = title.Trim();
        Subtitle = subtitle?.Trim();
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        Description = description?.Trim();
        Url = normalizedUrl;
        PayloadJson = normalizedPayload;
        Touch();
    }

    public void Reorder(int sortOrder)
    {
        SortOrder = sortOrder;
        Touch();
    }

    public void MarkPromoted(Guid entityId)
    {
        if (IsPromoted)
            throw new InvalidOperationException("Supplement item is already promoted.");
        IsPromoted = true;
        PromotedEntityId = entityId;
        Touch();
    }

    private static void Validate(
        string sectionType, string title, string? subtitle, string? description,
        DateOnly? startDate, DateOnly? endDate, bool isCurrent)
    {
        if (!CvSectionKeys.IsKnown(sectionType))
            throw new ArgumentException("Unknown CV section type.", nameof(sectionType));
        ArgumentException.ThrowIfNullOrWhiteSpace(title, nameof(title));

        if (title.Trim().Length > MaxTitleLength)
            throw new ArgumentException($"Title must not exceed {MaxTitleLength} characters.", nameof(title));
        if (subtitle is not null && subtitle.Trim().Length > MaxSubtitleLength)
            throw new ArgumentException($"Subtitle must not exceed {MaxSubtitleLength} characters.", nameof(subtitle));
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new ArgumentException($"Description must not exceed {MaxDescriptionLength} characters.", nameof(description));
        if (!isCurrent && startDate.HasValue && endDate.HasValue && endDate.Value < startDate.Value)
            throw new ArgumentException("EndDate must be >= StartDate when not current.", nameof(endDate));
    }

    private static string? NormalizeUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var value = raw.Trim();
        if (value.Length > MaxUrlLength)
            throw new ArgumentException($"Url must not exceed {MaxUrlLength} characters.", nameof(raw));
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("Url must be an absolute https URL with a host and no user information.", nameof(raw));

        return value;
    }

    private static string NormalizePayload(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return "{}";

        var value = payloadJson.Trim();
        if (value.Length > MaxPayloadJsonLength)
            throw new ArgumentException($"Payload must not exceed {MaxPayloadJsonLength} characters.", nameof(payloadJson));

        try
        {
            var payload = JsonSerializer.Deserialize<Dictionary<string, string>>(value)
                ?? throw new ArgumentException("Payload must be a JSON object.", nameof(payloadJson));
            return JsonSerializer.Serialize(payload);
        }
        catch (JsonException)
        {
            throw new ArgumentException("Payload must be a JSON object of string values.", nameof(payloadJson));
        }
    }
}

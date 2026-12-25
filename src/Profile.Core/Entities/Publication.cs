namespace Profile.Core.Entities;

public class Publication : ProfileSectionEntity
{
    public const int MaxTitleLength = 300;
    public const int MaxVenueLength = 200;
    public const int MaxUrlLength = 512;
    public const int MaxDoiLength = 128;
    public const int MaxDescriptionLength = 1000;

    public string Title { get; private set; } = "";
    public string? Venue { get; private set; }
    public DateOnly? PublishedOn { get; private set; }
    public string? Url { get; private set; }
    public string? Doi { get; private set; }
    public string? Description { get; private set; }

    private Publication() { }

    public Publication(
        Guid profileId,
        string title,
        string? venue,
        DateOnly? publishedOn,
        string? url,
        string? doi,
        string? description)
    {
        Validate(title, venue, doi, description);
        ProfileId = profileId;
        Title = title.Trim();
        Venue = venue?.Trim();
        PublishedOn = publishedOn;
        Url = NormalizeOptionalUrl(url, MaxUrlLength, nameof(Url));
        Doi = doi?.Trim();
        Description = description?.Trim();
    }

    public void Update(
        string title,
        string? venue,
        DateOnly? publishedOn,
        string? url,
        string? doi,
        string? description)
    {
        Validate(title, venue, doi, description);
        var normalizedUrl = NormalizeOptionalUrl(url, MaxUrlLength, nameof(Url));
        Title = title.Trim();
        Venue = venue?.Trim();
        PublishedOn = publishedOn;
        Url = normalizedUrl;
        Doi = doi?.Trim();
        Description = description?.Trim();
        Touch();
    }

    private static void Validate(string title, string? venue, string? doi, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title, nameof(title));
        ValidateMaxLength(title, MaxTitleLength, nameof(Title));
        ValidateMaxLength(venue, MaxVenueLength, nameof(Venue));
        ValidateMaxLength(doi, MaxDoiLength, nameof(Doi));
        ValidateMaxLength(description, MaxDescriptionLength, nameof(Description));
    }
}

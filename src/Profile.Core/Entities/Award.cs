namespace Profile.Core.Entities;

public class Award : ProfileSectionEntity
{
    public const int MaxTitleLength = 200;
    public const int MaxIssuerLength = 200;
    public const int MaxDescriptionLength = 1000;

    public string Title { get; private set; } = "";
    public string? Issuer { get; private set; }
    public DateOnly? AwardedOn { get; private set; }
    public string? Description { get; private set; }

    private Award() { }

    public Award(Guid profileId, string title, string? issuer, DateOnly? awardedOn, string? description)
    {
        Validate(title, issuer, description);
        ProfileId = profileId;
        Title = title.Trim();
        Issuer = issuer?.Trim();
        AwardedOn = awardedOn;
        Description = description?.Trim();
    }

    public void Update(string title, string? issuer, DateOnly? awardedOn, string? description)
    {
        Validate(title, issuer, description);
        Title = title.Trim();
        Issuer = issuer?.Trim();
        AwardedOn = awardedOn;
        Description = description?.Trim();
        Touch();
    }

    private static void Validate(string title, string? issuer, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title, nameof(title));
        ValidateMaxLength(title, MaxTitleLength, nameof(Title));
        ValidateMaxLength(issuer, MaxIssuerLength, nameof(Issuer));
        ValidateMaxLength(description, MaxDescriptionLength, nameof(Description));
    }
}

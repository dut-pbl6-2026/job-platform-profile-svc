namespace Profile.Core.Entities;

public class ProfileLink : ProfileSectionEntity
{
    public const int MaxLabelLength = 50;
    public const int MaxUrlLength = 512;

    public string Label { get; private set; } = "";
    public string Url { get; private set; } = "";

    private ProfileLink() { }

    public ProfileLink(Guid profileId, string label, string url)
    {
        Validate(label, url);
        ProfileId = profileId;
        Label = label.Trim();
        Url = NormalizeOptionalUrl(url, MaxUrlLength, nameof(Url))!;
    }

    public void Update(string label, string url)
    {
        Validate(label, url);
        var normalizedUrl = NormalizeOptionalUrl(url, MaxUrlLength, nameof(Url))!;
        Label = label.Trim();
        Url = normalizedUrl;
        Touch();
    }

    private static void Validate(string label, string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label, nameof(label));
        ArgumentException.ThrowIfNullOrWhiteSpace(url, nameof(url));
        ValidateMaxLength(label, MaxLabelLength, nameof(Label));
    }
}

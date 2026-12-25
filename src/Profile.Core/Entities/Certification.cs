namespace Profile.Core.Entities;

public class Certification : ProfileSectionEntity
{
    public const int MaxNameLength = 200;
    public const int MaxIssuerLength = 200;
    public const int MaxCredentialIdLength = 128;
    public const int MaxUrlLength = 512;

    public string Name { get; private set; } = "";
    public string? Issuer { get; private set; }
    public string? CredentialId { get; private set; }
    public string? CredentialUrl { get; private set; }
    public DateOnly? IssuedOn { get; private set; }
    public DateOnly? ExpiresOn { get; private set; }

    private Certification() { }

    public Certification(
        Guid profileId,
        string name,
        string? issuer,
        string? credentialId,
        string? credentialUrl,
        DateOnly? issuedOn,
        DateOnly? expiresOn)
    {
        Validate(name, issuer, credentialId, credentialUrl, issuedOn, expiresOn);
        ProfileId = profileId;
        Name = name.Trim();
        Issuer = issuer?.Trim();
        CredentialId = credentialId?.Trim();
        CredentialUrl = NormalizeOptionalUrl(credentialUrl, MaxUrlLength, nameof(CredentialUrl));
        IssuedOn = issuedOn;
        ExpiresOn = expiresOn;
    }

    public void Update(
        string name,
        string? issuer,
        string? credentialId,
        string? credentialUrl,
        DateOnly? issuedOn,
        DateOnly? expiresOn)
    {
        Validate(name, issuer, credentialId, credentialUrl, issuedOn, expiresOn);
        var normalizedUrl = NormalizeOptionalUrl(credentialUrl, MaxUrlLength, nameof(CredentialUrl));
        Name = name.Trim();
        Issuer = issuer?.Trim();
        CredentialId = credentialId?.Trim();
        CredentialUrl = normalizedUrl;
        IssuedOn = issuedOn;
        ExpiresOn = expiresOn;
        Touch();
    }

    private static void Validate(
        string name, string? issuer, string? credentialId, string? credentialUrl,
        DateOnly? issuedOn, DateOnly? expiresOn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(name));
        ValidateMaxLength(name, MaxNameLength, nameof(Name));
        ValidateMaxLength(issuer, MaxIssuerLength, nameof(Issuer));
        ValidateMaxLength(credentialId, MaxCredentialIdLength, nameof(CredentialId));
        if (issuedOn.HasValue && expiresOn.HasValue && expiresOn.Value < issuedOn.Value)
            throw new ArgumentException("ExpiresOn must be >= IssuedOn.", nameof(expiresOn));
    }
}

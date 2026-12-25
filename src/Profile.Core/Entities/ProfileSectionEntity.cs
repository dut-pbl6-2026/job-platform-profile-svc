using SharedKernel;

namespace Profile.Core.Entities;

public abstract class ProfileSectionEntity : Entity
{
    public Guid ProfileId { get; protected set; }
    public UserProfile? Profile { get; protected set; }
    public int SortOrder { get; protected set; }

    public void Reorder(int sortOrder)
    {
        SortOrder = sortOrder;
        Touch();
    }

    protected static void ValidateMaxLength(string? value, int maxLength, string field)
    {
        if (value is not null && value.Trim().Length > maxLength)
            throw new ArgumentException($"{field} must not exceed {maxLength} characters.", field);
    }

    protected static void ValidateDateRange(DateOnly? start, DateOnly? end, bool isCurrent)
    {
        if (!isCurrent && start.HasValue && end.HasValue && end.Value < start.Value)
            throw new ArgumentException("EndDate must be >= StartDate when not current.", nameof(end));
    }

    protected static string? NormalizeOptionalUrl(string? raw, int maxLength, string field)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var value = raw.Trim();
        ValidateMaxLength(value, maxLength, field);

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException(
                $"{field} must be an absolute https URL with a host and no user information.", field);

        return value;
    }
}

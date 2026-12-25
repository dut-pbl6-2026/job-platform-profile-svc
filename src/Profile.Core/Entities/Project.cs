namespace Profile.Core.Entities;

public class Project : ProfileSectionEntity
{
    public const int MaxNameLength = 200;
    public const int MaxRoleLength = 128;
    public const int MaxDescriptionLength = 2000;
    public const int MaxUrlLength = 512;

    public string Name { get; private set; } = "";
    public string? Role { get; private set; }
    public string? Description { get; private set; }
    public string? Url { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public bool IsCurrent { get; private set; }

    private Project() { }

    public Project(
        Guid profileId,
        string name,
        string? role,
        string? description,
        string? url,
        DateOnly? startDate,
        DateOnly? endDate,
        bool isCurrent)
    {
        Validate(name, role, description, url, startDate, endDate, isCurrent);
        ProfileId = profileId;
        Name = name.Trim();
        Role = role?.Trim();
        Description = description?.Trim();
        Url = NormalizeOptionalUrl(url, MaxUrlLength, nameof(Url));
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
    }

    public void Update(
        string name,
        string? role,
        string? description,
        string? url,
        DateOnly? startDate,
        DateOnly? endDate,
        bool isCurrent)
    {
        Validate(name, role, description, url, startDate, endDate, isCurrent);
        var normalizedUrl = NormalizeOptionalUrl(url, MaxUrlLength, nameof(Url));
        Name = name.Trim();
        Role = role?.Trim();
        Description = description?.Trim();
        Url = normalizedUrl;
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        Touch();
    }

    private static void Validate(
        string name, string? role, string? description, string? url,
        DateOnly? startDate, DateOnly? endDate, bool isCurrent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(name));
        ValidateMaxLength(name, MaxNameLength, nameof(Name));
        ValidateMaxLength(role, MaxRoleLength, nameof(Role));
        ValidateMaxLength(description, MaxDescriptionLength, nameof(Description));
        ValidateDateRange(startDate, endDate, isCurrent);
    }
}

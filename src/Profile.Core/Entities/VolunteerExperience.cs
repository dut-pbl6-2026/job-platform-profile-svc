namespace Profile.Core.Entities;

public class VolunteerExperience : ProfileSectionEntity
{
    public const int MaxOrganizationLength = 200;
    public const int MaxRoleLength = 128;
    public const int MaxDescriptionLength = 2000;

    public string Organization { get; private set; } = "";
    public string? Role { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public bool IsCurrent { get; private set; }
    public string? Description { get; private set; }

    private VolunteerExperience() { }

    public VolunteerExperience(
        Guid profileId,
        string organization,
        string? role,
        DateOnly? startDate,
        DateOnly? endDate,
        bool isCurrent,
        string? description)
    {
        Validate(organization, role, description, startDate, endDate, isCurrent);
        ProfileId = profileId;
        Organization = organization.Trim();
        Role = role?.Trim();
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        Description = description?.Trim();
    }

    public void Update(
        string organization,
        string? role,
        DateOnly? startDate,
        DateOnly? endDate,
        bool isCurrent,
        string? description)
    {
        Validate(organization, role, description, startDate, endDate, isCurrent);
        Organization = organization.Trim();
        Role = role?.Trim();
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        Description = description?.Trim();
        Touch();
    }

    private static void Validate(
        string organization, string? role, string? description,
        DateOnly? startDate, DateOnly? endDate, bool isCurrent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(organization, nameof(organization));
        ValidateMaxLength(organization, MaxOrganizationLength, nameof(Organization));
        ValidateMaxLength(role, MaxRoleLength, nameof(Role));
        ValidateMaxLength(description, MaxDescriptionLength, nameof(Description));
        ValidateDateRange(startDate, endDate, isCurrent);
    }
}

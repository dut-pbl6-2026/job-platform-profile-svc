using SharedKernel;

namespace Profile.Core.Entities;

public class CustomSection : ProfileSectionEntity
{
    public const int MaxTitleLength = 100;

    public string Title { get; private set; } = "";
    public ICollection<CustomSectionEntry> Entries { get; private set; } = new List<CustomSectionEntry>();

    private CustomSection() { }

    public CustomSection(Guid profileId, string title)
    {
        Validate(title);
        ProfileId = profileId;
        Title = title.Trim();
    }

    public void Update(string title)
    {
        Validate(title);
        Title = title.Trim();
        Touch();
    }

    private static void Validate(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title, nameof(title));
        ValidateMaxLength(title, MaxTitleLength, nameof(Title));
    }
}

public class CustomSectionEntry : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxSubtitleLength = 200;
    public const int MaxDescriptionLength = 2000;

    public Guid CustomSectionId { get; private set; }
    public CustomSection? CustomSection { get; private set; }
    public string Title { get; private set; } = "";
    public string? Subtitle { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }

    private CustomSectionEntry() { }

    public CustomSectionEntry(
        Guid customSectionId,
        string title,
        string? subtitle,
        DateOnly? startDate,
        DateOnly? endDate,
        string? description)
    {
        Validate(title, subtitle, description, startDate, endDate);
        CustomSectionId = customSectionId;
        Title = title.Trim();
        Subtitle = subtitle?.Trim();
        StartDate = startDate;
        EndDate = endDate;
        Description = description?.Trim();
    }

    public void Update(
        string title,
        string? subtitle,
        DateOnly? startDate,
        DateOnly? endDate,
        string? description)
    {
        Validate(title, subtitle, description, startDate, endDate);
        Title = title.Trim();
        Subtitle = subtitle?.Trim();
        StartDate = startDate;
        EndDate = endDate;
        Description = description?.Trim();
        Touch();
    }

    public void Reorder(int sortOrder)
    {
        SortOrder = sortOrder;
        Touch();
    }

    private static void Validate(
        string title, string? subtitle, string? description,
        DateOnly? startDate, DateOnly? endDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title, nameof(title));
        if (title.Trim().Length > MaxTitleLength)
            throw new ArgumentException($"Title must not exceed {MaxTitleLength} characters.", nameof(title));
        if (subtitle is not null && subtitle.Trim().Length > MaxSubtitleLength)
            throw new ArgumentException($"Subtitle must not exceed {MaxSubtitleLength} characters.", nameof(subtitle));
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new ArgumentException($"Description must not exceed {MaxDescriptionLength} characters.", nameof(description));
        if (startDate.HasValue && endDate.HasValue && endDate.Value < startDate.Value)
            throw new ArgumentException("EndDate must be >= StartDate.", nameof(endDate));
    }
}

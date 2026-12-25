namespace Profile.Core.Entities;

public class Language : ProfileSectionEntity
{
    public const int MaxNameLength = 100;
    public const int MaxLevelLength = 32;

    public static readonly IReadOnlyList<string> Levels =
        ["Basic", "Intermediate", "Advanced", "Fluent", "Native"];

    public string Name { get; private set; } = "";
    public string Level { get; private set; } = "Intermediate";

    private Language() { }

    public Language(Guid profileId, string name, string level)
    {
        Validate(name, level);
        ProfileId = profileId;
        Name = name.Trim();
        Level = level;
    }

    public void Update(string name, string level)
    {
        Validate(name, level);
        Name = name.Trim();
        Level = level;
        Touch();
    }

    private static void Validate(string name, string level)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(name));
        ValidateMaxLength(name, MaxNameLength, nameof(Name));

        if (!Levels.Contains(level, StringComparer.Ordinal))
            throw new ArgumentException($"Level must be one of: {string.Join(", ", Levels)}.", nameof(level));
    }
}

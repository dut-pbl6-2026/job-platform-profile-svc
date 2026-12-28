using SharedKernel;

namespace Profile.Core.Entities;

/// <summary>
/// Hồ sơ người dùng — PROFILE-01-01 (SRS 3.6.4).
/// Chứa thông tin cá nhân. Trường PII (phone, address, dateOfBirth)
/// được lưu dạng ciphertext AES-256-GCM ở tầng ứng dụng (SEC-08).
/// </summary>
public class UserProfile : Entity
{
    /// <summary>Name of a profile created by adding a child entry before the user named it.</summary>
    public const string PlaceholderFullName = "Unknown";

    /// <summary>UserId liên kết 1:1 với User trong Auth Service.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Họ tên đầy đủ — max 128, required.</summary>
    public string FullName { get; private set; } = "";

    /// <summary>Tiêu đề nghề nghiệp — max 256, nullable.</summary>
    public string? Headline { get; private set; }

    /// <summary>Tóm tắt bản thân — max 2000, nullable.</summary>
    public string? Summary { get; private set; }

    /// <summary>URL ảnh đại diện — max 512, nullable.</summary>
    public string? AvatarUrl { get; private set; }

    /// <summary>Ảnh đại diện đã tải lên (PNG/JPEG/WebP, tối đa 2 MB) — nullable; phục vụ tại /api/profiles/avatars/{userId}.</summary>
    public byte[]? AvatarBytes { get; private set; }

    /// <summary>Content type của ảnh đã tải lên (image/png, image/jpeg, image/webp).</summary>
    public string? AvatarContentType { get; private set; }

    /// <summary>Số điện thoại đã mã hóa AES-256-GCM (SEC-08). Không bao giờ lưu plaintext.</summary>
    public string? PhoneEncrypted { get; private set; }

    /// <summary>Địa chỉ đã mã hóa AES-256-GCM (SEC-08). Không bao giờ lưu plaintext.</summary>
    public string? AddressEncrypted { get; private set; }

    /// <summary>Ngày sinh đã mã hóa AES-256-GCM (SEC-08). Không bao giờ lưu plaintext.</summary>
    public string? DateOfBirthEncrypted { get; private set; }

    /// <summary>Danh sách kỹ năng liên kết với hồ sơ.</summary>
    public ICollection<Skill> Skills { get; private set; } = new List<Skill>();

    /// <summary>Danh sách kinh nghiệm làm việc liên kết với hồ sơ.</summary>
    public ICollection<WorkExperience> Experiences { get; private set; } = new List<WorkExperience>();

    /// <summary>Danh sách lịch sử giáo dục liên kết với hồ sơ.</summary>
    public ICollection<Education> Educations { get; private set; } = new List<Education>();

    // EF Core constructor
    private UserProfile() { }

    /// <summary>Tạo hồ sơ mới cho user.</summary>
    public UserProfile(Guid userId, string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName, nameof(fullName));
        UserId = userId;
        FullName = fullName.Trim();
    }

    /// <summary>
    /// Cập nhật thông tin hồ sơ.
    /// Các trường PII đã được mã hóa bởi caller trước khi truyền vào (SEC-08).
    /// </summary>
    public void Update(
        string fullName,
        string? headline,
        string? summary,
        string? avatarUrl,
        string? phoneEncrypted,
        string? addressEncrypted,
        string? dateOfBirthEncrypted)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName, nameof(fullName));
        var previousAvatarUrl = AvatarUrl;
        FullName = fullName.Trim();
        Headline = headline?.Trim();
        Summary = summary?.Trim();
        AvatarUrl = avatarUrl?.Trim();
        // A different URL (or clearing it) drops the uploaded image it pointed at; saving the same
        // URL keeps the uploaded bytes so editing another field never removes the avatar.
        if (!string.Equals(previousAvatarUrl, AvatarUrl, StringComparison.Ordinal))
        {
            AvatarBytes = null;
            AvatarContentType = null;
        }
        PhoneEncrypted = phoneEncrypted;
        AddressEncrypted = addressEncrypted;
        DateOfBirthEncrypted = dateOfBirthEncrypted;
        Touch();
    }

    /// <summary>Lưu ảnh đại diện đã tải lên và trỏ AvatarUrl tới endpoint phục vụ ảnh.</summary>
    public void SetAvatarImage(byte[] bytes, string contentType, string avatarUrl)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(avatarUrl);
        AvatarBytes = bytes;
        AvatarContentType = contentType.Trim();
        AvatarUrl = avatarUrl.Trim();
        Touch();
    }

    /// <summary>Xoá ảnh đại diện (cả URL lẫn ảnh đã tải lên).</summary>
    public void ClearAvatarImage()
    {
        AvatarBytes = null;
        AvatarContentType = null;
        AvatarUrl = null;
        Touch();
    }
}

namespace Profile.Rendering;

public enum TypstFailure
{
    InvalidRequest,
    InputTooLarge,
    Failed,
    Unavailable,
}

/// <summary>The message may quote Typst diagnostics: log it, never send it to a client.</summary>
public sealed class TypstException(TypstFailure failure, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public TypstFailure Failure { get; } = failure;
}

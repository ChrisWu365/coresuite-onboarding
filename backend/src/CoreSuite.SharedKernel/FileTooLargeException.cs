namespace CoreSuite.SharedKernel;

/// <summary>
/// A stream passed to <see cref="IFileStorageService.UploadAsync"/> was larger than the storage accepts. Callers
/// validate the size first, so reaching this is a programming error, not a user error.
/// </summary>
public sealed class FileTooLargeException(long maxBytes)
    : Exception($"The content is larger than the {maxBytes} bytes the storage accepts.");

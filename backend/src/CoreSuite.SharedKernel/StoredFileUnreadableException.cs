namespace CoreSuite.SharedKernel;

/// <summary>
/// A stored file exists but cannot be decrypted: it was altered, swapped, or written under another key. This is
/// a server fault (or tampering), never a missing document, so it is answered 500 and logged.
/// </summary>
public sealed class StoredFileUnreadableException(string resource, Exception inner)
    : Exception($"The stored file of {resource} cannot be decrypted.", inner);

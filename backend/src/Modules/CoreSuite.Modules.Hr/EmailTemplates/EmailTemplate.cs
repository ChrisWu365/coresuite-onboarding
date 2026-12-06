using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>
/// The editable wording of one email. One row per <see cref="EmailTemplateKey"/>, created at startup from
/// <see cref="EmailTemplateCatalog"/>; "predefined" means the row was never edited, or was reset.
/// </summary>
public sealed class EmailTemplate : AuditableEntity
{
    public const int SubjectMaxLength = 200;

    public const int BodyMaxLength = 10_000;

    public const int EditorEmailMaxLength = 320;

    public EmailTemplate(EmailTemplateKey key)
    {
        var predefined = EmailTemplateCatalog.Of(key);
        Id = Guid.CreateVersion7();
        Key = key;
        Subject = predefined.Subject;
        Body = predefined.Body;
    }

    // Used by EF Core when it materializes a row.
    private EmailTemplate()
    {
    }

    public Guid Id { get; private set; }

    public EmailTemplateKey Key { get; private set; }

    /// <summary>Always <c>null</c> for <see cref="EmailTemplateKey.Default"/>, which has none.</summary>
    public string? Subject { get; private set; }

    public string Body { get; private set; } = string.Empty;

    /// <summary>When an admin last saved it; <c>null</c> while the wording is the predefined one.</summary>
    public DateTimeOffset? EditedAt { get; private set; }

    /// <summary>The admin's email at the time of the edit (a snapshot, not a link to the user).</summary>
    public string? EditedByEmail { get; private set; }

    /// <summary>PostgreSQL's <c>xmin</c>: changes with every write, so a save from a stale copy is refused.</summary>
    public uint Version { get; private set; }

    public bool IsPredefined => EditedAt is null;

    /// <summary>Replaces the wording; the caller has already checked the placeholders (<c>EmailTemplateDraft</c>).</summary>
    public void Update(string? subject, string body, string editorEmail, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        ArgumentException.ThrowIfNullOrWhiteSpace(editorEmail);
        if (body.Length > BodyMaxLength || (subject?.Length ?? 0) > SubjectMaxLength)
        {
            throw new ArgumentException("The subject or body is too long.");
        }

        if (Key == EmailTemplateKey.Default ? subject is not null : string.IsNullOrWhiteSpace(subject))
        {
            throw new ArgumentException("Only the default template has no subject, and every other template has one.", nameof(subject));
        }

        Subject = subject;
        Body = body;
        EditedAt = now;
        EditedByEmail = editorEmail.Length > EditorEmailMaxLength ? editorEmail[..EditorEmailMaxLength] : editorEmail;
    }

    /// <summary>Restores the predefined wording and forgets who edited it.</summary>
    public void Reset()
    {
        var predefined = EmailTemplateCatalog.Of(Key);
        Subject = predefined.Subject;
        Body = predefined.Body;
        EditedAt = null;
        EditedByEmail = null;
    }
}

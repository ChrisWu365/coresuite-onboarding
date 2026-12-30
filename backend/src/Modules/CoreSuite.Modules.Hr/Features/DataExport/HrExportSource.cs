using System.Runtime.CompilerServices;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// The tables and the list of files of HR. A column is read from the property it is mapped to, or from the decrypted value
/// behind a ciphertext column; a column that is neither throws, so nothing is exported by guess.
/// </summary>
internal sealed class HrExportSource(HrDbContext db)
{
    private static readonly HashSet<string> JsonColumns = ["health_declarations", "quiz_questions"];

    public async Task<IReadOnlyList<ExportFile>> FilesAsync(CancellationToken ct)
    {
        var employees = await db.Employees.Select(row => new { row.Id, row.FullName }).ToDictionaryAsync(row => row.Id, row => row.FullName, ct);
        var candidates = await db.Candidates.Select(row => new { row.Id, row.FullName, row.ConvertedEmployeeId }).ToDictionaryAsync(row => row.Id, ct);
        var documents = await db.Documents.AsNoTracking().OrderBy(row => row.Id)
            .Select(row => new
            {
                row.Id,
                row.StorageKey,
                row.DocumentTypeId,
                row.OriginalFileName,
                row.ContentType,
                row.EmployeeId,
                row.CandidateId,
            })
            .ToListAsync(ct);
        return ExportPaths.For(documents.Select(document =>
        {
            var candidate = document.CandidateId is { } id ? candidates.GetValueOrDefault(id) : null;
            var employeeId = document.EmployeeId ?? candidate?.ConvertedEmployeeId;
            return new ExportFileSource(
                document.Id, document.StorageKey, document.DocumentTypeId, document.OriginalFileName, document.ContentType,
                employeeId is { } employee ? (employee, employees.GetValueOrDefault(employee, string.Empty)) : null,
                candidate is null ? null : (candidate.Id, candidate.FullName));
        }));
    }

    public IReadOnlyList<ExportTable> Tables(IReadOnlyList<ExportFile> files)
    {
        var paths = files.ToDictionary(file => file.DocumentId, file => file.Path);
        var sources = new Dictionary<string, Func<ExportTableSpec, ExportTable>>(StringComparer.Ordinal)
        {
            // review_note and reason are read from the entity: their stored form is in another column (slice 63).
            ["candidates"] = spec => Table(spec, db.Candidates, Candidate.ProtectedFields, named: ("review_note", row => row.ReviewNote)),
            ["employees"] = spec => Table(spec, db.Employees, Employee.ProtectedFields),
            ["employee_sites"] = spec => Table(spec, db.EmployeeSites),
            ["contracts"] = spec => Table(spec, db.Contracts),
            ["contract_signatures"] = spec => Table(spec, db.ContractSignatures),
            ["hs_inductions"] = spec => Table(spec, db.HsInductions),
            ["candidate_hs_versions"] = spec => Table(spec, db.CandidateHsVersions),
            ["hs_acknowledgements"] = spec => Table(spec, db.HsAcknowledgements),
            ["sensitive_views"] = spec => Table(spec, db.SensitiveViews),
            ["audit_logs"] = spec => Table(spec, db.AuditLogs, named: ("reason", row => row.Reason)),
            ["sites"] = spec => Table(spec, db.Sites),
            ["documents"] = spec => Table(spec, db.Documents, derived: document => paths.GetValueOrDefault(document.Id)),
            ["document_types"] = spec => Table(spec, db.DocumentTypes),
            ["contract_templates"] = spec => Table(spec, db.ContractTemplates),
            ["contract_template_versions"] = spec => Table(spec, db.ContractTemplateVersions),
            ["hs_documents"] = spec => Table(spec, db.HsDocuments),
            ["hs_document_versions"] = spec => Table(spec, db.HsDocumentVersions),
            ["hs_links"] = spec => Table(spec, db.HsLinks),
            ["email_templates"] = spec => Table(spec, db.EmailTemplates),
            ["email_outbox"] = spec => Table(spec, db.EmailOutbox),
            ["data_exports"] = spec => Table(spec, db.DataExports),
        };
        return [.. ExportCatalogue.Tables.Select(spec => sources[spec.DbTable](spec))];
    }

    private ExportTable Table<T>(
        ExportTableSpec spec, IQueryable<T> set, IReadOnlyList<ProtectedField<T>>? encrypted = null, Func<T, object?>? derived = null,
        (string Column, Func<T, object?> Read)? named = null)
        where T : class
    {
        var entity = db.Model.FindEntityType(typeof(T))!;
        var readers = spec.Columns.Select(column => column == named?.Column ? named.Value.Read : Reader(entity, column, encrypted)).ToList();
        if (derived is not null)
        {
            readers.Add(derived);
        }

        var ordered = Ordered(set.AsNoTracking(), entity.FindPrimaryKey()!.Properties);
        return new ExportTable(spec, ct => RowsAsync(ordered, readers, ct));
    }

    private static Func<T, object?> Reader<T>(IEntityType entity, string column, IReadOnlyList<ProtectedField<T>>? encrypted)
        where T : class
    {
        if (encrypted?.SingleOrDefault(field => field.Column == column) is { } secret)
        {
            return row => Value(column, secret.Read(row));
        }

        var property = entity.GetProperties().SingleOrDefault(candidate => candidate.GetColumnName() == column && !candidate.IsShadowProperty())
            ?? throw new InvalidOperationException($"The export does not know how to read {entity.GetTableName()}.{column}.");
        var converter = property.GetValueConverter();
        var getter = property.GetGetter();
        return row =>
        {
            var value = getter.GetClrValue(row);
            return Value(column, value is null or Enum || converter is null ? value : converter.ConvertToProvider(value));
        };
    }

    private static object? Value(string column, object? value) =>
        value is string json && JsonColumns.Contains(column) ? new ExportJson(json) : value;

    private static IOrderedQueryable<T> Ordered<T>(IQueryable<T> rows, IReadOnlyList<IProperty> key)
    {
        var first = key[0].Name;
        var ordered = rows.OrderBy(row => EF.Property<object>(row!, first));
        foreach (var name in key.Skip(1).Select(property => property.Name))
        {
            ordered = ordered.ThenBy(row => EF.Property<object>(row!, name));
        }

        return ordered;
    }

    private static async IAsyncEnumerable<object?[]> RowsAsync<T>(
        IQueryable<T> rows, IReadOnlyList<Func<T, object?>> readers, [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(ct))
        {
            yield return [.. readers.Select(read => read(row))];
        }
    }
}

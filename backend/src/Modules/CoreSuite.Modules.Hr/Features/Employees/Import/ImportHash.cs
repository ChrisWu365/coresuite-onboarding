using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// The fingerprint of a preview: the file, the day, and what would happen to each row. The import builds its plan again and compares.
/// Not a secret: the server repeats every check itself. Every value is written with its length, so none can run into the next.
/// </summary>
internal static class ImportHash
{
    public static string Of(byte[] content, DateOnly today, IReadOnlyList<EmployeeImportRow> rows, IReadOnlyList<string?> siteKeys)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(SHA256.HashData(content));
            writer.Write(today.DayNumber);
            writer.Write(rows.Count);
            foreach (var (row, siteKey) in rows.Zip(siteKeys))
            {
                writer.Write(row.RowNumber);
                writer.Write((int)row.Outcome);
                writer.Write(row.ExistingEmployeeId?.ToString() ?? string.Empty);
                writer.Write(siteKey ?? string.Empty);
                writer.Write(row.Problems.Count);
                foreach (var problem in row.Problems)
                {
                    writer.Write(problem.Message);
                }
            }
        }

        return Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
    }
}

using CoreSuite.Modules.Hr.Documents;

namespace CoreSuite.UnitTests;

public class EmployeeDocumentTests
{
    [Fact]
    public void An_employee_document_belongs_to_the_employee_and_to_no_candidate()
    {
        var employeeId = Guid.NewGuid();

        var document = Document.ForEmployee(employeeId, DocumentTypeIds.Other, "scan.pdf", "application/pdf", 12, "key");

        Assert.Equal(employeeId, document.EmployeeId);
        Assert.Null(document.CandidateId);
        Assert.Equal(DocumentTypeIds.Other, document.DocumentTypeId);
        Assert.Equal("scan.pdf", document.OriginalFileName);
        Assert.Equal(12, document.SizeBytes);
        Assert.Equal("key", document.StorageKey);
    }

    [Fact]
    public void An_employee_document_needs_an_employee()
    {
        Assert.Throws<ArgumentException>(() => Document.ForEmployee(Guid.Empty, DocumentTypeIds.Other, "scan.pdf", "application/pdf", 12, "key"));
    }

    [Fact]
    public void Employees_accept_identity_qualification_and_other_documents_only()
    {
        Assert.Equal(
            [DocumentTypeIds.IdDocs, DocumentTypeIds.Qualifications, DocumentTypeIds.Other],
            DocumentTypeIds.AllowedForEmployees.Order());
    }
}

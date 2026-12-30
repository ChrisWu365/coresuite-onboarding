using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.DataExport;

public static partial class ExportCatalogue
{
    private static ExportTableSpec[] People() =>
    [
        Table("candidates", "People invited to onboard (id is used as candidate_id).",
            "id closing_outcome contract_template_version_id converted_employee_id created_at created_by full_name pay_rate position_title "
            + "require_review_before_contract review_note start_date status submitted_at token_expires_at updated_at updated_by withdrew_by withdrew_on "
            + "address bank_account date_of_birth email emergency_contact_name emergency_contact_phone emergency_contact_relationship health_declarations "
            + "ird_number kiwisaver_rate kiwisaver_status legal_first_name legal_last_name legal_middle_name phone tax_code unmet_condition "
            + "visa_expiry_date work_rights_status")
            with
            {
                LeftOut = new Dictionary<string, string>
                {
                    ["token_hash"] = LinkHash, ["email_fingerprint"] = Fingerprint, ["review_note_encrypted"] = EncryptedForm + "review_note",
                },
            },
        Table("employees", "Employees, current and former (id is used as employee_id; candidate_id points to candidates).",
            "id candidate_id created_at created_by end_date full_name lifecycle_status offboarding_date position_title previous_employee_id start_date "
            + "status_before_offboarding updated_at updated_by address bank_account date_of_birth email emergency_contact_name emergency_contact_phone "
            + "emergency_contact_relationship ird_number kiwisaver_rate kiwisaver_status offboarding_notes phone tax_code visa_expiry_date work_rights_status")
            with { LeftOut = new Dictionary<string, string> { ["email_fingerprint"] = Fingerprint } },
        Table("employee_sites", "Who is or was assigned to which site (employee_id, site_id).",
            "id created_at created_by employee_id end_date is_active role_at_site site_id start_date updated_at updated_by"),
        Table("contracts", "Employment agreements (unsigned_document_id and signed_document_id point to documents).",
            "id candidate_id created_at created_by employee_id expires_on sent_at signed_at signed_document_id status title unsigned_document_id updated_at updated_by"),
        Table("contract_signatures", "How an agreement was signed online (contract_id).",
            "id candidate_id consent_given contract_id created_at created_by ip_address method signed_at signed_document_id signed_sha256 typed_name "
            + "unsigned_sha256 updated_at updated_by user_agent"),
        Table("hs_inductions", "Signed health and safety acknowledgements of new starters (candidate_id, document_id).",
            "id candidate_id created_at created_by document_id ip_address method pdf_sha256 signed_at signed_at_nz typed_name updated_at updated_by user_agent"),
        Table("candidate_hs_versions", "Which H&S document version a candidate completed (candidate_id, hs_document_version_id).",
            "candidate_id hs_document_version_id completed_at completion quiz_attempts"),
        Table("hs_acknowledgements", "Which H&S document version an employee acknowledged (employee_id, hs_document_id).",
            "id acknowledged_at acknowledged_by_user_id assigned_at document_version employee_id hs_document_id status"),
        Table("sensitive_views", "Who was sent sensitive details of whom (viewer_id, candidate_id or employee_id).",
            "id candidate_id employee_id health item pay personal purpose viewed_at viewer_email viewer_id"),
    ];

    private static ExportTableSpec[] Company() =>
    [
        Table("audit_logs", "History of changes to candidates, employees and agreements (entity_id).",
            "id action actor entity_id entity_type from_status occurred_at reason to_status")
            with { LeftOut = new Dictionary<string, string> { ["reason_encrypted"] = EncryptedForm + "reason" } },
        Table("sites", "Work sites.", "id address created_at created_by is_active name updated_at updated_by"),
        Table("documents", "Every file, with its place in this ZIP file (path). candidate_id and employee_id name the person.",
            "id candidate_id content_type created_at created_by document_type_id employee_id original_file_name size_bytes updated_at updated_by")
            with
            {
                Derived = ["path"],
                LeftOut = new Dictionary<string, string> { ["storage_key"] = "where the server keeps the file; path says where it is here" },
            },
        Table("document_types", "The kinds of files (document_type_id of documents).", "id code name"),
        Table("contract_templates", "Agreement templates.", "id created_at created_by current_version is_active title updated_at updated_by"),
        Table("contract_template_versions", "Published versions of the templates (contract_template_id, document_id).",
            "id contract_template_id document_id published_at published_by version"),
        Table("hs_documents", "Health and safety documents.",
            "id created_at created_by current_document_id current_version description is_active is_mandatory title updated_at updated_by"),
        Table("hs_document_versions", "Published versions and quizzes of the H&S documents (hs_document_id, document_id).",
            "id document_id hs_document_id published_at quiz_questions source_format version"),
        Table("hs_links", "Private H&S links that were sent (employee_id); the links themselves are left out.", "employee_id created_at expires_at")
            with { LeftOut = new Dictionary<string, string> { ["token_hash"] = LinkHash } },
        Table("email_templates", "The wording of the emails.", "id body created_at created_by edited_at edited_by_email key subject updated_at updated_by"),
        Table("email_outbox", "Emails queued and sent by the system (employee_id or candidate_id).",
            "id attempts candidate_id created_at employee_id kind last_error next_attempt_at sent_at status"),
        Table("data_exports", "Exports of the company's data. This one reads as not finished, because the data is from its start; "
            + "one that was confirmed but never started reads as Prepared.",
            "id ended_at file_count missing_file_count requested_at requested_by requested_by_email size_bytes started_at status"),
    ];
}

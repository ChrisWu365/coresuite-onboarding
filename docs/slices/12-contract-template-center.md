# Slice 12: Contract Template Center

## Goal
Admins manage employment agreement templates as Word files with immutable versions, strict merge-tag validation and a dry-run preview (PRD §7, spec §2.A-B). Fills the greyed-out **Contracts** menu item.

## Scope
- `contract_templates` and `contract_template_versions`: uploading a `.docx` creates a new version, which becomes the latest; published versions are never changed.
- Upload validation: every `{{tag}}` is read (also when Word split it across text runs); an unknown tag is rejected naming it; missing mandatory tags (`{{legal_full_name}}`, `{{hourly_rate}}`, `{{job_role}}`) are rejected.
- Dry-run preview: the version merged with sample data and converted to PDF.
- Infrastructure: Gotenberg sidecar container (`mem_limit` 512m) behind `IPdfConverter`; `DocumentFormat.OpenXml` for merge; `.docx` upload rules (signature check, unpacked-size limit).

## Out of scope
Using templates for real candidates (slice 13); H&S templates (slice 15); a template editor in the browser; deleting versions.

## Acceptance Criteria

Status: **DRAFT** (drafted when the slice starts, confirmed at Human Gate 1a).

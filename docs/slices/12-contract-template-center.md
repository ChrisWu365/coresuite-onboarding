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

Status: **CONFIRMED** (human, Human Gate 1a, 2026-12-07).

Gate 1a decisions: several named templates, each with its own version history; preview a chosen file first (nothing stored), then publish it as a separate action (no draft versions); versions are whole numbers (v1, v2, ...); the merge-tag whitelist below (Slice 13's invite asks for a start date).

All endpoints are admin-only. "Valid template" means a `.docx` that passes AC-12.4 to AC-12.8.

- **AC-12.1 Create a template.** Given an admin, when they upload a valid `.docx` with a title (required, trimmed, at most 200 characters, unique ignoring case), then a contract template is created with version 1 as its latest version, the original `.docx` is stored, an audit row is written, and the response is 201 with the template. A duplicate title is 409 on `title`.
- **AC-12.2 Publish a new version.** Given an active template whose latest version is n, when the admin uploads a valid `.docx`, then version n + 1 is created and becomes the latest; versions 1..n stay unchanged (same file, same number, same upload time) and are no longer latest; an audit row names the version.
- **AC-12.3 Versions are immutable.** Given any published version, then no endpoint changes or deletes it or its file; the only write is adding a new version.
- **AC-12.4 Unknown tags are rejected.** Given a `.docx` containing a `{{...}}` tag that is not on the whitelist (e.g. `{{legal_ful_name}}`), when it is uploaded (create, new version or preview), then the response is 400 on `file` naming every unknown tag exactly as written, and nothing is stored.
- **AC-12.5 Tags split by Word are read.** Given a tag that Word split across several text runs (formatting change, spell-check or revision markup inside the braces), in the body, a table, a header or a footer, then it is recognised as the whole tag for validation and merge.
- **AC-12.6 Mandatory tags.** Given a `.docx` that lacks any of `{{legal_full_name}}`, `{{hourly_rate}}`, `{{job_role}}`, when it is uploaded, then the response is 400 on `file` naming each missing tag, and nothing is stored.
- **AC-12.7 Malformed tags.** Given a `.docx` with an unclosed `{{`, a stray `}}`, or an empty `{{}}`, when it is uploaded, then the response is 400 on `file` saying so, and nothing is stored.
- **AC-12.8 File rules.** Given an upload that is not a Word document (wrong extension or content type, no ZIP signature, a macro-enabled or encrypted file, a corrupt package), larger than 10 MB, or that links to external content other than hyperlinks (linked images, attached templates, OLE links), or whose unpacked size or entry count exceeds the limits (zip-bomb guard), then the response is 400 on `file`, and nothing is stored.
- **AC-12.9 Dry-run preview.** Given a valid template file, when the admin requests a preview, then the response is a PDF of the file merged with fixed sample data (e.g. `Jane Sample Doe`, `$23.50`, `7 December 2026`); nothing is stored and no audit row is written. Rates render as `$0.00`, dates as `d MMMM yyyy` (NZ).
- **AC-12.10 Converter unavailable.** Given the PDF converter is down or times out, when a preview is requested, then the response is 502 with a friendly message, and nothing is stored. Create and new-version uploads do not need the converter.
- **AC-12.11 Template list.** Given the admin opens **Contracts** in the sidebar (now enabled), then they see every template with title, latest version, its publish date and active state, newest change first; with none, an empty state with an upload action. Loading and error (Retry) states are shown.
- **AC-12.12 Template detail.** Given a template, when the admin opens it, then they see its versions newest first, each with number, file name, publish time and publisher, and can download each version's original `.docx`.
- **AC-12.13 Deactivate / reactivate.** Given an active template, when the admin deactivates it, then it accepts no new version (409) and is marked inactive (Slice 13 offers only active templates); reactivating restores both. Both write an audit row.
- **AC-12.14 Concurrent uploads.** Given two new-version uploads to the same template at the same time, then they get consecutive distinct numbers (the template row is locked; a unique index on template + number backs it).
- **AC-12.15 Access control.** Given an anonymous caller, every endpoint returns 401; given a signed-in non-admin, 403.
- **AC-12.16 Not found.** Given an unknown template id (detail, new version, activation, download), then the response is 404.
- **AC-12.17 Converter footprint.** Given the Compose stack, then the converter runs as a sidecar with `mem_limit` 512m, on an internal Compose network with no outbound access, reachable only by the api, and the api reaches it through `IPdfConverter`.

Merge-tag whitelist: `legal_full_name`, `preferred_name`, `residential_address`, `job_role`, `hourly_rate`, `start_date`, `ird_number`, `agreement_date`. Tags are lower-case; spaces inside the braces are ignored (`{{ job_role }}`).

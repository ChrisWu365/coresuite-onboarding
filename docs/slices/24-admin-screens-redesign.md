# Slice 24: Compliance, email and sites redesign

## Goal
The remaining admin screens follow the design system: the compliance libraries show which version is active and what to do next, the email outbox makes failed emails obvious and easy to retry, the template editor is comfortable to write in, and sites show who works where (prototypes in `docs/design/prototype/`; PRD §11).

## Scope
- Contract templates: list (`ContractTemplates.dc.html`), detail with versions (`ContractTemplateDetail.dc.html`), preview dialog, upload sheet, sample download.
- H&S documents: list (`HsDocuments.dc.html`), detail with version history and quiz (`HsDocumentDetail.dc.html`), upload and publish-version as one sheet with the quiz editor (`HsUpload.dc.html`), the assign dialog with its result (`HsAssign.dc.html`), sample download.
- Email outbox (`EmailOutbox.dc.html`): status tabs, failed emails highlighted with their last error, retry and retry-all, the existing server-side pagination kept.
- Email templates: list (`EmailTemplates.dc.html`) and edit page with placeholder chips and preview (`EmailTemplateEdit.dc.html`).
- Sites: list (`Sites.dc.html`), detail with assignments (`SiteDetail.dc.html`), add / edit sheet, deactivate dialog.
- Built on the slice 21 components; every existing action and validation keeps its behaviour.

## Out of scope
API, schema or workflow changes; template wording; new email kinds; pagination for any other list.

## Acceptance Criteria

Status: **DRAFT**. Drafted at this slice's Phase 1 (Gate 1a).

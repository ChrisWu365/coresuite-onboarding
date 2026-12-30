# UI design: prototypes and design system

This folder holds the approved UI redesign (PRD §11). Implementation slices read it as the visual specification; it is not application code.

- **Approved** by the human, 2026-12-13: Design system, Employees list, Employee detail, Dashboard. **Waiting for review**: every other screen (added 2026-12-13), including the Edit profile, New candidate, Result after action, H&S upload and H&S assign boards and the file field.
- **Live canvas** (owner only): https://claude.ai/artifact/Lqamz9k4LieCbtFebVqvgj. The files here are the source of truth; the canvas is a viewer.
- All names, emails and figures in the prototypes are made up.

## Files

| File | Screen | Slice |
|---|---|---|
| `prototype/DesignSystem.dc.html` | Tokens and shared components | 21 |
| `prototype/Forms.dc.html` | Sheet and dialog patterns | 21 |
| `prototype/EditProfile.dc.html` | Edit profile sheet, in sections (State tweak: editing, field errors, saving) | 22 |
| `prototype/NewCandidate.dc.html` | New candidate sheet and the link it issues (State tweak) | 22 |
| `prototype/ActionResult.dc.html` | Dialogs that turn into their result (regenerate link, approve) | 21 |
| `prototype/Main.dc.html` | Employees list (the canvas's entry board) | 22 |
| `prototype/EmployeeDetail.dc.html` | Employee detail | 22 |
| `prototype/Candidates.dc.html` | Candidates list | 22 |
| `prototype/CandidateDetail.dc.html` | Candidate detail | 22 |
| `prototype/Dashboard.dc.html` | Dashboard | 23 |
| `prototype/ContractTemplates.dc.html`, `ContractTemplateDetail.dc.html` | Contract templates | 24 |
| `prototype/HsDocuments.dc.html`, `HsDocumentDetail.dc.html` | H&S documents | 24 |
| `prototype/HsUpload.dc.html` | Upload H&S document and Publish new version, with the quiz editor (State tweak) | 24 |
| `prototype/HsAssign.dc.html` | Assign H&S document, before and after | 24 |
| `prototype/EmailOutbox.dc.html` | Email outbox | 24 |
| `prototype/EmailTemplates.dc.html`, `EmailTemplateEdit.dc.html` | Email templates | 24 |
| `prototype/Sites.dc.html`, `SiteDetail.dc.html` | Sites | 24 |
| `prototype/PortalWizard.dc.html`, `PortalAgreement.dc.html`, `PortalInduction.dc.html`, `PortalStates.dc.html` | Candidate portal (390 px phone boards; states at 720 px) | 25 |
| `prototype/HsPortal.dc.html` | H&S portal | 25 |
| `prototype/CompanyAccess.dc.html` | Company switcher, past-due banner, company without access, user without a company (State tweak) | 37 |
| `prototype/RolesAccess.dc.html` | What each role sees: candidate, candidate to activate, edit employee, dashboard, page without access, role changed while working (role and screen buttons, State tweak) | 31, 40 |
| `prototype/SensitiveViews.dc.html` | Who viewed sensitive details: Show loads and logs, forms that load values, downloads, the owner's list, dashboard visa task (role and screen buttons, State tweak) | 41 |
| `prototype/AccountSignIn.dc.html` | Sign-in pages: sign in, two-factor code and recovery code, forced set-up, recovery codes shown once, forgot and reset password, too many attempts (State tweak, click-through, two prototype switches) | 32 |
| `prototype/AccountSecurity.dc.html` | Signed-in account security page: change password, move two-factor to a new phone, make new recovery codes (State tweak, click-through) | 32 |
| `prototype/Members.dc.html` | Members page with invite, change role, remove, revoke, resend and leave dialogs, and the access-lost and no-company pages (State tweak, click-through, prototype strip for role, owners and a failing attempt) | 33 |
| `prototype/Roles.dc.html` | Roles page: system and custom roles, the sheet to create, edit or view one, and the delete dialog, with every error state (State tweak, click-through) | 35 |
| `prototype/AccountInvitation.dc.html` | Invitation page under `/account`: new account, existing account signed out or in, wrong account, not valid, expired, withdrawn, used, company unavailable (State tweak, click-through) | 33 |
| `prototype/Platform.dc.html` | Platform administration: companies list, new company sheet, company page with rename, status, expiry and owner invitation dialogs, access refused (State tweak, click-through) | 34 |
| `prototype/PlatformRecovery.dc.html` | Platform company page with recovery: invite a replacement owner (with reason, pending, expired, errors), member list with two-factor reset, reply-to address (State tweak, click-through, prototype strip for the next attempt) | 42 |
| `prototype/CompanyName.dc.html` | Company name in the email as received (sender, Reply-To, sign-off), at the top of the candidate and H&S portals, and in the template editor placeholders (State tweak, strip for reply-to, layout and link) | 42 |
| `prototype/Workspaces.dc.html` | The three areas and the ways between them: company workspace, platform console, candidate portal; workspace menu, account menu, pages without a company, sign-in return, old links (State tweak, click-through, prototype strip with the address, companies and platform right) | 45 |
| `prototype/Corrections.dc.html` | Close candidate, close after signing with one of three outcomes, correct an invited candidate, request changes by email, the three email results, cancel an offboarding or change its last day, the dashboard task, the email as received and the link of a closed candidate (State tweak, click-through, prototype strip for screen, status, access and a failing save) | 46, 49 |
| `prototype/Navigation.dc.html` | The new menu, dashboard tasks and tiles that open exactly the people they count, candidate tabs, row clicks, browser tab titles, confirmations for deactivating and for the H&S link (State tweak, click-through, prototype strip with the address, Browser Back, access and the next change) | 47 |
| `prototype/Setup.dc.html` | Set-up checklist, H&S warning on an invitation, message after an activation, "Discard changes?", declaration without documents (State tweak, click-through, prototype strip for member, loading, sign-out, reload and session end) | 48 |
| `prototype/Import.dc.html` | Import employees from a spreadsheet: choose a file, preview with problems per row, result has changed, connection lost, server busy, result, employee list, dashboard task and imported employee (State tweak, click-through, prototype strip for access, the next file and the next import) | 54 |
| `prototype/PagedLists.dc.html` | Employees and candidates in pages: search, order, site filter and counts together, whole email address, page past the end, loading, failed and empty states (State tweak, prototype strip with the address and the next load) | 52 |
| `prototype/ExpiryWarnings.dc.html` | Visa and right-to-work tasks, their lists, the employee's right to work, its dialog with every state, and the import result (State tweak, click-through, prototype strip for access, loading and the next save) | 56 |
| `prototype/BulkActions.dc.html` | Select rows, a page or a whole list of employees, then assign a site, assign H&S documents or email H&S links: form, check, result and every failure (State tweak, click-through, prototype strip for access and the next request) | 53 |
| `prototype/DataExport.dc.html` | Export data: what the file holds, the code dialog with every refusal, the running download and how it can end, the list of exports (State tweak, click-through, prototype strip for the next attempt) | 51 |
| `prototype/CompanyDeletion.dc.html` | Deleting a company: the dialog with every refusal, the waiting period and its cancellation, the list of deleted companies, what owners and members of a leaving company see (State tweak, click-through, prototype strip for the next attempt) | 60 |
| `prototype/SiteSupervisors.dc.html` | A member limited to sites: the Members page, the limit dialog and the invitation for an owner; dashboard, employee list, a person, no sites yet and a person of another site for the supervisor (State tweak, click-through) | 55 |
| `prototype/GlobalSearch.dc.html` | The search box: button, empty, results, more than 5, email rule, loading, slow, failed, no match, limited member, role without an area, access changed, unsaved form, list that took over the text (State tweak, click-through, prototype strip for the member and the next search) | 59 |
| `prototype/BulkActivation.dc.html` | Select candidates who are ready and activate them: selection on every tab, the check with reasons, progress, result, partly refused, stopped by hand, lost connection, permission taken away, nobody left (State tweak, click-through, prototype strip for the member and the next run) | 62 |
| `prototype/canvas.json` | Board layout of the canvas, in twenty-one pages (one per slice area) | n/a |
| `generator/build.mjs` | Tokens and component helpers every prototype is built from | n/a |
| `generator/pages.mjs` | Design system, employees and dashboard screens with their mock data | n/a |
| `generator/screens-*.mjs` | The other screens, by slice | n/a |

The `.dc.html` files need the canvas runtime (`support.js`) to render. To use them as a reference, read the markup: every style is inline, so colours, sizes and spacing can be read directly. To change a prototype, edit the generator and run `node docs/design/generator/all.mjs docs/design/prototype` from the repo root. It rewrites every prototype deterministically.

## Design direction

Calm, professional B2B SaaS for a small labour-hire business (10 to 200 workers, PRD §17) used daily by HR admins: an operational tool, not an analytics product. Hierarchy comes from weight, contrast and position together, not from size alone. Warm-neutral page, white content cards, one accent, status colours used only for status.

## Tokens

| Token | Value | Use |
|---|---|---|
| Background | `#F6F5F2` | App canvas and sidebar |
| Surface | `#FFFFFF` | Cards, tables, inputs |
| Subtle | `#FAFAF8` | Table header, row hover |
| Hover | `#EDEBE6` | Navigation hover |
| Border | `#E6E4DF` | Cards and dividers (inner dividers `#F1F0EC`) |
| Border strong | `#D4D1CA` | Inputs, secondary buttons |
| Text | `#1C2433` | Titles and field values (15.6:1 on white) |
| Text secondary | `#4A5361` | Body text (7.8:1) |
| Text muted | `#5E6673` | Labels and metadata (5.3:1 on white, 5.3:1 on Background) |
| Accent | `#4338CA` / hover `#3730A3` | Primary buttons, links, active navigation icon, focus ring (7.9:1) |
| Accent soft | `#EEF2FF` | Avatars, selection |
| Success | text `#15803D`, bg `#F0FDF4`, border `#BBF7D0` | Active, signed, acknowledged |
| Warning | text `#B45309`, bg `#FFFBEB`, border `#FDE68A` | Pending, waiting, onboarding, offboarding |
| Danger | text `#B91C1C`, bg `#FEF2F2`, border `#FECACA` | Overdue, failed, expired, errors |
| Info | text `#1D4ED8`, bg `#EFF6FF`, border `#BFDBFE` | Ready, sent |
| Neutral | text `#4A5361`, bg `#F1F0EC`, border `#E6E4DF` | Ended, inactive, superseded |

Status colour always comes with a text label; colour alone never carries meaning.

| Text style (Inter) | Size / line height · weight | Colour |
|---|---|---|
| Page title | 22 / 28 · 600 | Text |
| Section heading | 15 / 22 · 600 | Text |
| Field value | 14 / 20 · 500 | Text |
| Body | 14 / 20 · 400 | Text secondary |
| Field label, metadata | 12 / 16 · 400 (13 px beside values) | Text muted |
| Table header | 12 / 16 · 500 | Text muted |
| Stat number | 28 / 32 · 600, tabular figures | Text |

Spacing on a 4 px grid (4, 8, 12, 16, 20, 24, 32). Page padding 24 px top, 32 px sides, content max width 1240 px. Card padding 16 × 20 px with a 52 px header. Radius: controls 6 px, cards 10 px, badges fully round. Borders 1 px; no shadows on cards, a shadow only on overlays (menus, dialogs, tooltips). Table rows about 44 px, navigation items 36 px, buttons 36 px (32 px small).

## Components

| Component | Rule |
|---|---|
| App shell | Sidebar on the Background colour, grouped navigation, active item as a white pill with the accent icon, user and sign-out at the bottom; collapses to a 64 px icon rail with tooltips. No separate top bar: the breadcrumb sits above the page title. |
| Page header | Optional breadcrumb, page title, optional count or status, actions on the right. |
| Button | Primary (accent, one per page area), secondary (outlined), ghost (row actions), danger (outlined red; destructive actions confirm in a dialog). |
| Status badge | One component maps every domain status to a tone; feature code never chooses colours. |
| Card | White, bordered, fixed 52 px header with title and right-aligned actions. |
| Field | Label above value (summary grids) or label beside value (side panels). Values outweigh labels. |
| Table | Plain table, header on Subtle, first column is the row name, row actions as ghost buttons on the right. |
| Tabs | Text tabs with counts, accent underline on the active tab. |
| Alert | Info, warning or danger with icon, title, text and an optional action. |
| Empty state | Icon, title, one sentence, optional action. |
| File field | A dashed drop zone (a `<label>` around a visually hidden file input: the whole zone opens the picker and accepts a dropped file) naming the accepted types and size. A chosen file shows as a row with its name, size, Replace and Remove; an error turns the border red with the message below. Used by every upload form. |
| Sheet | Create and edit forms, from the right. Title and one-line description, body, footer with Cancel and the primary action. Optional fields say "(optional)" in the label; required ones carry no marker. More than six fields: grouped into titled sections. Cannot close while saving; the buttons disable and a status line says what is running. Server field errors show under their fields, other errors in an alert at the top of the body. |
| Dialog | One decision, centred. Destructive actions use the danger button and name what will happen ("Deactivate and end assignments"). |
| Result after action | When an action issues something shown only once (a submission link), the sheet or dialog stays open and becomes its result, with Done as the only button. |

### Every form and dialog, by pattern

No form gets a bespoke layout: each is built from one of the patterns above. The board named is the example to follow.

| Form or dialog (component in `src/features/hr`) | Pattern | Example board |
|---|---|---|
| Edit profile (`employees/employee-form-sheet`) | Sheet with sections | `EditProfile` |
| New candidate, Candidate created (`candidates/candidate-form-sheet`) | Sheet with sections, then result | `NewCandidate` |
| New site, Edit site (`sites/site-form-sheet`) | Sheet | `Forms` |
| Upload template, Upload new version (`contract-templates/upload-template-sheet`) | Sheet with the file field | `Forms`, file field on `DesignSystem` |
| Email template edit (`email-templates/email-template-form`) | Page, not a sheet: editor beside preview | `EmailTemplateEdit` |
| Approve & Generate Contract, Agreement generated (`candidates/approve-dialog`) | Dialog, then result | `ActionResult` |
| Regenerate link, New submission link (`candidates/regenerate-link-dialog`) | Dialog, then result | `ActionResult` |
| Copy a new link (`hs-documents/hs-link-panel`) | Dialog, then result | `ActionResult` |
| Request changes, Close candidate before signing (`candidates/reason-dialog`) | Dialog with one text field | `Forms` |
| Close candidate after signing (`candidates/close-signed-dialog`) | Dialog with a choice that shows its own fields | `Corrections` |
| Activate worker and other confirmations (`shared/confirm-dialog`) | Dialog | `Forms` |
| Assign to a site (`assignments/assign-site-dialog`) | Dialog with fields | `Forms` |
| End assignment (`assignments/end-assignment-dialog`) | Dialog with one field | `Forms` |
| Send contract, Upload contract, Upload signed contract (`contracts/*-dialog`) | Dialog with fields; uploads use the file field | `Forms`, file field on `DesignSystem` |
| Cancel contract (`contracts/cancel-contract-dialog`) | Danger dialog | `Forms` |
| Start offboarding (`employees/start-offboarding-dialog`) | Dialog with fields | `Forms` |
| Complete offboarding (`employees/complete-offboarding-dialog`) | Danger dialog (today a primary button: changed by the redesign, it cannot be undone) | `Forms` |
| Upload H&S document, Publish new version (`hs-documents/upload-hs-document-dialog`, `publish-version-dialog`) | Sheet with sections and the quiz editor (today a dialog: becomes a sheet, the longest form in the app) | `HsUpload` |
| Assign H&S document (`hs-documents/assign-hs-document-dialog`) | Dialog with a choice and an employee checklist, then result | `HsAssign` |
| Import employees (`employee-import/import-page`) | Page with three steps, not a sheet: the preview is a wide table | `Import` |
| Edit right to work (`employees/right-to-work-dialog`) | Dialog with two fields; the stored date loads first | `ExpiryWarnings` |
| Retry all failed emails (`email-outbox/retry-all-failed-dialog`) | Dialog | `Forms` |
| Deactivate site (`sites/deactivate-site-dialog`) | Danger dialog (today a primary button: changed by the redesign, it ends assignments) | `Forms` |
| Contract template preview (`contract-templates/contract-template-preview-dialog`) | Wide dialog showing the document, Close only | `Forms` |

## Screen decisions

- **Employees list**: status tabs with counts (Current, Active, Onboarding, Offboarding, Inactive), search, site filter and order in the same bar. Pages of 50 with Previous / Next; the server searches, filters, counts and orders (slice 52, PRD §17; replaces "one page with every worker", human, 2026-12-13). Candidates work the same way (`PagedLists`).
- **Employee detail**: no tabs. Header with identity, status, phone, email and sites, and the actions; a warning alert when something is outstanding; operational records (assignments, contracts, H&S, documents) in the main column; personal, emergency, payroll and history in the side column, history showing the latest three with "Show all".
- **Candidates**: status tabs as today plus a "Next step" column derived from the status (admin work in the accent colour). Candidate detail: header with the actions allowed in the current status and a seven-step progress bar; follow-up health answers highlighted; signature and induction evidence only once they exist (the board has a State tweak).
- **Email outbox**: keeps its existing server-side pagination; failed emails get an alert and their last error under the status.
- **Public portals**: phone first, 48 px full-width buttons, one card per step, a "Secure link" header instead of the admin shell.
- **Company access** (slice 37): the switcher sits under the brand row and only exists for a user with several companies; companies without access stay in the list, marked "No access". A company without access replaces the whole shell, because no page of it would load. The portals show only "This page is not available right now. Please contact your employer." (`PortalStates`).
- **Dashboard**: an operational workspace. Workforce counts, then two task lists (onboarding; contracts and compliance) with overdue items first, then site allocation and recent activity. No trend charts.

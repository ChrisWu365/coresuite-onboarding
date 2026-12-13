# Slice 25: Public candidate and H&S portals redesign

## Goal
Candidates complete onboarding and H&S induction confidently on a phone: the public portals use the design system, mobile first, and look as trustworthy as the admin side (prototypes in `docs/design/prototype/`; PRD §11).

## Scope
- Candidate portal (`/apply/$token`; `PortalWizard.dc.html`, `PortalAgreement.dc.html`, `PortalInduction.dc.html`, `PortalStates.dc.html`): wizard steps and step indicator, document uploads, agreement viewer and signature, induction document and quiz, summary, and the expired / locked / too-many-attempts / finished states.
- H&S portal (`/hs/$token`; `HsPortal.dc.html`): document list, acknowledgement and its states.
- Built on the slice 21 tokens and components, without the admin shell; `src/features/hr/portal` and `src/features/hr/hs-portal` then follow AC-21.1's colour rule too.

## Out of scope
API, schema or flow changes; new steps or fields; languages other than English.

## Acceptance Criteria

Status: **CONFIRMED** (human, Gate 1a, 2026-12-13: header as prototype with "CoreSuite" and "Secure link"; "Add a document" reveals the existing upload form; intro keeps the labelled Preferred name / Job role rows (only HR's name exists before step 1) and adds the progress footer; H&S link states keep their wording).

Frontend only: no API, schema or permission change. Every existing action, validation, error message, rate-limit message, loading / error state, step order and the `role` / accessible name each test relies on is kept unless an AC below changes it. Prototypes: `docs/design/prototype/Portal*.dc.html`, `HsPortal.dc.html`.

**Frame (both portals)**
- AC-25.1 Given any `/apply/$token` or `/hs/$token` page, then it shows a 56 px white header with the product mark, "CoreSuite" and a lock icon with "Secure link" on the right, above a single column (max 640 px, 16 px padding) on the Background colour; no admin sidebar, navigation or sign-in.
- AC-25.2 Every step and state sits in its own white portal card (bordered, 12 px radius, 20 × 16 px padding, no shadow); page titles use the page-title style, card titles the section-heading style. Primary and secondary actions in the portals are full-width 48 px buttons (a new `lg` size of the shared `Button`), stacked, primary above secondary, except where an AC fixes a read-first order (AC-25.7 "Add a document" above "Submit my details"; AC-25.13 "Download PDF" above "I have read and acknowledge"; amended by the human at Gate 2, 2026-12-13).

**Candidate wizard**
- AC-25.3 Given an open link, then the intro card shows "Complete your details", the labelled rows "Preferred name" and "Job role" (as today: only HR's name for the candidate exists before step 1 asks for the legal name), "This link expires <date>." and the step indicator "Step N of 5: <label>" with five bars (done in the success colour, current in the accent, the rest in the border colour; the screen-reader text per bar and `aria-current="step"` are kept). A "HR asked for changes" note shows as a warning alert. Below the step card: "Your progress is saved at every step."
- AC-25.4 Each step is one card with its title, its fields (the shared `Field` / `NativeSelect` / input parts; hints and errors as today) and Next (primary) above Back (secondary); Next reads "Saving…" while saving, as today. The identity step groups the emergency contact under its own sub-heading.
- AC-25.5 The right-to-work proof uses the shared file field (`FileInput`) with the label "Proof of right to work" and the hint naming the accepted documents, types and 10 MB; an already uploaded proof shows "Uploaded: <file>. Choose another file to replace it." in the success colour with a tick. Validation and messages are unchanged.
- AC-25.6 Each health question is a bordered group with the question as its legend and Yes / No as two side-by-side 44 px option tiles (the whole tile selects); the details field and its required / optional rule are unchanged.
- AC-25.7 The review step shows the saved answers as label / value rows grouped by step, then a Documents group listing each uploaded file with its type (no table), and "Add a document" (secondary) that reveals the existing type choice and file field to upload another; "Submit my details" (primary) above Back. A submit error stays an alert with "Go to <step>".

**Agreement and induction**
- AC-25.8 The agreement page has two cards: "Your employment agreement" (intro text, label / value rows for Agreement, Job role, Pay rate, Start date, Generated; the in-page viewer; "Download unsigned draft" as a secondary button) and "Sign the agreement" (consent checkbox, Draw / Type as a two-option segmented control, the pad with "Sign with your finger or mouse" and Clear, or the typed-name field with its hint; "Sign Agreement" primary). Signing rules and messages are unchanged.
- AC-25.9 The induction page shows "Step 3" and "Health & Safety induction" as the page heading (outside a card), a success banner "Your agreement is signed" with its download (and the email-failed note when `emailSent` is false), the instruction text, one card per document (title with version; a "Completed" success badge and only its download once completed; otherwise viewer, download and quiz with each option a 44 px tile), and a "Declaration" card that, until every document is completed, shows a lock icon with "Complete every document above to unlock the declaration."
- AC-25.10 Quiz results, attempts, retry and every induction error message are unchanged.

**Link states**
- AC-25.11 Expired, not valid, submitted, onboarding complete, closed and something-went-wrong each show as one portal card with a 44 px round tone icon (expired = warning, not valid / went wrong = danger, submitted / complete = success, closed = neutral), the title, the text and the action as today ("Send me a new link", "Try again", the signed-document downloads). The H&S portal's expired / not valid / no longer active states use the same card with their current wording.
- AC-25.12 A finished candidate's read-only summary (not in the prototypes) uses the same frame: a header card with title, status line, name, role and submitted date, the signed-document banner when present, then one card per group with label / value rows; masking, the read-only note and the absence of any form control are unchanged.

**H&S portal**
- AC-25.13 Given an H&S link, then the page heading "Hello <first name>", "Please read each document and acknowledge it." and the expiry line sit above the list (outside a card); each document is a card with "<title> v<N>", its status through `StatusBadge` (Pending / Acknowledged), the description when present, "Assigned <date>" (and "· Acknowledged <date>"), "Download PDF" (secondary) and, while pending, "I have read and acknowledge" (primary). "This document has been updated. The list has been refreshed." is a warning alert. The empty list keeps its text.

**Conventions**
- AC-25.14 `src/features/hr/portal`, `src/features/hr/hs-portal` and `shared/portal-states.tsx` follow AC-21.1: the `PORTALS` exemption is removed from `frontend/eslint.config.js` (palette classes and raw file inputs fail lint there too) and `shared/text-field.tsx` `selectClass` is no longer used by the portals. The extra checks of `admin-screens-conventions.test.ts` that ESLint does not cover (hand-written status badges) are extended to the two portal folders.
- AC-25.15 The portals stay usable at 360 px and keyboard-operable (visible focus ring, tiles reachable as radio inputs, segmented control as a tab list); no new dependency; the lazily loaded PDF chunk stays lazy.

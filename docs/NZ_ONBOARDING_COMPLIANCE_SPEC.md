# NZ Labour-Hire Candidate Onboarding & Compliance Specification
**Domain Context:** New Zealand Labour-Hire Agency (Food Manufacturing / Warehouse Pickers & Packers)
**Regulatory Baseline:** NZ Employment Relations Act 2000 (ERA), Contract and Commercial Law Act 2017 Part 4 (CCLA E-Signatures), Health and Safety at Work Act 2015 (HSWA), Privacy Act 2020, and IRD Payroll Rules.

---

## 1. Core Architectural Principles
1. **Single Magic-Link Entry + Multi-Stage Wizard:** Do NOT send multiple raw attachments in an initial email. Send ONE email (and optional SMS) containing a time-limited, tokenized Magic Link (`https://{domain}/onboard?token={token}`).
2. **Mobile-First Frictionless UX:** Casual food factory workers complete onboarding on mobile devices. Data entered in Step 1 auto-populates the legal contract in Step 2 without redundant typing.
3. **Immutable Template Versioning:** Contracts (`.docx`) and H&S Policies (`.pdf`/`.docx`) are managed in an admin Template Center with strict version locking per invite.
4. **Legally Defensible E-Signature (CCLA 2017):** Self-hosted e-signatures must capture explicit consent, full audit trail metadata, SHA-256 document integrity hashes, and automatically email a signed copy to the worker.

---

## 2. Document Template & Version Management (Admin Portal)
Create/update the **Document Templates** module (`Contracts` and `Health & Safety`):

### A. Immutable Versioning Rules
* Templates are grouped by `template_id` with child `document_template_versions` (`v1.0`, `v1.1`, etc.).
* **Never overwrite** a version once published. Uploading a new file creates a new version, marks it `is_latest = true`, and archives previous versions (`is_latest = false`).
* When a recruiter sends an invite, the candidate's onboarding record **must snapshot/lock** the specific `contract_template_version_id` and `hs_template_version_id`. Future template updates must NOT alter in-flight candidates.

### B. Word (`.docx`) Contract Upload & Placeholder Validation
* Admins upload `.docx` templates containing merge tags (e.g., `{{legal_full_name}}`, `{{preferred_name}}`, `{{residential_address}}`, `{{job_role}}`, `{{hourly_rate}}`, `{{start_date}}`, `{{ird_number}}`).
* **Strict Upload Validation:**
  1. Parse all `{{...}}` tags inside the uploaded `.docx`.
  2. **Reject upload** if any unknown/typo tag exists (not in the system whitelist) and display the exact invalid tag name.
  3. **Reject/Warn** if mandatory legal tags (`{{legal_full_name}}`, `{{hourly_rate}}`, `{{job_role}}`) are missing.
  4. Provide a **Dry-Run Preview** rendering a sample PDF with dummy data before publishing.

### C. Health & Safety Policy & Quiz Binding
* Admins upload H&S documents (`.pdf` or `.docx` converted to PDF) and configure 3–5 multiple-choice questions (`quiz_questions` JSONB) tied to that specific H&S version.

---

## 3. End-to-End Onboarding Workflow & State Machine

### Onboarding Status Enum
`DRAFT` -> `INVITED` -> `DETAILS_SUBMITTED` -> [`PENDING_REVIEW` (optional)] -> `CONTRACT_READY` -> `CONTRACT_SIGNED` -> `HS_COMPLETED` -> `READY_FOR_ACTIVATION` -> `ACTIVE` (plus `EXPIRED` / `REJECTED`).

### Step-by-Step Flow

#### Phase 1: Recruiter Invite (Admin UI)
1. Recruiter inputs: `preferred_name`, `email`, `mobile_phone` (optional), `job_role`, `pay_rate` (NZD/hr), `require_review_before_contract` (boolean toggle, default `false`), `contract_template_version_id` (defaults to latest active), and `hs_template_version_id` (defaults to latest active).
2. System generates a cryptographically secure `onboarding_token` (`expires_at = NOW() + 7 days`), sets status to `INVITED`, and dispatches the Magic Link email.

#### Phase 2: Magic Link Lifecycle & Security (Privacy Act 2020)
* **Expired Token (`NOW() > expires_at`):** Render a friendly *"Link Expired for Your Security"* page with a self-service **"Resend New Link"** button that generates a fresh token, resets the 7-day timer, and re-emails the candidate without recruiter intervention.
* **Completed Onboarding (`READY_FOR_ACTIVATION` or `ACTIVE`):** Lock editing; render a read-only summary view allowing the worker to download their signed documents.

#### Phase 3: Candidate Portal - Step 1 (Personal, Right to Work, NZ Payroll & Hygiene)
1. **Identity & Address:** `legal_first_name`, `legal_middle_name`, `legal_last_name`, `date_of_birth`, `residential_address`, `emergency_contact` (name, relationship, phone).
2. **Right to Work (NZ Immigration):** Citizenship/Visa status (`NZ_CITIZEN`, `AU_CITIZEN`, `NZ_RESIDENT`, `WORK_VISA`, `STUDENT_VISA`) + file upload (Passport/NZ Driver Licence/Visa grant letter).
3. **NZ Tax & Banking:**
   * `ird_number`: Validate 8 or 9 digits using the **NZ IRD Mod-11 check-digit algorithm**.
   * `tax_code`: Select (`M`, `ME`, `CAE`, `S`, `SH`, `ST`, `SB`, etc.).
   * `kiwisaver_status`: (`ENROLLED` with contribution rate `3%/4%/6%/8%/10%`, `OPT_OUT`, `SAVINGS_SUSPENSION`, `NOT_ELIGIBLE`).
   * `bank_account_number`: Validate NZ bank format (`XX-XXXX-XXXXXXX-XX`).
4. **Food Manufacturing Hygiene Pre-Screen:** Mandatory health declarations (communicable illnesses, skin conditions, allergies, chiller/cold-storage fitness, manual lifting).

#### Phase 4: Branching Gate (Auto-Generate vs. Manual Review)
* **If `require_review_before_contract == false` (Default):** Immediately inject Step 1 data into the locked `.docx` contract template, convert to PDF, set status to `CONTRACT_READY`, and advance candidate directly to Step 2 in the same session.
* **If `require_review_before_contract == true`:** Set status to `PENDING_REVIEW`, notify recruiter, and pause candidate flow. Once recruiter verifies docs (and optionally adjusts `pay_rate`) and clicks **"Approve & Generate Contract"**, generate PDF, set status to `CONTRACT_READY`, and email candidate to resume at Step 2.

#### Phase 5: Candidate Portal - Step 2 (CCLA 2017 Compliant E-Signature)
1. Display generated Individual Employment Agreement (IEA) PDF + provide a **"Download Unsigned Draft"** button (satisfies ERA 2000 right to seek independent advice).
2. **Mandatory Explicit Consent Checkbox (Unchecked by default):**
   * *"I consent to receiving and signing this Individual Employment Agreement electronically under the Contract and Commercial Law Act 2017."*
3. Candidate draws signature on HTML5 Canvas (or types legal name) and clicks **"Sign Agreement"**.
4. **System Cryptographic & Audit Sealing:**
   * Capture `signed_at` (UTC & NZST), `ip_address`, `user_agent`, and `consent_given = true`.
   * Flatten signature image onto the PDF AND append a final **"Certificate of Completion / Audit Trail"** page containing all signing metadata.
   * Compute and store the **SHA-256 hash** of the finalized PDF in the database for tamper-evidence.
   * Transition status to `CONTRACT_SIGNED`.

#### Phase 6: Candidate Portal - Step 3 (Health & Safety + Food Hygiene Induction)
1. Candidate views the locked H&S Policy PDF (enforce scroll-to-bottom or section acknowledgment).
2. Candidate completes the version-bound **Multiple-Choice Quiz** (must score 100% to pass; allow instant retry on incorrect answers).
3. Candidate signs H&S declaration; system stores quiz result, timestamp, and generates signed H&S acknowledgment PDF.
4. Transition status to `READY_FOR_ACTIVATION`.
5. **Mandatory Copy Delivery (ERA 2000):** Automatically send a completion email to the candidate with their **signed IEA PDF** and **H&S guide** attached.

#### Phase 7: Final HR Verification & Activation
* Recruiter reviews uploaded ID/Visa, IRD, and signed PDFs in the `READY_FOR_ACTIVATION` queue and clicks **"Activate Worker"** -> status becomes `ACTIVE` (retain all records for minimum 6 years per ERA 2000).

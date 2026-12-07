# Slice 13: Onboarding State Machine and Contract Generation

## Goal
The candidate record becomes the onboarding record with the spec's status list, and the employment agreement is generated from the locked template, either right after the candidate's details or after HR review (PRD §7 decisions 2-5, spec Phase 1, 4 and Phase 5 step 1).

## Scope
- New `CandidateStatus` list and Stateless machine; a data migration mapping today's statuses; the review handlers, portal access and dashboard follow.
- The invite locks the latest contract template version and the current version of every active mandatory H&S document; a `require_review_before_contract` toggle (default off).
- Contracts can belong to a candidate; contract generation merges the candidate's details into the locked `.docx` and converts it to PDF; the onboarding status follows contract events.
- Review branch: `PendingReview`, HR can adjust the pay rate and "Approve & Generate Contract"; the candidate is emailed to resume. Request changes reopens step 1.
- Portal step 2 (view only): the agreement and "Download unsigned draft".

## Out of scope
Signing (slice 14); H&S induction (slice 16); activation (slice 17). May be split into two slices at Human Gate 1.

## Acceptance Criteria

Status: **DRAFT** (drafted when the slice starts, confirmed at Human Gate 1a).

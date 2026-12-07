# Slice 15: H&S Templates and Quiz

## Goal
Admins upload H&S documents as PDF or Word and attach a 3-5 question multiple-choice quiz to each version (PRD §7, spec §2.C).

## Scope
- `.docx` H&S uploads converted to PDF on upload (the converter from slice 12).
- `quiz_questions` (jsonb) per H&S version: 3-5 questions, each with options and one correct answer; immutable once the version is published.

## Out of scope
Taking the quiz (slice 16); quizzes for existing employees' acknowledgement links.

## Acceptance Criteria

Status: **DRAFT** (drafted when the slice starts, confirmed at Human Gate 1a).

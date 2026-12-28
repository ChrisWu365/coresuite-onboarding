# Slice 59: Global search

## Goal
A member finds a person, a site or a document from every page (PRD §17). Split from slice 52 on 2026-12-29.

## Scope
- One search for people (employees and candidates), sites and documents, reachable from every page of the company workspace.
- Results are limited to what the member may read: each area needs its own `read` permission.

## Out of scope
Search inside files; a separate search engine; saved searches; the platform console.

## Known facts from slice 52
- Emails are encrypted at rest. The server finds a person by a whole email address only (blind index); names and positions match partly. `ListSearch` holds this rule.
- Search text often holds a person's name, so it never goes into the browser URL (AC-47.16) or a log.

## Acceptance Criteria

Status: **DRAFT** (not written yet; they are drafted when the slice starts).

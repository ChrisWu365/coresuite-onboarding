# Slice 01: AuthN/AuthZ, Site Management & File Storage Foundation

## Goal
Establish the foundational authentication system, shared file storage service, and Site master data management.

## Scope
1. **OpenIddict AuthN/AuthZ**:
   - Configure OpenIddict in `CoreSuite.Api` (Authorization Code Flow + PKCE, backed by PostgreSQL).
   - Seed an initial `Admin` role and default administrator account via environment variables.
   - Protect all `/api/admin/*` routes with `Admin` authorization policy.
2. **File Storage & DocumentType Seed**:
   - Implement `IFileStorageService` (`UploadAsync`, `GetStreamAsync`, `DeleteAsync`) backed by local Docker volume storage (`/app/storage`).
   - Create `Document` and `DocumentType` entities; seed initial document categories (Candidate Docs, ID Docs, Employment Contracts, Signed Contracts, H&S Docs, Qualifications, Other).
3. **Site Master Data (CRUD)**:
   - Create `Site` entity (`Id`, `Name`, `Address`, `IsActive`, `AuditableEntity` fields).
   - Endpoints & UI: List sites, create site, update site details, and toggle `IsActive` status.

## Key Verification Requirements
- **Security Test**: Unauthenticated requests to `/api/admin/*` return `401`; non-admin tokens return `403`.
- **Integration Test (Testcontainers)**: Full OAuth2 login -> token exchange -> create/update/deactivate Site -> file upload and stream retrieval via `IFileStorageService`.

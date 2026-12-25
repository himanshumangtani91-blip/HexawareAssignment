# Country Document Submission API

Backend service for managing country-scoped document submissions through a fixed two-step approval and distribution workflow, built with **ASP.NET Core on .NET 10 (LTS)**, **Entity Framework Core + SQL Server LocalDB (`.mdf`)**, and **xUnit**.

---

## Quick Start (Visual Studio & CLI)

### Open and Debug in Visual Studio
1. Open **`CountryDocumentSubmission.sln`** in Visual Studio (2022 17.12+ / 2026 with the .NET 10 SDK).
2. Ensure **`CountryDocumentSubmission.Api`** is set as the startup project.
3. Press **F5** (or **Ctrl+F5**) using the `https` or `http` launch profile:
   - The SQL Server LocalDB database file (`backend/CountryDocumentSubmission.Api/App_Data/CountryDocumentSubmission.mdf`) is automatically created and seeded with strictly fictional data on startup (no standalone SQL Server installation required — LocalDB ships with Visual Studio).
   - Swagger UI opens automatically at `https://localhost:7215/swagger` (or `http://localhost:5252/swagger`).
   - Click **Authorize** in Swagger UI and enter any seeded user ID (for example `editor-frd-1` or `reviewer-frd-1`) as the `X-User-Id` header.
4. Alternatively, open **`backend/CountryDocumentSubmission.Api/CountryDocumentSubmission.Api.http`** inside Visual Studio to step through the full create -> upload -> submit -> return -> revise -> approve -> distribute -> audit flow while hitting breakpoints.
5. Open **Test Explorer** (`Test -> Test Explorer`) and click **Run All Tests** to execute or debug the automated xUnit suite.

### Run via .NET CLI
```powershell
# Build solution
dotnet build CountryDocumentSubmission.sln

# Run automated tests
dotnet test CountryDocumentSubmission.sln

# Run the API locally
dotnet run --project backend/CountryDocumentSubmission.Api
```

### Run the Angular UI (`angularUI/`)
With the backend running (Visual Studio **F5** or `dotnet run`):
```powershell
cd angularUI
npm install
npm start
```
Then open **`http://localhost:4200`**.
- API calls to `/api/*` are automatically proxied via [angularUI/proxy.conf.json](angularUI/proxy.conf.json) to `https://localhost:7215` (the default Visual Studio `https` profile; CORS is also enabled for `http://localhost:4200` in the backend).
- Use the **Active Persona (`X-User-Id`)** dropdown in the top bar to switch between seeded Country Editors and Country Reviewers and walk through the complete create -> upload -> submit -> return -> revise -> approve -> distribute -> audit flow.
- Run Angular unit tests via `npm test -- --watch=false` inside `angularUI/`.

---

## Workflow Overview

Every submission follows a **fixed, two-step workflow** created atomically alongside the submission (steps cannot be added, deleted, or reordered):

```text
  [Draft] --(upload doc + submit)--> [InReview] --(approve)--> [Approved] --(distribute)--> [Completed]
     ^                                   |
     |                                (return)
     |                                   v
     +---(revise doc + resubmit)-- [ReturnedForRevision]
```

1. **Step 1 — Country Decision (`CountryDecision`)**
   - A **Country Editor** authorized for the submission's country creates a submission, uploads a working document, selects an eligible **Country Reviewer** for that country, and submits the step.
   - Submitting freezes the working document into an **immutable `DocumentSnapshot`** (version `1, 2, ...`, separate stored file blob, SHA-256 checksum).
   - Only the **assigned Country Reviewer** who is currently authorized for the submission's country may **approve** or **return** it.
   - If **returned**, the snapshot and review comments remain permanently in history; the Editor may revise the working document and resubmit (creating snapshot `v2`, optionally assigning a different eligible reviewer).
   - If **approved**, the `CountryDecision` step permanently pins `ApprovedSnapshotId` to the approved snapshot.
2. **Step 2 — Country Distribution (`CountryDistribution`)**
   - Available only after Step 1 is **Approved**.
   - A **Country Editor** for that country selects an eligible country-scoped **Distribution Recipient** and marks the step complete. No external notification or delivery is performed.
3. **Audit Trail**
   - Every workflow action (`SubmissionCreated`, `DocumentUploaded`, `DecisionSubmitted`, `DecisionResubmitted`, `DecisionApproved`, `DecisionReturned`, `DistributionCompleted`) is recorded in an append-only `AuditEntries` table retrievable via `GET /api/submissions/{id}/audit`.

---

## Seeded Fictional Data & Personas

Authentication is simplified for local development via the `X-User-Id` request header (backed by a standard ASP.NET Core `AuthenticationHandler`). All seeded data is strictly fictional.

| User ID | Display Name | Country & Role(s) | Notes |
|---|---|---|---|
| `editor-frd-1` | Elena Vance | `FRD` (`CountryEditor`) | Primary Freedonia Editor |
| `editor-frd-2` | Marcus Chen | `FRD` (`CountryEditor`) | Secondary Freedonia Editor |
| `reviewer-frd-1` | Priya Nair | `FRD` (`CountryReviewer`) | Primary Freedonia Reviewer |
| `reviewer-frd-2` | David Okafor | `FRD` (`CountryReviewer`) | Secondary Freedonia Reviewer |
| `editor-slv-1` | Sofia Lindqvist | `SLV` (`CountryEditor`) | Sylvania Editor (isolated from `FRD`) |
| `reviewer-slv-1` | Tariq Al-Mansoor | `SLV` (`CountryReviewer`) | Sylvania Reviewer (isolated from `FRD`) |
| `editor-elb-1` | Nadia Kovalenko | `ELB` (`CountryEditor`) | Elbonia Editor |
| `reviewer-elb-1` | Mateo Silva | `ELB` (`CountryReviewer`) | Elbonia Reviewer |

**Fictional Countries & Distribution Recipients**
- `FRD` (Freedonia): `rcp-frd-ministry`, `rcp-frd-cabinet`
- `SLV` (Sylvania): `rcp-slv-treasury`, `rcp-slv-registry`
- `ELB` (Elbonia): `rcp-elb-council`

---

## API Endpoints

All endpoints except `GET /api/directory/users` require the `X-User-Id` header. Errors follow **RFC 7807 `ProblemDetails`** (`401`, `403`, `404`, `409`, `422`).

### Directory & Context
| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/directory/users` | Anonymous (Dev helper) | Lists seeded fictional user IDs and roles |
| `GET` | `/api/me` | Authenticated | Current user profile & country-scoped roles |
| `GET` | `/api/countries` | Authenticated | Countries accessible to the caller |
| `GET` | `/api/countries/{countryCode}/reviewers` | Country member | Eligible `CountryReviewer` users for the country |
| `GET` | `/api/countries/{countryCode}/recipients` | Country member | Eligible distribution recipients for the country |

### Submissions & Workflow
| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/submissions` | Country Editor | Creates a submission with the fixed 2-step workflow |
| `GET` | `/api/submissions` | Country member | Lists submissions scoped to caller's countries (`?countryCode=&status=`) |
| `GET` | `/api/submissions/{id}` | Country member | Gets submission details, steps, working draft, and snapshots |
| `POST` | `/api/submissions/{id}/document` | Country Editor | Uploads/replaces working document (`multipart/form-data`, `Draft`/`ReturnedForRevision` only) |
| `POST` | `/api/submissions/{id}/decision/submit` | Country Editor | Freezes immutable snapshot, assigns eligible reviewer, moves Step 1 to `InReview` |
| `POST` | `/api/submissions/{id}/decision/approve` | Assigned Reviewer | Approves active snapshot and pins `ApprovedSnapshotId` on Step 1 |
| `POST` | `/api/submissions/{id}/decision/return` | Assigned Reviewer | Returns submission for revision with required comments; snapshot stays in history |
| `POST` | `/api/submissions/{id}/distribution/complete` | Country Editor | Records recipient & completes Step 2 (requires Step 1 `Approved`) |
| `GET` | `/api/submissions/{id}/snapshots` | Country member | Lists all immutable document snapshots |
| `GET` | `/api/submissions/{id}/snapshots/{version}/download` | Country member | Downloads exact bytes for a historical snapshot version |
| `GET` | `/api/submissions/{id}/approved-document` | Country member | Downloads the approved snapshot pinned to Step 1 |
| `GET` | `/api/submissions/{id}/audit` | Country member | Retrieves chronological audit trail |

---

## Project Structure

```text
CountryDocumentSubmission.sln
database/
  schema.sql         # Authoritative SQL Server T-SQL DDL (Database-First schema, FKs, CHECK & UNIQUE constraints)
  seed.sql           # Idempotent fictional seed data (countries, users, roles, recipients)
  scaffold-ef.ps1    # Reverse-engineers EF Core DbContext & entities from schema.sql
backend/CountryDocumentSubmission.Api/
  Program.cs         # Entry point hosting Startup
  Startup.cs         # DI registration and middleware pipeline
  Constants/         # Centralized ErrorCodes, ErrorMessages, and StepStatusNames
  Controllers/       # Thin HTTP controllers (SubmissionsController, DirectoryController)
  Dto/               # Request & response DTOs
  Enums/             # Integer-backed workflow & RBAC enums (WorkflowEnums.cs)
  Exceptions/        # Structured domain exceptions -> RFC 7807 ProblemDetails
  Extensions/        # SwaggerExtensions (OpenAPI & Swagger UI registration)
  Data/
    Scaffolded/      # EF Core Database-First scaffolded AppDbContext & Entities
    AppDbContext.Partial.cs # Partial DbContext extensions (concurrency token)
    DatabaseInitializer.cs  # Applies database/schema.sql + database/seed.sql on startup
  Storage/           # IDocumentStorage abstraction & immutable LocalFileDocumentStorage
  Security/          # DevHeaderAuthenticationHandler and ICurrentUser (X-User-Id local auth)
  Services/          # SubmissionService (workflow engine & authorization), DirectoryService
  Middleware/        # DomainExceptionHandler -> RFC 7807 ProblemDetails
angularUI/           # Standalone Angular (v22) web UI consuming the API
backend/CountryDocumentSubmission.Tests/
  appsettings.Test.json # Isolated test DB, storage path, and auth header config
  Integration/
    TestApiFactory.cs                  # WebApplicationFactory using TestData/CountryDocumentSubmission_Test.mdf + TestData/storage
    WorkflowEndToEndTests.cs           # Happy path and return/resubmit immutable snapshot & audit trail
    AuthorizationTests.cs              # 401/403 checks, role separation, assigned reviewer, cross-country isolation
    WorkflowRulesAndValidationTests.cs # Required document, step ordering, document locking
  Unit/
    CurrentUserUnitTests.cs            # Country-scoped claim parsing and role checks
    LocalFileDocumentStorageUnitTests.cs # Draft/snapshot isolation, SHA-256 hashing, size/type/path-traversal guards
    DomainExceptionHandlerUnitTests.cs # Domain/concurrency exception -> RFC 7807 ProblemDetails mapping
```

---

## Key Design Decisions, Assumptions & Trade-Offs

1. **Database-First Relational Persistence (SQL Server LocalDB `.mdf` + Scaffolded EF Core + EF Core Power Tools)**
   - The 9-table normalized schema is authored in T-SQL ([database/schema.sql](database/schema.sql) + [database/seed.sql](database/seed.sql)) and stored locally in a standalone **SQL Server LocalDB `.mdf` file** (`backend/CountryDocumentSubmission.Api/App_Data/CountryDocumentSubmission.mdf`) — opens directly inside Visual Studio (**Server Explorer** / **SQL Server Object Explorer** / **EF Core Power Tools**) with zero standalone SQL Server setup.
   - Every table uses a dedicated `INT IDENTITY(1,1)` primary key (`CountryId`, `RoleId`, `UserId`, `UserCountryRoleId`, `RecipientId`, `SubmissionId`, `DocumentSnapshotId`, `WorkflowStepId`, `AuditEntryId`), `Roles` is a separate master table, `DocumentSnapshots` unifies the mutable working draft (`Outcome = 0`, filtered unique index) and immutable submitted versions (`Outcome = 1..3`, `VersionNumber = 1, 2, ...`), and all statuses/step types/outcomes/audit events are integer enums mirrored in [WorkflowEnums.cs](backend/CountryDocumentSubmission.Api/Enums/WorkflowEnums.cs).
   - EF Core's `AppDbContext` and entity classes under `backend/CountryDocumentSubmission.Api/Data/Scaffolded/` are reverse-engineered from `CountryDocumentSubmission.mdf` via `dotnet ef dbcontext scaffold` ([database/scaffold-ef.ps1](database/scaffold-ef.ps1)) — or visually in Visual Studio using **EF Core Power Tools** (**Reverse Engineer** -> **Microsoft SQL Server Database File** / **View DbContext Model Diagram**). Custom settings (optimistic concurrency token) live in `AppDbContext.Partial.cs` (`OnModelCreatingPartial`) so re-scaffolding never overwrites hand-written code.
   - Automated tests run against isolated per-test LocalDB `.mdf` databases initialized from the exact same `database/schema.sql` + `database/seed.sql` scripts, ensuring all T-SQL PK, FK, `UNIQUE`, and `CHECK` constraints are verified in every test.
   - *Production path:* Point `ConnectionStrings:DefaultConnection` to Azure SQL / SQL Server and manage incremental SQL schema releases via DbUp / Flyway / SSDT.

2. **Working Draft vs. Immutable Snapshots**
   - Uploads during `Draft` or `ReturnedForRevision` update `Submission.WorkingDocument` (stored under `drafts/`).
   - Submitting the Country Decision step copies those bytes to a dedicated, write-once `snapshots/v{n}_{guid}{ext}` file with a verified SHA-256 checksum and inserts a `DocumentSnapshot` row.
   - Earlier snapshots and their review comments are never overwritten. `WorkflowStep.ApprovedSnapshotId` explicitly pins the approved snapshot on Step 1 and carries it onto Step 2 upon distribution.
   - *Production path:* Replace `LocalFileDocumentStorage` with an `IDocumentStorage` implementation backed by Azure Blob Storage / S3 with object immutability (WORM) policies and antivirus scanning.

3. **Country-Scoped Authorization**
   - Roles are stored in a dedicated `Roles` table (`CountryEditor`, `CountryReviewer`) and mapped per country via `UserCountryRoles (UserId, CountryId, RoleId)`.
   - Authentication (`DevHeaderAuthenticationHandler`) loads the user's current active country roles from the database on each request; swapping to JWT Bearer / Entra ID requires replacing only the authentication scheme.
   - **Assumptions:**
     - Any Country Editor authorized for the submission's country may continue editing/resubmitting/distributing a team submission (supporting team handoffs rather than locking exclusively to the original creator).
     - Cross-country requests return `403 Forbidden` (rather than `404 Not Found`) to make authorization boundaries explicit and testable; in higher-security multi-tenant deployments, returning `404` for unauthorized resource IDs can be used to avoid resource-existence disclosure.

4. **Concurrency & State Integrity**
   - `Submission.ConcurrencyStamp` is an EF Core concurrency token incremented on every state transition; conflicting simultaneous writes (e.g., approve vs. return race) surface as `409 Conflict`.
   - Each workflow action writes its state update and `AuditEntry` inside the same database transaction (`SaveChangesAsync`).

5. **File Validation**
   - Enforces non-empty files, a 20 MB limit, path-traversal-safe storage keys, and an extension allowlist (`.pdf`, `.docx`, `.doc`, `.txt`, `.md`).

---

## Bonus: AI-Assisted Decision Document Preparation (Design Sketch)

To help Country Editors prepare decision documents from a repository of historical **PDF** and **DOCX** files without compromising country data isolation or editorial accountability:

### 1. Document Ingestion & Indexing Pipeline (Asynchronous)
- **Connectors & Extraction:** Watch a document repository (e.g., SharePoint / Blob Storage). Parse DOCX via OpenXML (preserving headings, tables, comments) and PDF via a layout-aware extractor (e.g., Azure Document Intelligence / PyMuPDF + OCR fallback for scanned PDFs).
- **Structure-Aware Chunking:** Split by section/heading boundaries with overlapping context windows while keeping tables intact.
- **Metadata & Access Tagging:** Attach `countryCode`, `documentId`, `version`, `effectiveDate`, `classification`, `sectionTitle`, and `pageNumber` to every chunk before indexing into a hybrid search index (BM25 keyword + dense vector embeddings).

### 2. Country-Scoped Retrieval (RAG with Mandatory Pre-Filtering)
- When an Editor asks to draft a section (e.g., *"Draft a FY2027 infrastructure grant decision memo following Freedonia's 2025 template and latest fiscal caps"*):
  - **Pre-filter at the search layer** using the Editor's authorized `countryCode` (and any document-level ACLs) so chunks from unauthorized countries are never retrieved or placed into the LLM context window.
  - Use hybrid search + reranking to select the top relevant passages across approved historical decisions, policy guidelines, and templates.

### 3. Grounded Drafting & Verification UX
- **Template-Guided Generation:** Prompt the LLM to fill structured sections of a decision template using *only* retrieved sources, emitting inline clickable citations (`[Source: FY2025_Policy.pdf, p. 4]`) and explicitly flagging missing data or conflicting figures across source documents rather than fabricating numbers.
- **Diff & Traceability:** Present generated text side-by-side with cited source excerpts so the Editor can verify every figure and edit before exporting a DOCX/PDF.

### 4. Integration into This Workflow (Human-in-the-Loop)
- The AI assistant operates strictly as a **pre-submission drafting aid** (e.g., `POST /api/submissions/{id}/ai-draft` producing a draft preview or downloadable DOCX).
- **The Editor remains accountable:** the AI never auto-submits or approves a decision step. Once satisfied, the Editor uploads the reviewed document via `POST /api/submissions/{id}/document`, where the standard immutable snapshot, Country Reviewer sign-off, and audit trail apply unchanged. Optionally record AI-assistance provenance metadata (`aiAssisted: true`, cited source document IDs) in the audit trail for governance.

### 5. Safeguards & Evaluation
- **Prompt Injection Defense:** Treat retrieved PDF/DOCX text as untrusted data separated from system instructions; restrict tool calls so the model has read-only retrieval access.
- **Data Privacy:** Use enterprise-hosted model endpoints with zero data retention / no training on customer documents.
- **Offline & Online Eval:** Maintain a golden set of fictional test queries to measure retrieval recall, citation faithfulness (groundedness), hallucination rate, and zero cross-country leakage in CI before changing prompts, chunking, or models.

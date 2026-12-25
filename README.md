# Country Document Submission API

Backend service for managing country-scoped document submissions through a fixed two-step approval and distribution workflow, built with **ASP.NET Core (.NET 10 LTS)**, **EF Core + SQL Server LocalDB (`.mdf`)**, and **xUnit** (with an optional Angular UI in `angularUI/`).

---

## How to Run

### Prerequisites
- **.NET 10 SDK** and **Visual Studio** (Windows with SQL Server LocalDB `MSSQLLocalDB`)
- **Node.js 20+** *(for the optional Angular UI)*

### 1. Run Backend & Tests in Visual Studio
1. Open `CountryDocumentSubmission.sln` in Visual Studio.
2. Right-click **`CountryDocumentSubmission.Api`** (under `backend`) and select **Set as Startup Project**.
3. Select the **`https`** launch profile and press **F5** (or **Ctrl+F5**):
   - LocalDB (`backend/CountryDocumentSubmission.Api/App_Data/CountryDocumentSubmission.mdf`) is automatically created and seeded on startup.
   - The API runs on **`https://localhost:7215`** and opens Swagger UI at **`https://localhost:7215/swagger`**.
4. **Run Automated Tests:** Open **Test -> Test Explorer** and click **Run All Tests** (runs all unit + integration tests).

*(CLI alternative: `dotnet test CountryDocumentSubmission.sln` to run tests, and `dotnet run --project backend/CountryDocumentSubmission.Api --launch-profile https` to start the API.)*

### 2. Run the Angular UI in Parallel
Keep the backend running on `https://localhost:7215`, then open a separate terminal:
```powershell
cd angularUI
npm install
npm start
```
Open **`http://localhost:4200`** in your browser *(run frontend tests with `npm test -- --watch=false`)*.

### How Both Apps Work Together
- **API Proxy & CORS:** The Angular dev server (`http://localhost:4200`) forwards all `/api/*` requests to the running ASP.NET Core backend (`https://localhost:7215`) via `angularUI/proxy.conf.json`, and the backend enables CORS for `http://localhost:4200`.
- **Shared Local Auth (`X-User-Id`):** Both Swagger UI (**Authorize** button) and the Angular UI's **Active Persona** dropdown send a seeded fictional user ID in the `X-User-Id` header (e.g., `editor-frd-1`, `reviewer-frd-1`, `editor-slv-1`, `reviewer-slv-1`; call `GET /api/directory/users` to see all seeded personas).
- **Live End-to-End Flow:** Actions in the Angular UI (create submission, upload document, submit/return/approve, complete distribution, inspect snapshots & audit trail) hit the live backend and persist directly to LocalDB and `App_Data/storage`.

---

## API Design & Data Model

### Endpoints
All endpoints except `GET /api/directory/users` require `X-User-Id`. Errors return RFC 7807 `ProblemDetails`.

- **Directory:** `GET /api/directory/users`, `GET /api/me`, `GET /api/countries`, `GET /api/countries/{code}/reviewers`, `GET /api/countries/{code}/recipients`
- **Submissions:** `POST /api/submissions`, `GET /api/submissions?countryCode=&status=`, `GET /api/submissions/{id}`
- **Documents & Snapshots:** `POST /api/submissions/{id}/document`, `GET /api/submissions/{id}/snapshots`, `GET /api/submissions/{id}/snapshots/{version}/download`, `GET /api/submissions/{id}/approved-document`
- **Workflow & Audit:** `POST /api/submissions/{id}/decision/submit`, `POST /api/submissions/{id}/decision/approve`, `POST /api/submissions/{id}/decision/return`, `POST /api/submissions/{id}/distribution/complete`, `GET /api/submissions/{id}/audit`

### Data Model & Architecture
- **Database-First SQL Server schema** (`database/schema.sql`, `database/seed.sql`) with EF Core entities scaffolded under `backend/CountryDocumentSubmission.Api/Data/Scaffolded/` and initialized automatically on startup via `DatabaseInitializer`.
- **9 normalized tables:** `Countries`, `Roles`, `Users`, `UserCountryRoles`, `DistributionRecipients`, `Submissions`, `WorkflowSteps`, `DocumentSnapshots`, and `AuditEntries`.
- **Fixed 2-step workflow:** Enforced both in `SubmissionService` and at the DB level (`CHECK` + `UNIQUE` constraints on `WorkflowSteps` for `(1, CountryDecision)` and `(2, CountryDistribution)`).
- **Immutable snapshots:** `DocumentSnapshots` stores the editable working draft (`Outcome = 0`, unique filtered index) and write-once submitted versions (`VersionNumber = 1, 2, ...`, separate stored file blobs with SHA-256 hashes). Approval pins `WorkflowSteps.ApprovedSnapshotId` on Step 1 and carries it onto Step 2.
- **Append-only audit trail:** Every workflow action writes its state transition and `AuditEntry` in the same database transaction.

---

## Key Assumptions & Trade-Offs

- **LocalDB vs. hosted SQL Server:** SQL Server LocalDB (`.mdf`) gives full relational T-SQL constraint enforcement (`FK`, `CHECK`, filtered `UNIQUE` indexes) with zero server setup on Windows. Trade-off: LocalDB is Windows-only; in production (or cross-platform setups), point `ConnectionStrings:DefaultConnection` to SQL Server / Azure SQL and manage schema changes with migrations (DbUp/Flyway/EF Migrations).
- **Local file storage (`IDocumentStorage`):** Drafts (`drafts/`) and immutable snapshots (`snapshots/`) are stored on local disk behind `IDocumentStorage`, validating non-empty uploads, a 20 MB limit, path-traversal safety, and an extension allowlist (`.pdf`, `.docx`, `.doc`, `.txt`, `.md`). Trade-off: local disk is single-node only; in production, swap in Azure Blob Storage / S3 with WORM immutability and malware scanning.
- **Simplified local auth:** `DevHeaderAuthenticationHandler` resolves `X-User-Id` against `Users` and `UserCountryRoles` on each request so role changes take effect immediately. Swapping to JWT Bearer / Entra ID replaces only the authentication scheme.
- **Authorization assumptions:**
  - Any `CountryEditor` authorized for a submission's country may upload, resubmit, or distribute it (supports team handoffs); self-review is blocked.
  - Cross-country requests return `403 Forbidden` to make isolation boundaries explicit (returning `404` is an easy hardening change to avoid resource-existence disclosure).
- **Concurrency & test isolation:** `Submissions.ConcurrencyStamp` acts as an EF Core concurrency token (`409 Conflict` on races). Integration tests run sequentially against a dedicated `TestData/CountryDocumentSubmission_Test.mdf` initialized from the same SQL scripts, clearing transactional tables before each test.

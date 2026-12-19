# LetterVault / JCMS — Architecture

**Status:** Current-state architecture, evidence-based  
**Last reviewed:** 2026-12-19  
**Repository:** `binesheb/lettervault`

This document describes the architecture visible in the repository. It is not a claim that the production host, network, SQL licensing, backup process or deployed runtime has been inspected. Desired production controls are marked separately from current implementation.

## 1. System context

LetterVault (formal product name: Jayalakshmi Correspondence Management System, JCMS) is an internal correspondence application for Jayalakshmi Silks Pvt Ltd.

Primary capabilities:
- Create, edit, number, search, view, archive and restore correspondence.
- Generate and retain PDFs.
- Maintain showroom, department, role, user and letterhead configuration.
- Enforce user permissions and department/showroom access scope.
- Record selected business and administrative audit events.

Primary actors:
- Superadmin — global access and role-permission governance.
- Administrator — administrative capabilities granted by role; not automatically a global-scope bypass.
- User — correspondence actions granted by role and limited by own-record/assigned scope.
- ReadOnly — view/download permissions within assigned scope.
- Infrastructure operator — deploys and maintains containers, SQL, reverse proxy, backups and host security.

## 2. Logical architecture

```text
Staff browser
    |
    | HTTPS (required production edge)
    v
Trusted reverse proxy / TLS termination
    |
    | HTTP on private host/container network
    | X-Forwarded-For / X-Forwarded-Proto from trusted proxy only
    v
LetterVault ASP.NET Core 10 MVC container
    |-- Cookie authentication + active-user/session validation
    |-- Permission policies and letter access scope
    |-- MVC controllers and Razor views
    |-- ReferenceNumberService
    |-- AuditService
    |-- PdfService + HTML sanitization
    |
    +---- SQL Server 2022 container
    |       Users, roles, assignments, letters, counters,
    |       setup state, organization, letterheads, audit data
    |
    +---- Persistent PDF volume
    |
    +---- Persistent branding volume
```

The diagram shows the intended production edge. Compose now publishes the web container port to loopback by default for host-based reverse proxies. The actual reverse-proxy path and firewall policy must still be verified on the target host.

## 3. Technology and deployment

| Layer | Current repository implementation |
|---|---|
| Application | ASP.NET Core 10 MVC, Razor views |
| Runtime | .NET 10 ASP.NET runtime image |
| Data access | Entity Framework Core 10 SQL Server provider |
| Database | SQL Server 2022 container image |
| Authentication | ASP.NET Core cookie authentication; BCrypt password hashing |
| Authorization | Permission catalog, authorization policies, server-side letter access query |
| Correspondence HTML | HtmlSanitizer on create/edit and before Details view rendering |
| PDF | QuestPDF service; Community licence is configured and legal eligibility remains to be approved |
| Packaging | Docker Compose; interactive Bash installer |
| CI | GitHub Actions restore, build, authorization-policy tests, installer syntax and Compose/container smoke test |

Compose declares three named persistent volumes:
- `lettervault_sql` — SQL Server data.
- `lettervault_files` — generated correspondence PDFs.
- `lettervault_branding` — uploaded company/showroom branding assets.

SQL Server port 1433 is not published to the host in the repository Compose file. The application port is published using `${LETTERVAULT_BIND_ADDRESS:-127.0.0.1}:${LETTERVAULT_PORT:-3000}:8080`. The default loopback binding is suitable for a reverse proxy running on the Docker host; containerized proxies need a private network or a private-interface binding protected by firewall rules.

Compose defaults `MSSQL_PID` to `Developer` for compatibility with existing development/test deployments, but now allows an explicit `.env` override. Developer is not licensed for production. SQL Server 2022 Express is free and production-eligible for small workloads, but has a 10 GB relational database limit, a maximum of the lesser of one socket or four cores, and a 1,410 MB database-engine buffer pool. Standard is commercially licensed and appropriate when Express limits or feature requirements are insufficient. Measure the current database size and expected growth before selecting an edition. See [Microsoft SQL Server 2022 edition limits](https://learn.microsoft.com/sql/sql-server/editions-and-components-of-sql-server-2022) and [the edition comparison](https://www.microsoft.com/en-in/sql-server/sql-server-2022-comparison).

## 4. Authentication and authorization

### Authentication
- Cookie name: `LetterVault.Auth`.
- HttpOnly: enabled.
- SameSite: Lax.
- Secure: `CookieSecurePolicy.Always` (committed 2026-12-14 and CI-verified in run #346).
- Sliding expiration: enabled; eight-hour expiry.
- Password hashing: BCrypt.
- Active-user cookie events revalidate account state and permissions against the database.

Production must be accessed through HTTPS. The application expects a trusted TLS-terminating reverse proxy when TLS is not terminated in the app container. Configure `LETTERVAULT_TRUSTED_PROXY` with the actual proxy IP; forwarded headers from untrusted sources must not be trusted.

### Authorization
- Controller actions use named permission policies.
- Permission claims are refreshed/invalidated when user or role state changes.
- Superadmin is the global-scope bypass.
- Every non-Superadmin, including Administrator-profile users, remains restricted to their own letters or letters whose department AND showroom both match active assignments.
- Details and PDF access must apply the same server-side scope as list/search.

The automated CI smoke test exercises important setup, role, scope, numbering and PDF flows. Full authenticated MVC integration coverage and dedicated HTTP tests for forwarded-header spoofing and cookie attributes remain required.

## 5. First-run setup

The installer creates a private `.env` file, generates SQL credentials and a one-time setup token, starts the stack and displays the token when newly generated. It does not create or print the initial Superadmin password.

The browser setup wizard accepts the one-time token, configures company identity and creates the initial Superadmin account. The password is entered in the browser; only its hash is stored. Setup is rate-limited and designed to close after completion. Existing databases with user accounts are treated as configured; the legacy upgrade promotes the first active Administrator to Superadmin.

Never submit the token or credentials over plaintext HTTP. Use the HTTPS reverse-proxy URL for setup.

## 6. Data model overview

The source defines entities for:
- Users and roles, including explicit permission payloads and Superadmin state.
- Departments and showrooms, including shortcodes and organization metadata.
- Many-to-many user-to-department and user-to-showroom assignments.
- Letters, creator/modifier relationships, archive state and stored correspondence HTML.
- Active `LetterReferenceCounters` keyed by showroom/department scope and financial-year start, plus Superadmin-controlled reference-format settings.
- Legacy calendar-year `Counters` / `LetterCounter` retained for existing-schema compatibility; it is not used for new reference allocation.
- Letterhead/branding profiles.
- Audit events and first-run setup state.

The authoritative schema is represented by EF Core model configuration plus the existing database bootstrap SQL. A formal versioned migration history and a safe baseline/adoption procedure for existing databases have not yet been implemented. The [migration adoption runbook](EF-CORE-MIGRATION-ADOPTION.md) documents the required discovery, baseline, fresh-install, staging and recovery gates.

## 7. Key request/data flows

### Create and submit correspondence
1. Authenticated user requests the create form.
2. Server filters department/showroom choices to active assignments.
3. POST is authorized by the create policy and validated server-side.
4. Submitted HTML is sanitized; the letter is saved as an unnumbered Draft.
5. Draft creation and its audit event are saved within the same SQL transaction.
6. The user is redirected to the scoped Details page. No reference or PDF is allocated at draft creation.
7. On submission, the active Reporting Manager is snapshotted as approver. If no manager is assigned, the creator may self-approve; otherwise only the assigned manager can decide.

### Approve or reject correspondence
1. The decision endpoint loads and locks the letter inside a serializable transaction and checks the approval policy.
2. Rejection requires a reason; the letter remains unnumbered and can be corrected/resubmitted by its creator.
3. On approval, `ReferenceNumberService` allocates a sequence for the showroom + department + financial-year scope derived from the letter date. The counter, reference, Approved state, decision metadata and audit event participate in the same transaction.
4. After the approval transaction commits, the application generates and stores the approved PDF in the private persistent letters volume. If PDF generation/storage fails, approval remains committed, the failure is logged, and a later download can regenerate the PDF.

Primary correspondence audit events are written through the same `AppDbContext` and participate in the surrounding business transaction; this is not a separate durable outbox. Broader security-event coverage remains incomplete.

### View/download correspondence
1. Controller applies the access service to details and search queries; an assigned approver receives only the narrow access needed for their decision and final record/PDF.
2. Details sanitizes stored HTML before rendering into the Razor view.
3. PDF download requires an approved/archived letter, rechecks access, regenerates the PDF with the current printer display name, and returns it. The approved archive copy remains in the private persistent volume.
4. PDF download events and selected business changes are audited; view/search and other security-event coverage is not yet complete.

### First-run setup
1. Installer provisions secrets and starts Compose.
2. Browser obtains the setup page and anti-forgery token.
3. One-time token is validated; setup operations are serialized.
4. Initial Superadmin and organization setup are persisted.
5. Setup state prevents subsequent first-run account creation.

## 8. Security boundaries and operational requirements

Trust boundaries:
- Browser ↔ public HTTPS edge.
- Reverse proxy ↔ application container.
- Application container ↔ SQL Server container.
- Application container ↔ persistent PDF/branding volumes.
- CI runner ↔ source/dependencies/container registry.

Required controls:
- TLS at the public edge; secure cookies; strict trusted-proxy allowlist.
- Application host port defaults to loopback-only; if the reverse proxy runs in Docker, use a dedicated private Docker network or a private-interface binding plus restrictive firewall rules. The host port must not be publicly reachable.
- SQL Server not publicly exposed; production credentials kept in a mode-0600 secret file or a suitable secret manager.
- Non-root application runtime (still pending), all Linux capabilities dropped and `no-new-privileges` enabled for the app container, controlled image updates and image/dependency scanning.
- Consistent backup of SQL, PDF and branding data, with restore rehearsal.
- Structured logs, safe exception responses, correlation IDs and security-relevant audit coverage.
- Versioned EF Core migrations with pre-deployment backup and rollback/forward-recovery plan.

## 9. Architecture decisions and current constraints

| ID | Decision / constraint | Status |
|---|---|---|
| ADR-001 | Use a modular ASP.NET Core MVC monolith for the internal correspondence workflow. | Current implementation |
| ADR-002 | Use SQL Server as the authoritative relational store. | Current implementation; production edition/licence unresolved |
| ADR-003 | Keep generated PDFs and branding files outside the web root in persistent volumes. | Current implementation |
| ADR-004 | Enforce server-side permission policies and combined department + showroom scope. | Current implementation; broader integration tests required |
| ADR-005 | Use a trusted HTTPS reverse proxy in production and always-secure auth cookies. | Cookie policy CI-verified; loopback host-binding default committed; live edge/network validation pending |
| ADR-006 | Replace startup EnsureCreated/manual schema mutation with versioned EF migrations. | Required; not implemented |
| ADR-007 | Use production-licensed SQL Server edition. | Required; not selected |
| ADR-008 | Harden containers and validate QuestPDF licensing for the intended proprietary internal use. | Required; not complete |

## 10. Known release blockers

1. Compose defaults to SQL Server Developer for development/test; production must set `MSSQL_PID=Express` (only if measured data/workload fit) or a properly licensed `Standard` edition.
2. Startup uses `EnsureCreated` plus hand-written SQL schema changes; no formal EF migration/adoption path exists.
3. Compose now defaults the application host port to 127.0.0.1; the installer applies this default to new and existing `.env` files without overwriting an explicit existing binding. Actual reverse-proxy IP, HTTPS edge enforcement, firewall and the deployed binding have not been validated on jsplserver.
4. Application container drops all Linux capabilities and enables `no-new-privileges`; non-root execution, read-only root filesystem, writable-path review and image pinning still need validation.
5. QuestPDF Community licence eligibility for the intended deployment and final PDF/letterhead fidelity require approval.
6. Audit coverage/transaction consistency, backup/restore, load/resilience and staging acceptance remain incomplete.
7. Legacy HTML output sanitization is present in current controller source; regression tests cover script elements, event handlers, JavaScript URLs and safe formatting (CI run #359). Continue expanding coverage for newly introduced content paths.

## 11. Verification record

- 2026-12-14: .NET 10 project/runtime/workflow changes passed GitHub Actions run #342, including Compose/container smoke test.
- 2026-12-14: `CookieSecurePolicy.Always` passed GitHub Actions run #346, including Compose/container smoke test.
- 2026-12-19: PR #17 merged the Reporting Manager workflow; CI run #466 passed build, policy tests and the SQL Server/Docker Compose end-to-end workflow smoke test.
- 2026-12-19: PR #18 merged the safe updater; CI run #479 passed all nine workflow steps. Loopback-only host binding and CookieSecurePolicy.Always were retained.
- 2026-12-19: PR #19 merged reference-template exactly-once token validation; CI run #480 passed all nine workflow steps.
- 2026-12-19: PR #21 aligned PRD, roadmap and requirements traceability. Repository-level review only; production host/network/database were not inspected.
- 2026-12-19: PR #22 serialized updater runs and restricted updates to the application container; CI run #503 passed all nine workflow steps. No production deployment was performed.
- 2026-12-14: README and deployment guide corrected to describe the one-time setup token and browser-created Superadmin, and to require HTTPS for first-run setup.
- No staging or production-host verification is claimed by this document.


## 12. Approval workflow and numbering boundary

A letter is not an issued company record when it is first saved. The lifecycle is:

`Draft (ReferenceNo = NULL)` → `Pending Approval (ReferenceNo = NULL)` → either `Rejected (ReferenceNo = NULL)` or `Approved (ReferenceNo assigned)` → optionally `Archived`.

The creator's optional `Users.ReportingManagerId` is resolved at submission. The selected approver is copied to `Letters.ApproverUserId` so a later manager-profile change cannot silently redirect or bypass an in-flight approval. When no manager is assigned, the creator is snapshotted as the approver. A manager must be active and hold the `letters.approve` permission; users with `letters.create` also receive approval permission so they can self-approve only when no manager is assigned.

Approval and rejection endpoints authorize the current user against the snapshotted approver ID and the Pending Approval state. Superadmin/Administrator status does not override an assigned manager. The approval inbox is scoped to items explicitly assigned to the current user; this assignment grants only the minimum access needed to review that letter outside normal department/showroom scope. After a decision, the approver can retrieve the final record/PDF for the decision they made.

Reference allocation is performed inside the approval transaction. The counter increment, reference assignment, Approved state and audit event commit together. A unique filtered reference index prevents duplicate issued references. Database constraints require Draft/Pending Approval/Rejected records to have no reference and Approved/Archived records to have one. Rejected letters retain a reason, can be corrected by their creator and must be resubmitted; each resubmission resolves the current manager and creates a new auditable submission event.

The additive startup schema upgrade preserves existing issued references and converts legacy numbered Draft records to Approved. It adds the optional manager/approver/decision columns, relationships, lookup indexes and state/reference constraints. This upgrade path still requires a restored legacy-database rehearsal and staging sign-off before production deployment.
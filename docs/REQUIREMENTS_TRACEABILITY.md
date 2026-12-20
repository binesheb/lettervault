# Requirements Traceability — LetterVault / JCMS

Last reviewed: 2026-12-20  
Source of truth: [PRD v1.2](PRD.md)  
Latest code commit covered by CI: [`2754f9cff715586dffb6817690f99a05107faa85`](https://github.com/binesheb/lettervault/commit/2754f9cff715586dffb6817690f99a05107faa85)  
Verified full CI evidence for this code baseline: [GitHub Actions run #50626458621](https://github.com/binesheb/lettervault/actions/runs/50626458621) — success.

## Verification baseline

The latest workflow completed:
- .NET 10 Release build (0 warnings, 0 errors).
- Direct and transitive NuGet vulnerability audit (no vulnerable packages reported).
- Inline JavaScript syntax checks and Letterhead Studio regression invariants.
- **77 automated tests passed**.
- Bash syntax validation for all deployment/PostgreSQL/audit scripts.
- PostgreSQL init-script permission repair test.
- Docker Compose + PostgreSQL + application smoke test, including schema startup compatibility.

CI evidence is automated evidence only. It does not substitute for business acceptance, staging deployment, browser visual QA, physical print validation, production security review, load testing or disaster-recovery rehearsal.

## Functional requirements

| PRD ID | Requirement | Source implementation | Verification / disposition |
|---|---|---|---|
| FR-001 | Create unnumbered Draft correspondence | `Controllers/LettersController.cs`, `Models/Letter.cs` | Implemented; PostgreSQL workflow smoke test and automated tests pass |
| FR-002 | Allocate unique sequential reference only after approval, scoped by showroom + department + financial year | `Services/ReferenceNumberService.cs`, approval transaction in `LettersController.cs` | Implemented; unit tests and Compose concurrency/approval smoke coverage pass |
| FR-013 | Configure safe prefix, supported tokens, format and sequence padding | `AdminController.cs`, `ReferenceNumberService.cs`, `Views/Admin/Letterhead.cshtml` | Implemented; token/prefix validation tests pass |
| FR-003 | Rich text, Word paste, styling, lists, tables, links and images | `Views/Letters/_Form.cshtml`, `Controllers/LettersController.cs`, `Services/PdfService.cs` | **Partially implemented**: core rich-text sanitization/rendering exists; end-to-end image upload/embedding and safe image persistence are not implemented |
| FR-004 | Shared A4 master artwork, editable showroom placeholders and consistent preview/PDF | `Models/LetterheadPlaceholderLayout.cs`, `_LetterheadLayer.cshtml`, `Letterhead.cshtml`, `PdfService.cs`, snapshot model | Implemented in code with common millimetre geometry and approval snapshots; **100% A4 print-scale comparison and physical stationery acceptance remain open** |
| FR-005 | PDF with letterhead, reference, date, subject, body and page numbers | `Services/PdfService.cs`, `LettersController.cs` | Implemented; PDF generation is exercised by Compose smoke test; QuestPDF licence and print fidelity remain open |
| FR-006 | Archive metadata, content, PDF, creator and timestamps | `LettersController.cs`, `Models/Letter.cs` | Implemented; archive/restore workflow covered by tests/smoke |
| FR-007 | Search by reference, subject, department, creator and date range | `LettersController.cs`, `Views/Letters/Index.cshtml` | Implemented; performance at 100,000 records not tested |
| FR-008 | View, preview, download and print correspondence | `LettersController.cs`, `Views/Letters/Details.cshtml`, `PdfService.cs` | Implemented; authorization and PDF smoke coverage pass |
| FR-009 | Preserve created and last-modified date/user | `Models/Letter.cs`, `LettersController.cs` | Implemented in source; full audit of every update path remains part of acceptance |
| FR-010 | Dashboard totals, period statistics and latest correspondence | `Controllers/DashboardController.cs`, dashboard view | Implemented; reconciliation and performance against production data remain open |
| FR-011 | Local login and future directory integration | `AccountController.cs`, `SetupController.cs`, `Program.cs` | Local authentication, setup token, rate limits and cookie revalidation implemented; external directory integration is V2 |
| FR-012 | User administration, roles, password resets and Reporting Manager assignment | `AdminController.cs`, `PermissionCatalog.cs`, `ActiveUserCookieEvents.cs` | Implemented; 77 tests and CI policy/smoke checks pass. Full authenticated negative-route matrix remains open |
| FR-014 | Manager approval or self-approval only when no manager assigned | `LettersController.cs`, `ApprovalPolicy.cs` | Implemented; workflow smoke and policy tests pass |
| FR-015 | Rejection requires reason; correction/resubmission remains unnumbered | `LettersController.cs`, approval workflow views | Implemented; workflow tests/smoke pass |
| FR-016 | Approval, reference allocation and approval audit event are atomic | `LettersController.cs`, `ReferenceNumberService.cs`, `AuditService.cs` | Implemented in the approval transaction; administrative audit failure-injection and completeness checks remain open |

## Authorization and data-scope traceability

| Rule | Implementation | Verification / disposition |
|---|---|---|
| Superadmin global scope | `LetterAccessService.cs`, Superadmin policy in `PermissionCatalog.cs` | CI policy/smoke coverage |
| Other users: own letters OR department AND showroom intersection | `LetterAccessPolicy.cs`, `LetterAccessService.cs` | Unit/policy tests |
| Administrator cannot bypass all scope; narrow legacy exception for letters without showroom metadata | `LetterAccessService.cs`, `LetterAccessPolicy.cs` | Regression tests |
| User/ReadOnly require assignments; custom roles require scope only when granted correspondence permissions | `PermissionCatalog.RequiresOrganizationScope`, `AdminController.cs` | Unit tests; controller acceptance remains in access-control test plan |
| Master names cannot be renamed/deactivated while historical letters reference them | `AdminController.cs` | Server-side guard; test-plan acceptance remains open |
| Settings-only users can read artwork but cannot save shared layout | `letterhead.artwork.view` policy, Superadmin-only Letterhead POST | Source and CI authorization tests; dedicated negative-route acceptance remains open |
| Password reset invalidates stale authentication cookies | `PasswordVersion.cs`, `AccountController.cs`, `ActiveUserCookieEvents.cs` | Fingerprint unit test; full existing-cookie integration test remains open |

## Non-functional requirements and release gates

| PRD target | Current state | Remaining evidence |
|---|---|---|
| Create < 2s, search < 3s, PDF < 5s | Not measured under representative load | Repeatable performance test |
| 99% availability | Not measured | Staging/production uptime and resilience evidence |
| 100 concurrent users / 100,000 documents | Not demonstrated | Load and database query/index tuning |
| HTTPS mandatory for production | Installer intentionally supports trusted-LAN HTTP on all host interfaces | Firewall restriction, HTTPS reverse proxy, trusted-proxy validation |
| BCrypt password hashing | Implemented | Periodic security review |
| Audit trail for all material activities | Core events recorded and module-classified | Full operation coverage, atomicity/failure-injection and retention review |
| No public database/PDF storage | PostgreSQL is private to Compose; PDFs are stored in a persistent private volume | Production firewall and backup/restore validation |
| Backups and disaster recovery | Three persistent volumes are documented | Coordinated PostgreSQL/PDF/branding backup and tested restore |
| Legal/licence compliance | NuGet audit passed; QuestPDF commercial eligibility not decided | Legal review and licence sign-off |

## Operational and release notes

- PostgreSQL is the current supported database. SQL Server data import is not part of this clean-install conversion.
- `install.sh` preserves existing data; `reinstall.sh` is destructive and requires the exact confirmation phrase.
- `update.sh` fast-forwards `main`, rebuilds the app and preserves volumes; automatic rollback is not implemented.
- The obsolete SQL Server-only operational preflight script has been removed.
- See [Implementation Status](IMPLEMENTATION_STATUS.md), [Deployment](DEPLOYMENT.md), [Access Control Test Plan](ACCESS_CONTROL_TEST_PLAN.md), [Letterhead Studio](LETTERHEAD-STUDIO.md) and [Reporting Manager Workflow](REPORTING-MANAGER-APPROVAL-WORKFLOW.md) for current release gates.

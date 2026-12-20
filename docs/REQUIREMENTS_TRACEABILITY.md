# Requirements traceability — LetterVault / JCMS

Last reviewed: 2026-12-20  
Source of truth: [PRD v1.2](PRD.md)  
Latest code commit under verification: [11ebc6b65bb2b60cb70465879722587bc1ec4b57](https://github.com/binesheb/lettervault/commit/11ebc6b65bb2b60cb70465879722587bc1ec4b57)  
Latest full workflow: [GitHub Actions #50631353730](https://github.com/binesheb/lettervault/actions/runs/50631353730)

## Functional requirements

| PRD ID | Requirement | Implementation | Evidence / remaining acceptance |
|---|---|---|---|
| FR-001 | Create unnumbered Draft correspondence | LettersController and Letter model | Automated tests and PostgreSQL smoke |
| FR-002 | Allocate unique reference only after approval, scoped by showroom + department + financial year | ReferenceNumberService and approval transaction | Unit and sequential/concurrent PostgreSQL smoke |
| FR-003 | Rich-text editing, Word paste, styling, lists, tables, links and images | CKEditor upload adapter, ContentImageStorage, LetterContentSanitizer and PdfService | PNG/JPEG upload/retrieval and PDF embedding tested in CI; CKEditor licensing decision remains open |
| FR-004 | Shared A4 master artwork, editable showroom placeholders and consistent preview/PDF | Placeholder layout, shared layer, Letterhead Studio, PDF renderer and approval snapshots | Browser/PDF geometry and A4 page-size checks in CI; physical stationery and long/multi-page print calibration remain open |
| FR-005 | Approved PDF with letterhead, reference, date, subject, body and page numbers | PdfService and approved snapshots | PDF generation, text extraction, image embedding and persistent restore tested; QuestPDF licence and print acceptance remain open |
| FR-006 | Archive metadata, content, PDF, creator and timestamps | LettersController and Letter model | Workflow tests and PostgreSQL smoke |
| FR-007 | Search by reference, subject, department, creator and date | LettersController.Index | Functional tests; large-data latency not measured |
| FR-008 | View, preview, download and print correspondence | Letter views, controller and PDF service | Authorization and PDF smoke |
| FR-009 | Preserve created/modified date and user | Letter model and controller update paths | Implemented; audit every update path during business acceptance |
| FR-010 | Dashboard totals, period statistics and latest correspondence | Dashboard controller/view | Implemented; production-scale performance not measured |
| FR-011 | Local login and future directory integration | Account/setup controllers and cookie events | Local authentication/setup implemented; external directory remains V2 |
| FR-012 | User administration, roles, password resets and reporting-manager assignment | Admin controller and permission catalog | Policy tests, session invalidation and PostgreSQL smoke; full negative-route matrix remains |
| FR-013 | Configure safe reference prefix, tokens and sequence padding | Admin controller and reference service | Validation tests and CI smoke |
| FR-014 | Manager approval or permitted self-approval | Approval policy and LettersController | Workflow/policy tests |
| FR-015 | Rejection reason and correction/resubmission without reference allocation | LettersController and approval views | Workflow tests |
| FR-016 | Atomic approval, reference allocation and approval audit | Approval transaction, reference service and audit service | Approval smoke; full administrative audit failure-injection remains open |

## Authorization and security

| Control | Implementation | Evidence / remaining acceptance |
|---|---|---|
| Superadmin global scope | Access service and permission catalog | Policy and PostgreSQL smoke |
| Other users: own letters OR department AND showroom intersection | Access policy/service | Unit and integration tests |
| Administrator exception only for legacy records without showroom metadata | Access service/policy | Regression tests |
| Custom correspondence roles require organization assignments | Permission catalog and Admin controller | Unit tests |
| Stale sessions invalidated after password reset/role changes | Password-version claim and cookie revalidation | Unit tests; full existing-cookie integration acceptance remains |
| Private uploaded images | User-prefixed filenames, scoped GET, shared sanitizer and private volume | Upload/retrieval/PDF/restore smoke |
| Non-root application container | UID 1654, capabilities dropped, no-new-privileges | Compose smoke and volume ownership checks |
| Supply-chain baseline | NuGet audit, immutable Node 24-compatible action SHAs, Bootstrap SRI | CI checks; CKEditor CDN integrity/licensing remains a review item |

## Non-functional requirements and release gates

| PRD target | Current evidence | Remaining work |
|---|---|---|
| Create <2s, search <3s, PDF <5s | k6 100-VU harness and 100k seed/cleanup scripts exist | Run on representative staging hardware and record results |
| 100 concurrent users / 100,000 documents | Disposable dataset generator and ramp test | Actual capacity run not completed |
| 99% availability | Not measured | Production monitoring and observation period |
| HTTPS mandatory | Nginx TLS example, loopback binding and trusted-proxy guidance | Configure real domain/certificates/firewall and verify externally |
| Backup/restore | Coordinated backup/restore tested in disposable CI; includes DB, PDFs/images, branding and .env | Encrypted off-host copy and real-host recovery rehearsal |
| Audit trail | Core workflow, setup, user/security and settings events | Full admin-operation coverage and failure-injection review |
| Legal/licence compliance | Explicit QuestPDF startup selection; CKEditor licence documented | Legal entity must select QuestPDF tier and resolve CKEditor GPL/commercial distribution |
| Print fidelity | PDF A4 dimensions and embedded images checked in CI | Physical A4 output and long/multi-page calibration |

## Deployment boundary

- PostgreSQL is the supported database; SQL Server import is not included.
- update.sh preserves database/file volumes and creates a pre-update backup. First upgrade from an older checkout requires a code-only git pull before the new updater is available.
- reinstall.sh is destructive and is not an update mechanism.
- Production host, firewall, TLS, monitoring and physical printing have not been changed or certified by CI.

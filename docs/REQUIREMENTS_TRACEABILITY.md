# LetterVault requirements traceability

**Status:** Current repository-level mapping  
**Last reviewed:** 2026-12-19  
**Authoritative requirement source:** [PRD](PRD.md)  
**Implementation status:** [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md)  
**Current architecture:** [ARCHITECTURE.md](ARCHITECTURE.md)

This matrix links the PRD to current source and verification evidence. It does not claim staging or production acceptance. A CI pass proves only the scenarios exercised by that workflow on the recorded commit.

| Requirement | Primary implementation evidence | Verification evidence | Current disposition |
|---|---|---|---|
| FR-001 — create unnumbered drafts | `Controllers/LettersController.cs`, `Models/Letter.cs` | PR #17 CI smoke test #466 exercises draft creation and edit | Implemented; CI-tested |
| FR-002 — allocate scoped reference after approval | `Services/ReferenceNumberService.cs`, `Controllers/LettersController.cs`, `Models/LetterReferenceCounter.cs` | `tests/LetterVault.Tests/ReferenceNumberServiceTests.cs`; PR #17 CI smoke test #466 exercises sequential/concurrent approval numbering | Implemented; CI-tested |
| FR-003 — rich-text authoring | `Views/Letters/_Form.cshtml`, `Views/Letters/Create.cshtml`, `Services/PdfService.cs` | CI smoke test generates PDFs; visual fidelity and full editor acceptance remain open | Partially implemented |
| FR-004 — managed stationery | `Models/LetterHead.cs`, `Views/Admin/Letterhead.cshtml`, `Services/PdfService.cs` | Source and generated-PDF smoke evidence; business-approved stationery comparison outstanding | Partially implemented |
| FR-005 — PDF output | `Services/PdfService.cs` | PR #17 CI smoke test #466 generates and retrieves approved-letter PDFs | Generation tested; print fidelity/licensing open |
| FR-006 — archive metadata and files | `Controllers/LettersController.cs`, `Models/Letter.cs`, persistent PDF volume in `docker-compose.yml` | PR #17 CI smoke test #466 covers archive/restore and PDF workflow | Implemented; CI-tested |
| FR-007 — correspondence search | `Controllers/LettersController.cs` (`Index`) | Source review; performance and complete query acceptance not measured | Implemented; performance unverified |
| FR-008 — view, download and print | `Controllers/LettersController.cs`, `Services/PdfService.cs`, `Views/Letters/Details.cshtml` | PR #17 CI smoke test #466 exercises scoped details and PDF access | Implemented; CI-tested |
| FR-009 — created/modified metadata | `Models/Letter.cs`, `Controllers/LettersController.cs` | Source review; dedicated timestamp acceptance not separately reported | Implemented; targeted verification open |
| FR-010 — dashboard metrics | `Controllers/DashboardController.cs`, `Views/Dashboard/Index.cshtml` | PR #17 CI smoke test #466 exercises pending approval count; full metric reconciliation not separately reported | Implemented; targeted verification open |
| FR-011 — local authentication | `Controllers/AccountController.cs`, `Program.cs`, `Services/ActiveUserCookieEvents.cs` | CI login/cookie checks; staging identity and session acceptance outstanding | Implemented; staging unverified |
| FR-012 — user, role and manager administration | `Controllers/AdminController.cs`, `Models/AppUser.cs`, `Services/PermissionCatalog.cs`, `Services/ApprovalPolicy.cs` | `ApprovalPolicyTests.cs`, `PermissionCatalogTests.cs`; PR #17 CI smoke test #466 | Implemented; CI-tested |
| FR-013 — Superadmin-configurable reference template | `Models/LetterHead.cs`, `Services/ReferenceNumberService.cs`, `Views/Admin/Letterhead.cshtml` | `ReferenceNumberServiceTests.cs`; PR #19 and CI run #480 verify exactly-once token validation | Implemented; CI-tested |
| FR-014 — optional Reporting Manager routing | `Services/ApprovalPolicy.cs`, `Controllers/LettersController.cs`, `Controllers/AdminController.cs` | `ApprovalPolicyTests.cs`; PR #17 CI smoke test #466 | Implemented on main; CI-tested |
| FR-015 — rejection reason and resubmission | `Controllers/LettersController.cs`, `Views/Letters/Details.cshtml` | PR #17 CI smoke test #466 covers rejection, correction and resubmission | Implemented; CI-tested |
| FR-016 — atomic approval, numbering and audit | `Controllers/LettersController.cs`, `Services/ReferenceNumberService.cs`, `Services/AuditService.cs` | PR #17 CI smoke test #466 covers approval and concurrent numbering | Implemented; CI-tested |

## Non-functional requirements and release gates

| Area | Current evidence | Remaining acceptance |
|---|---|---|
| Authentication/session security | BCrypt; HttpOnly, SameSite=Lax and Secure authentication cookie; active-user revalidation | HTTPS edge, trusted-proxy and spoofing tests on staging |
| Authorization | Server-side permission policies and department AND showroom scope | Full authenticated MVC negative-route matrix and business acceptance |
| Database lifecycle | PostgreSQL 18; versioned initial EF Core migration; startup uses MigrateAsync | CI PostgreSQL migration/concurrency smoke test; backup/restore and staging acceptance remain open |
| Data protection | PostgreSQL, PDF and branding use separate persistent volumes; database port is not published | Tested consistent backup/restore and recovery objectives |
| Database transport | PostgreSQL is private to the Compose network; app uses a dedicated non-superuser role | TLS/network controls for the actual deployment topology and staging verification |
| PDF/stationery | QuestPDF generation and sanitised content rendering | Legal licence eligibility, approved stationery comparison and print fidelity |
| Performance/capacity | PRD targets are documented | Load test for 100 concurrent users/100,000 documents and response-time objectives |
| Operations | Installer, safe updater and Docker Compose configuration | Staging deployment, monitoring, rollback and disaster-recovery rehearsal |

## Change control

- Update this matrix when a PRD requirement changes or implementation evidence moves.
- Link tests and CI runs to the exact commit; do not carry forward historical CI results as proof for a later commit.
- Mark a requirement accepted only after the relevant business and operational acceptance has been recorded.
- Keep deployment observations separate from repository source evidence.

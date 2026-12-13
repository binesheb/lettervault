# Requirements traceability — LetterVault

Last reviewed: 2026-12-13  
PRD baseline: [PRD.md](PRD.md) v2.0  
Repository baseline: `main` at `f2deab1db3a4c7856c471726bfd2291f56aec810`

This matrix links product requirements to current repository evidence. “Implemented” means source code exists; it does not imply production acceptance. “Partial” means the feature exists but misses part of the requirement or lacks required validation. “Not verified” means evidence was not established by this review.

## Status definitions

- **Implemented:** code and relevant test/document evidence are present.
- **Partial:** some implementation exists, but acceptance requirements are incomplete.
- **Not implemented:** no implementation evidence identified.
- **Not verified:** repository evidence alone cannot establish the result.
- **Decision required:** business policy is not yet approved.

## Functional traceability

| Requirement group | Current evidence | Status | Remaining evidence / action |
|---|---|---|---|
| FR-AUTH-001–003: local login/session | Cookie authentication, AccountController, BCrypt | Partial | Verify logout, expiry, secure cookie settings and session revocation end-to-end |
| FR-AUTH-004–005: user administration | AdminController user creation and active toggle | Implemented, basic | Integration tests and admin workflow acceptance |
| FR-AUTH-006: reset invalidates sessions | Password reset exists; no complete session-version proof in reviewed baseline | Not verified | Add security-stamp/session-version mechanism and integration test |
| FR-AUTH-007: server-side permission enforcement | Authorize attributes and LetterAccessService | Implemented, needs integration acceptance | Run ACCESS_CONTROL_TEST_PLAN.md against deployed SQL/app |
| FR-AUTH-008: abuse controls | IP-based login fixed-window rate limit | Partial | Test real proxy/client IP behaviour; account-level monitoring and alerting |
| FR-ORG-001–002: departments/showrooms | Department, Showroom and Admin management | Implemented, basic | Validate deactivate/reactivate and historical records |
| FR-ORG-003–007: multiple assignments and legacy handling | UserDepartment/UserShowroom, scoped access and legacy restrictions | Implemented, needs acceptance | Complete all access and assignment-revocation scenarios |
| FR-LET-001–002: create/classify | LettersController validates assigned department and showroom | Implemented | HTTP integration tests |
| FR-LET-003–004: unique immutable references | ReferenceNumberService, serializable counter, unique index | Implemented for current calendar-year policy | Concurrent SQL test; validate format change and failed-save gap behaviour |
| FR-LET-005–006: edit and metadata | LettersController and Letter model | Implemented, basic | Test creator/admin boundaries and audit consistency |
| FR-LET-007/010: preserve content and PDF | SQL letter record and private PDF volume | Partial | Failure handling, version/replacement semantics and restore tests |
| FR-LET-008–009: archive/restore | Admin-only actions and list filters | Implemented, basic | Test audit, scope and archive-state edge cases |
| FR-DOC-001–004: rich authoring | CKEditor integration and sanitised HTML | Partial | Full formatting, Word-paste and content acceptance tests |
| FR-DOC-005–006: central stationery | Admin letterhead/header/footer and logo upload | Partial | Approved stationery design and role tests |
| FR-DOC-007: A4 preview | Preview implementation in letter creation UI | Implemented, visual validation pending | Compare preview to generated PDF |
| FR-DOC-008–010: PDF fidelity/safety | QuestPDF, HtmlSanitizer, local/data image resolution | Partial | Tables, images, page breaks, fonts, malicious content and print acceptance |
| FR-REG-001–007: register/search/scope | Server-side filtering, pagination and scoped queries | Implemented, basic | Search correctness, counts, direct URL and load tests |
| FR-AUD-001–003: business/admin audit | AuditService and event writes for several operations | Partial | Confirm all admin/assignment/numbering changes are captured |
| FR-AUD-004–007: security audit and retention | Limited audit page/service | Not implemented/partial | Login events, append-only controls, retention, export and review process |

## Non-functional traceability

| Area | Current evidence | Status | Required next step |
|---|---|---|---|
| Password storage | BCrypt package and password hashing | Implemented | Verify work factor and reset/session behaviour |
| HTTPS and secure cookies | HSTS outside development; cookie SecurePolicy SameAsRequest | Partial | Enforce HTTPS at trusted proxy and verify Secure cookies in production |
| CSRF | Anti-forgery attributes on state-changing MVC actions | Implemented, needs route review | Review every POST/action and test |
| Private PDF storage | PDF path under App_Data volume outside wwwroot | Implemented, needs deployment check | Confirm no static exposure and test authorisation |
| Database exposure | SQL Server service has no published host port in Compose | Implemented in Compose | Verify host firewall and runtime network |
| Database schema lifecycle | EnsureCreated plus additive raw SQL bootstrap | Not production-ready | Design and test EF Core migrations/adoption |
| SQL licensing | Compose uses SQL Server Developer edition | Not production-ready | Select and license production edition |
| Backup/restore | Three persistent volumes documented | Not verified | Implement consistent backups and rehearse restoration |
| CI | GitHub Actions workflow exists | Implemented, scope limited | Confirm current run; add integration, migration and security tests |
| Deployment | Installer and deployment documentation | Not production-certified | Validate on jsplserver; resolve deployment PR and release controls |
| Capacity/performance | Targets specified in PRD | Not verified | Load test 100 concurrent / 100k records |
| Licensing | QuestPDF and CKEditor dependencies | Decision required | Review commercial/production eligibility |

## Business decisions still open

1. Calendar year versus April–March financial year.
2. Organisation-wide counter versus showroom/department-specific counters.
3. Whether gaps in numbering are acceptable.
4. Whether correspondence needs Draft, Approved, Issued, Sent and Cancelled states.
5. Whether approval, signatures, email dispatch or QR verification are required.
6. Audit retention and legal records policy.
7. Approved stationery artwork and acceptance owner.
8. RPO/RTO targets and backup frequency.

Do not implement the open numbering proposal as an approved requirement until the product owner resolves items 1–3.

## Evidence update procedure

For each status change:
1. Identify the PRD requirement ID.
2. Link the implementation file(s), test(s) and pull request/commit.
3. State exactly what was tested and the result.
4. Distinguish unit tests, integration tests, manual acceptance and production verification.
5. Update this matrix and IMPLEMENTATION_STATUS.md in the same change when appropriate.
6. Never label a requirement production-accepted based only on a successful compile or container startup.

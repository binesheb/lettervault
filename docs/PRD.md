# Product Requirements Document — LetterVault / JCMS

- Product: LetterVault
- Formal system name: Jayalakshmi Correspondence Management System (JCMS)
- Organisation: Jayalakshmi Silks Pvt Ltd
- PRD version: 1.2
- Target: Internal web application on jsplserver (Ubuntu Server)

## 1. Purpose
Centralise the creation, numbering, PDF generation, archiving and retrieval of official company correspondence using approved company letterheads.

## 2. Business outcomes
- One centrally managed approved letterhead with an A4 master artwork, editable showroom placeholders and consistent rendering across browser preview, approval, print and PDF.
- Unique sequential references scoped by showroom, department and financial year (April–March), using an administrator-configurable format. Default: `JSPL/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}` with a six-digit sequence.
- Rich-text letter creation and editing.
- Print-ready PDF generation.
- Central archive and fast retrieval.
- Role-based access and an auditable history.
- Controlled approval before issue, with optional Reporting Manager routing and auditable self-approval when no manager is assigned.
- Architecture that can later support signatures, QR verification and integrations.

## 3. Version 1 scope
### Included
- Create and edit correspondence.
- Reference numbering only after successful approval; drafts and pending/rejected letters remain unnumbered.
- Optional Reporting Manager approval workflow.
- Rich-text content entry.
- PDF generation and storage.
- Letterhead header/footer configuration.
- Archive, search, view, download and print.
- Dashboard statistics and recent correspondence.
- Local authentication, user administration and roles.
- Audit logging.
- Docker deployment on Ubuntu.

### Excluded from V1
Digital signatures, email integration, external sharing, OCR, employee/vendor integration and AI-generated content.

## 4. Roles
- Superadmin: global access across showrooms/departments; controls role permission sets and Superadmin governance.
- Administrator: administrative capabilities explicitly granted by the configured role; remains subject to assigned department/showroom scope unless separately granted Superadmin status.
- User: create and edit permitted drafts, submit letters for approval, approve their own letters only when no Reporting Manager is assigned, and search/download within assigned scope.
- ReadOnly: view and download correspondence within assigned scope; no create/edit actions.
- Custom roles: Superadmin may define roles from the approved permission catalog. Non-Superadmin administrators may assign only permission sets contained within their own; custom roles with correspondence permissions require an active department and showroom scope.

### 4.1 Letter visibility and scope authorization

- Superadmin can view all letters.
- Every non-Superadmin user, including Administrator-profile users, can view their own letters plus letters where BOTH the letter department and showroom are in the user's active assignments.
- Department-only or showroom-only matches do not grant access.
- Unauthorized letter detail and PDF requests return 404.
- Dashboard totals, archive listing, search results, counts and pagination use the same server-side scope.
- User and ReadOnly accounts require at least one active department and one active showroom assignment. Custom roles that include correspondence permissions also require at least one active department and one active showroom assignment; custom roles without correspondence access do not.
- Department and showroom names are retained as correspondence scope values. Once a name is referenced by letters, it cannot be renamed or deactivated; create a new master record for future correspondence so historical scope and issued references remain stable.
- Existing letters with no showroom metadata are visible only to their creator and Administrators until reviewed and assigned.

## 5. Functional requirements
| ID | Requirement |
|---|---|
| FR-001 | Create correspondence as an unnumbered Draft with date, required department, subject and body. |
| FR-002 | Allocate a unique sequential reference only after successful approval. The sequence is independent for each showroom + department + financial-year combination, with the financial year derived from the letter date (1 April–31 March). Default template: `JSPL/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}`; default prefix `JSPL`, six-digit sequence. Existing references remain immutable. |
| FR-013 | Superadmin can configure the reference prefix, token order/separators and sequence padding. Supported tokens are `{PREFIX}`, `{SHOWROOM}`, `{DEPARTMENT}`, `{YEAR}` and `{SEQ}`; each supported token must appear exactly once. Prefix is limited to 1–20 alphanumeric, hyphen or underscore characters; format literals are restricted to alphanumeric characters and safe separators (`/`, `-`, `_`, `.`). Existing references remain immutable when settings change. |
| FR-003 | Rich-text editor: Word paste, font styling, bold, italic, underline, alignment, lists, tables, links and images. Images are uploaded as PNG/JPEG (maximum 5 MB), stored in private persistent storage and rendered in approved PDFs. |
| FR-004 | Superadmin-managed shared A4 master artwork and showroom placeholders; users cannot alter approved stationery. The same master is used in create/edit/review previews and issued PDFs. |
| FR-005 | PDF includes letterhead, reference, date, subject, body and page numbers. |
| FR-006 | Archive letter metadata, content, PDF, creator and timestamps. |
| FR-007 | Search by reference, subject, department, creator and date range. |
| FR-008 | View, preview, download and print correspondence. |
| FR-009 | Preserve created date and record last-modified date/user. |
| FR-010 | Dashboard totals, today, month, year and latest 20 letters. |
| FR-011 | Local login; future Entra ID / Active Directory support. |
| FR-012 | Admin can create/disable users, reset passwords, assign roles and optionally assign an active Reporting Manager. Self-reporting and circular reporting are prohibited. |
| FR-014 | A letter is saved as Draft without a reference number. Submission routes it to the creator's active Reporting Manager when assigned; only that manager may approve/reject. If no Reporting Manager is assigned, the creator may approve their own draft. |
| FR-015 | Rejection requires a reason, returns the letter to the creator for correction and resubmission, and never allocates a reference number. |
| FR-016 | Successful approval, reference allocation and approval audit event are atomic. Existing issued references remain unchanged. |

## 6. Non-functional requirements
- Target response times: create under 2 seconds, search under 3 seconds, PDF under 5 seconds.
- Availability target: 99%.
- Capacity target: 100 concurrent users and 100,000 documents.
- HTTPS mandatory for production.
- BCrypt password hashing.
- Audit trail for all material activities.
- No public exposure of database or private PDF storage.
- Coordinated backup and restore for PostgreSQL, correspondence PDFs, uploaded content images and branding.
- Production PDF generation must use a QuestPDF licence confirmed for the deploying legal entity; Community eligibility must not be assumed.
- Production editor distribution must comply with CKEditor 5 GPL-2.0-or-later terms or use an appropriate commercial licence; the product must not assume that a public source repository alone establishes compliance.

## 7. Technology direction
- ASP.NET Core 10 LTS MVC
- Entity Framework Core 10
- PostgreSQL 18 using Npgsql EF Core provider (fresh-install baseline; SQL Server data import is out of scope)
- Bootstrap 5 and a rich-text editor
- QuestPDF (explicit Community / Professional / Enterprise licence selection; legal eligibility is a deployment gate)
- Docker on Ubuntu 26.04 LTS

See [the current-state architecture and operational trust boundaries](ARCHITECTURE.md).

## 8. Future roadmap
- V2: multiple letterheads, QR verification and email dispatch. Showroom/department/financial-year numbering is part of the current V1 baseline.
- V3: employee/vendor integration, digital signatures, template library and API integrations.

## 9. Acceptance criteria

See the [requirements traceability matrix](REQUIREMENTS_TRACEABILITY.md) for source and test evidence, current implementation disposition and remaining acceptance gates.
Users can create and save drafts without consuming a reference number; letters are approved by the assigned Reporting Manager or self-approved only when no manager is assigned; each successfully approved letter receives exactly one unique reference; correspondence and PDFs are centrally retained; archive searches return the right letter quickly; output matches approved stationery; and creation, submission, decisions, numbering and manager assignment changes are auditable. See [Reporting Manager Approval Workflow](REPORTING-MANAGER-APPROVAL-WORKFLOW.md) for detailed state, authorization, migration and acceptance requirements.

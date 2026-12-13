# Product Requirements Document (PRD)
## LetterVault — Jayalakshmi Correspondence Management System (JCMS)

| Field | Value |
|---|---|
| Product | LetterVault |
| Formal system name | Jayalakshmi Correspondence Management System (JCMS) |
| Product owner | Jayalakshmi Silks Pvt Ltd |
| Document owner | Product / Engineering |
| PRD version | 2.0 |
| Status | Baseline requirements; production acceptance pending |
| Last reviewed | 2026-12-13 |
| Repository baseline | `main` at `f2deab1db3a4c7856c471726bfd2291f56aec810` |
| Primary deployment target | JSPL server (jsplserver), Ubuntu Linux |
| Primary users | Corporate office, departments and showroom users |

> **Document authority:** This PRD defines product intent and acceptance criteria. It does not claim every requirement is implemented. Current implementation evidence and delivery state are maintained separately in [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md) and [REQUIREMENTS_TRACEABILITY.md](REQUIREMENTS_TRACEABILITY.md). If code and this PRD differ, treat the difference as a gap or a decision requiring approval—not as an undocumented change to the requirement.

---

## 1. Executive summary

LetterVault is the centralised, internal correspondence management system for Jayalakshmi Silks Pvt Ltd. It is intended to replace disconnected document preparation and filing practices with a controlled workflow for creating, identifying, storing, finding, viewing, downloading, printing and archiving official company correspondence.

The system must support a multi-department and multi-showroom organisation. It must protect correspondence through server-side access controls, retain the document and its metadata, generate consistent PDF output using company-approved stationery, and provide an accountable history of material actions.

The first release is a correspondence register and document-generation system. It is **not** an approval workflow, e-signature platform, email gateway, records-retention engine or general-purpose document editor. Those capabilities require separate product decisions and acceptance criteria before implementation.

## 2. Problem statement

Official correspondence can be created and retained across individual computers, email accounts and departmental folders. This makes it difficult to guarantee consistent reference numbering, approved stationery, controlled access, central retrieval and reliable historical records.

LetterVault addresses these problems by providing:
- A single application and central correspondence register.
- A controlled reference-number allocation process.
- Department and showroom classification.
- User-specific access to correspondence.
- Centrally generated and retained PDF copies.
- Search, archive and retrieval facilities.
- Administrative configuration and audit evidence.

## 3. Product goals and success measures

### 3.1 Goals

1. Establish one authoritative register for correspondence created in LetterVault.
2. Give each saved letter a unique, immutable reference number.
3. Ensure users can access only correspondence permitted by their role and organisational assignments.
4. Produce legible, consistent PDFs that conform to the approved corporate stationery.
5. Preserve correspondence metadata, content and generated files across application upgrades and server restarts.
6. Make correspondence searchable and retrievable without relying on an individual employee's device.
7. Record who performed important actions and when.
8. Support maintainable, testable and recoverable operation on the company's Linux infrastructure.

### 3.2 Proposed service-level and capacity targets

These are target requirements, not measured performance claims. They must be validated under a representative workload before production acceptance.

| Measure | Target |
|---|---|
| Availability | 99% monthly, excluding approved maintenance |
| Concurrent authenticated users | 100 |
| Correspondence records | 100,000 |
| Search response | 95th percentile under 3 seconds |
| Save operation | 95th percentile under 2 seconds, excluding exceptional infrastructure delay |
| PDF generation | 95th percentile under 5 seconds for an agreed standard document |
| Recovery point objective (RPO) | Proposed: no more than 24 hours; business owner to approve |
| Recovery time objective (RTO) | Proposed: restore core service within 8 hours; business owner to approve |

Performance measurements must state the test data volume, document complexity, concurrency, infrastructure specification and percentile. Averages alone are insufficient.

## 4. Users, roles and organisational model

### 4.1 User types

- **Administrator:** manages users, role assignments, departments, showrooms and company letterhead/numbering settings; can access all correspondence and perform administrative archive actions.
- **User:** creates correspondence, edits their own eligible non-archived correspondence, and accesses correspondence allowed by ownership or assigned organisational scope.
- **ReadOnly:** views and downloads correspondence within their allowed scope; cannot create, edit, archive or restore correspondence.

The application also supports named roles mapped to permission profiles. The permission profile—not the display name of a custom role—must determine effective permissions. Any future permission profile must be documented and tested before use.

### 4.2 Organisational entities

- **Department:** an active company department used to classify correspondence and assign user scope.
- **Showroom:** an active company showroom or office location used to classify correspondence and assign user scope.
- **User assignment:** one user may be assigned to multiple active departments and multiple active showrooms.
- **Correspondence:** each new letter must be associated with one department and one showroom.

### 4.3 Authorisation policy

The following policy is mandatory for non-administrators:

`CanAccess(letter, user) = OwnLetter OR (AssignedDepartment AND AssignedShowroom)`

In words:
1. A user may access a letter they created, subject to account and role permissions.
2. A user may access another user's letter only when the letter's department **and** showroom both match the user's active assignments.
3. A department match alone does not grant access.
4. A showroom match alone does not grant access.
5. Administrators may access all letters.
6. ReadOnly users may not create, edit, archive or restore letters.
7. A normal User may create letters and edit their own eligible letters; they may not archive or restore letters.
8. Inactive users, inactive assignments and inactive organisational entities must not grant shared-scope access.
9. A disabled account or changed permission profile must not retain stale permissions through an existing authentication cookie.

The same access scope must be applied before list filtering, search, counts, pagination, dashboard statistics, details and PDF generation/download. An unknown record and a record outside the user's scope should not be distinguishable through an identifier-based endpoint; return the same not-found response.

**Legacy data:** records that lack showroom classification must not be assigned to a showroom by guesswork. Until reviewed and classified by an authorised administrator, access is restricted to the creator and Administrators.

See [ACCESS_CONTROL_TEST_PLAN.md](ACCESS_CONTROL_TEST_PLAN.md) for mandatory test cases.

## 5. Product scope

### 5.1 Release 1 — Correspondence register and PDF archive

Release 1 includes:
- Local user authentication and sign-out.
- User administration, account activation/deactivation and password reset.
- Role and permission-profile assignment.
- Department and showroom administration.
- Multiple department and showroom assignments per user.
- Correspondence creation and editing.
- Automatic reference-number allocation.
- Administrator-controlled company identity and letterhead settings.
- Rich-text authoring for supported content elements.
- PDF generation and private file storage.
- Correspondence listing, search, filters and pagination.
- Correspondence details, PDF viewing/download and printing.
- Archive and restore controls for Administrators.
- Dashboard summaries and recent correspondence.
- Audit records for material actions.
- Docker-based deployment and persistent data volumes.
- Documented backup, restore, upgrade and operational procedures.

### 5.2 Explicitly out of scope for Release 1

Unless approved through a PRD change, Release 1 does not include:
- Multi-stage drafting, review or approval workflow.
- Digital or legally binding electronic signatures.
- Email sending, inbound email capture or mailbox integration.
- External/public document sharing or public verification links.
- QR-code verification.
- OCR or scanning workflows.
- AI drafting, summarisation or classification.
- Employee, vendor, ERP, HRMS or POS integration.
- Mobile-native applications or offline editing.
- Automated legal retention/destruction schedules.
- Advanced template marketplace or user-defined document templates.
- Financial-year, showroom-specific or department-specific numbering sequences.

Items in this list may be considered for later releases, but must not be treated as committed functionality.

## 6. Functional requirements

Priority definitions: **P0** = mandatory for safe Release 1; **P1** = required for a complete operational release; **P2** = enhancement. Status is maintained in the traceability document, not inferred from priority.

### 6.1 Authentication and user administration

| ID | Requirement | Priority |
|---|---|---|
| FR-AUTH-001 | Authenticate users using individually assigned credentials. | P0 |
| FR-AUTH-002 | Store passwords using an approved one-way password hash; never store plaintext passwords. | P0 |
| FR-AUTH-003 | Support sign-out and expiring authenticated sessions. | P0 |
| FR-AUTH-004 | Administrators can create users and assign an active permission profile. | P0 |
| FR-AUTH-005 | Administrators can activate and deactivate user accounts. | P0 |
| FR-AUTH-006 | Administrators can reset a user's password; reset must invalidate existing sessions. | P0 |
| FR-AUTH-007 | Enforce permissions on the server for every protected endpoint and operation. | P0 |
| FR-AUTH-008 | Apply login abuse controls, monitoring and safe error responses. | P1 |
| FR-AUTH-009 | Keep authentication extensible for a future enterprise identity provider; external SSO is not Release 1 scope. | P2 |

### 6.2 Organisation and access assignments

| ID | Requirement | Priority |
|---|---|---|
| FR-ORG-001 | Administrators can create, edit, activate and deactivate departments. | P0 |
| FR-ORG-002 | Administrators can create, edit, activate and deactivate showrooms. | P0 |
| FR-ORG-003 | A user can have multiple active department assignments. | P0 |
| FR-ORG-004 | A user can have multiple active showroom assignments. | P0 |
| FR-ORG-005 | User and ReadOnly accounts must have valid organisational assignments for shared-scope access. | P0 |
| FR-ORG-006 | Assignment changes take effect on the next authorised request and do not rely solely on stale cookie claims. | P0 |
| FR-ORG-007 | Existing unclassified correspondence is not automatically assigned to a guessed showroom. | P0 |

### 6.3 Correspondence lifecycle

| ID | Requirement | Priority |
|---|---|---|
| FR-LET-001 | An authorised User or Administrator can create a letter with date, department, showroom, subject and body. | P0 |
| FR-LET-002 | Department and showroom selections must be active and within the creator's permitted assignments; Administrators may select any active entity. | P0 |
| FR-LET-003 | The system allocates a unique reference number when a letter is saved. | P0 |
| FR-LET-004 | A reference number is immutable after allocation. | P0 |
| FR-LET-005 | An authorised creator can edit their own non-archived letter. Administrators can manage all letters. | P0 |
| FR-LET-006 | The system records creator, creation timestamp, last modifier and modification timestamp. | P0 |
| FR-LET-007 | The system retains correspondence content and associated PDF independently of a user's device. | P0 |
| FR-LET-008 | Administrators can archive and restore correspondence; these actions are audited. | P1 |
| FR-LET-009 | Archive status is visible and can be filtered in the correspondence register. | P1 |
| FR-LET-010 | When an eligible letter is edited, regenerate its current PDF from the saved content and keep the database record and PDF consistent; failed generation or file writes must not leave a misleading stale or partial PDF. Record the edit in the audit trail. Release 1 retains the latest saved version; immutable PDF revision history is not included unless separately approved. | P0 |

### 6.4 Reference-number policy

The current Release 1 policy is a **single organisation-wide annual sequence using the calendar year**. The default format is:

`JS/YYYY/000001`

The administrator may configure:
- Prefix.
- Format template and separators.
- Sequence padding.

Supported template tokens are `{PREFIX}`, `{YEAR}` and `{SEQ}`; each token must appear exactly once. Existing reference values must not be rewritten when configuration changes.

The allocator must be safe under concurrent requests and enforce uniqueness in the database. A failed save may result in a sequence gap; gaps are acceptable unless a later approved business policy explicitly requires gapless numbering. Reusing a previously allocated reference is prohibited.

**Not yet approved:** financial-year numbering (April–March), per-showroom sequences, per-department sequences, company/showroom/department shortcodes and multiple independent counters. These require a documented decision by the product owner before implementation. See [PRD_CHANGELOG.md](PRD_CHANGELOG.md).

### 6.5 Authoring and stationery

| ID | Requirement | Priority |
|---|---|---|
| FR-DOC-001 | Provide a rich-text editor for supported letter content. | P0 |
| FR-DOC-002 | Support common formatting: paragraphs, headings, bold, italic, underline, lists and links. | P0 |
| FR-DOC-003 | Support tables and images subject to safe sanitisation and PDF-rendering limits. | P1 |
| FR-DOC-004 | Allow Word-pasted content to be cleaned and rendered predictably; exact Word fidelity is not guaranteed. | P1 |
| FR-DOC-005 | Administrators control the company letterhead/header/footer and logo. | P0 |
| FR-DOC-006 | Ordinary users cannot change approved company stationery. | P0 |
| FR-DOC-007 | Provide a useful A4 preview before finalising or downloading the PDF. | P1 |
| FR-DOC-008 | Generate a paginated A4 PDF with reference, date, subject, body, approved branding and page numbering. | P0 |
| FR-DOC-009 | Generated PDFs must be tested against a signed-off corporate stationery sample for typography, margins, tables, images and page breaks. | P0 |
| FR-DOC-010 | Sanitise user-supplied HTML and validate image sources; do not allow arbitrary remote-resource fetching during PDF generation. | P0 |

The company must provide an approved reference letterhead, logo assets, font guidance and representative sample letters. Product acceptance requires business-owner sign-off on printed output.

### 6.6 Search, register and dashboard

| ID | Requirement | Priority |
|---|---|---|
| FR-REG-001 | List correspondence with server-side pagination. | P0 |
| FR-REG-002 | Search by reference, subject, department, showroom, creator and date range. | P0 |
| FR-REG-003 | Filter active and archived correspondence. | P1 |
| FR-REG-004 | Apply access scope before calculating totals or returning rows. | P0 |
| FR-REG-005 | Provide dashboard totals and recent correspondence within the user's authorised scope. | P1 |
| FR-REG-006 | Allow authorised users to view details and download/print the PDF. | P0 |
| FR-REG-007 | Do not expose whether an out-of-scope record exists through search totals or identifier endpoints. | P0 |

Full-text search inside letter bodies is not a Release 1 commitment.

### 6.7 Audit and accountability

| ID | Requirement | Priority |
|---|---|---|
| FR-AUD-001 | Record who created and modified each letter and when. | P0 |
| FR-AUD-002 | Record letter creation, updates, PDF downloads, archive and restore. | P0 |
| FR-AUD-003 | Record user, role, assignment and letterhead/numbering administration changes. | P0 |
| FR-AUD-004 | Record authentication successes/failures and security-relevant events without storing passwords or secrets. | P1 |
| FR-AUD-005 | Restrict audit-log access to Administrators. | P0 |
| FR-AUD-006 | Audit records must be append-only for ordinary application users; correction procedures must preserve evidence. | P1 |
| FR-AUD-007 | Define audit retention, export and review ownership before production rollout. | P1 |

## 7. Non-functional requirements

### 7.1 Security and privacy
- Production access must use HTTPS.
- Passwords must be stored using a suitable password-hashing algorithm and work factor.
- Authentication cookies must be HttpOnly, appropriately SameSite, Secure over HTTPS, and time-limited.
- Session revocation must occur after account disablement, password reset and permission-profile changes.
- All state-changing requests must be protected against CSRF.
- User-supplied HTML must be sanitised; file/image inputs must be validated by type, size and content.
- PDF files and database services must not be exposed through public static paths or unauthenticated network ports.
- Secrets must be supplied through protected deployment configuration, not committed to Git.
- Application logs must not contain passwords, session cookies, connection strings or sensitive letter bodies unnecessarily.
- Access-control tests must cover list, search, count, detail, edit and PDF routes.

### 7.2 Reliability and data integrity
- Reference allocation must be concurrency-safe and protected by a database uniqueness constraint.
- Correspondence metadata and generated-file writes must have recoverable failure handling.
- Application upgrades must use a controlled schema migration process with pre-upgrade backups and a documented rollback/forward-recovery plan.
- Backups must cover the SQL database, generated PDFs and branding assets.
- Restore procedures must be tested periodically; a backup is not accepted solely because it completed successfully.
- Routine deployment must preserve persistent data volumes.

### 7.3 Maintainability and operations
- Keep application code, configuration, tests and operational documentation version-controlled.
- Use automated build and test checks for pull requests.
- Keep production deployment separate from build validation and require an explicit release control.
- Provide health checks, structured logs, monitoring and documented incident recovery.
- Document supported upgrade paths and compatibility of database schema, application version and stored files.
- Do not perform destructive database or volume operations as part of routine deployment.

### 7.4 Accessibility and usability
- Support current desktop browsers used by the company.
- Provide clear validation and permission-denied messages without revealing restricted record details.
- Use consistent terminology for department, showroom, reference, archive and status.
- Forms must be keyboard-operable and have labelled controls.
- PDFs must remain readable when printed in grayscale and on standard A4 paper.

## 8. Data requirements

Core business entities include:
- User and permission profile.
- Department.
- Showroom.
- User-department assignment.
- User-showroom assignment.
- Letter/correspondence record.
- Reference counter.
- Letterhead/branding configuration.
- Audit event.
- Generated PDF file metadata/path.

Minimum correspondence metadata:
- Internal record identifier.
- Unique reference number.
- Letter date.
- Department.
- Showroom.
- Subject.
- Sanitised content.
- Lifecycle status.
- Creator and creation timestamp.
- Last modifier and modification timestamp.
- Generated PDF storage reference.

The authoritative record is the database plus its associated private file archive. A PDF file path must not be treated as a public URL.

## 9. Technical direction and deployment constraints

The current implementation direction is:
- ASP.NET Core 8 MVC, C#.
- Entity Framework Core.
- Microsoft SQL Server.
- Bootstrap 5 and CKEditor 5.
- QuestPDF and HTML sanitisation.
- Docker Compose on Ubuntu Linux.

Technology choices are subject to security, support lifecycle and licence review. The production SQL Server edition must be appropriately licensed; Developer edition is for development/testing only. CKEditor and QuestPDF licensing must be reviewed for the intended use.

Deployment must:
- Publish only the application web port required by the chosen network design.
- Keep SQL Server private and unpublished to the public host interface.
- Keep PDFs and branding in persistent storage outside the public web root.
- Preserve existing Mailcow, MikroTik, host firewall and unrelated services. LetterVault deployment must not alter those systems without a separate approved change.
- Use a trusted HTTPS reverse proxy for production access.
- Keep secrets and generated user data out of container images and Git.

The current `EnsureCreated` plus hand-written startup SQL bootstrap is not the target long-term schema lifecycle. A reviewed EF Core migration/adoption plan is a production prerequisite.

## 10. Release and acceptance gates

A release is not production-ready merely because the application builds or a container starts.

### Gate A — Functional
- Create, edit, search, view, download, archive and restore flows pass.
- Reference numbers remain unique under concurrent creation.
- User and ReadOnly permissions behave as specified.
- Existing correspondence is preserved.

### Gate B — Security
- Access-control integration test plan passes against the deployed application and database.
- No direct URL or PDF route bypasses authorisation.
- Password reset and account/role changes invalidate sessions.
- HTTPS, cookie settings, proxy trust, CSRF and login abuse controls are verified.
- No secrets or private documents are exposed.

### Gate C — Document quality
- Business owner approves the letterhead.
- Representative short, long, table-heavy and image-containing letters render correctly.
- Page breaks, repeated headers/footers, page numbers and print margins are accepted.
- PDF content is consistent with the saved correspondence.

### Gate D — Operations and recovery
- Production database edition/licensing is confirmed.
- EF Core migration/adoption procedure is tested on a copy of representative data.
- SQL, PDF and branding backups complete and are restored successfully.
- Monitoring, logs, health checks and incident steps are documented.
- Upgrade and rollback/recovery procedures are rehearsed.

### Gate E — Business acceptance
- Department and showroom owners validate assignments and historical data classification.
- Product owner approves numbering policy and stationery.
- Representative users complete user acceptance testing.
- Production owner explicitly authorises staff rollout.

## 11. Roadmap (candidate scope, not automatic commitment)

### Release 1 — Secure correspondence register
Complete and productionise the scope in this PRD.

### Release 1.x — Operational improvements
Potential improvements: complete audit coverage, richer search, better document rendering, operational reporting and usability refinements. Each item requires prioritisation.

### Release 2 — Workflow and document controls
Candidate capabilities:
- Draft/review/approval states and configurable approval chains.
- Multiple approved letterhead/template sets.
- Digital-signature integration.
- Email dispatch and delivery tracking.
- QR verification and controlled external verification.
- Financial-year or departmental numbering, if approved by policy owners.

### Release 3 — Enterprise integration
Candidate capabilities:
- Entra ID / Active Directory or other SSO.
- HRMS, ERP, vendor and other business-system integrations.
- OCR and scanned correspondence intake.
- Document APIs and event integrations.
- Advanced reporting and retention controls.

Roadmap items are proposals only until the product owner approves scope, priority, funding and acceptance criteria.

## 12. Open product decisions

The following require an explicit decision and must not be silently inferred by engineering:

| Decision | Current baseline | Decision owner / evidence required |
|---|---|---|
| Numbering period | Calendar year | Product owner to confirm if financial year is required |
| Sequence scope | One organisation-wide counter per calendar year | Product owner to decide whether showroom/department counters are required |
| Numbering gaps | Gaps allowed after failed saves | Finance/records owner to approve |
| Letter status model | Current implementation uses Draft and Archived | Business owner to define whether Issued/Approved/Sent states are needed |
| Approval workflow | Out of Release 1 | Business owner to define approvers, delegation and escalation |
| Letterhead | One active configured letterhead | Corporate communications to provide approved artwork and sign-off |
| Audit retention | Not yet specified | Records/legal owner to set retention and export policy |
| RPO/RTO | Proposed 24 hours / 8 hours | IT and business continuity owner to approve |
| Production identity | Local authentication | IT/security owner to decide if SSO is required |
| Document retention/deletion | No automatic deletion in Release 1 | Records/legal owner to define policy |

## 13. Change control and document maintenance

1. This PRD is the baseline for product requirements.
2. A requirement change must include: reason, affected requirement IDs, user/business impact, security/data impact, acceptance criteria, priority and approval owner.
3. Material changes must be proposed through a pull request; do not silently rewrite requirements in code or in an implementation-status table.
4. Update [PRD_CHANGELOG.md](PRD_CHANGELOG.md) with every approved PRD revision.
5. Update [REQUIREMENTS_TRACEABILITY.md](REQUIREMENTS_TRACEABILITY.md) when implementation, tests or acceptance evidence changes.
6. Update [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md) when code or deployment evidence changes. Record the commit SHA and the actual verification performed.
7. Keep [ACCESS_CONTROL_TEST_PLAN.md](ACCESS_CONTROL_TEST_PLAN.md) aligned with access requirements.
8. Keep README and deployment instructions concise and link to the authoritative documents rather than duplicating changing policy.
9. A requirement is not “Done” solely because a screen or method exists. It requires code evidence and appropriate automated or acceptance test evidence.
10. Production acceptance requires the release gates in Section 10.

---

## Appendix A — Definitions

- **Correspondence:** an official letter created and registered in LetterVault.
- **Creator/owner:** the user recorded as having created the letter; this does not override Administrator access or role restrictions.
- **Department and showroom intersection:** both assigned dimensions must match for shared access.
- **Reference number:** the permanent human-readable identifier allocated to a correspondence record.
- **Letterhead:** centrally controlled company branding/header/footer applied to generated correspondence.
- **Archive:** a reversible administrative lifecycle state; not deletion.
- **Production acceptance:** documented evidence that functional, security, document-quality, operational and business gates have passed.

# Implementation status — working build

Last updated: 2026-12-11

LetterVault is an active development build, not yet a production release. The GitHub Actions .NET 8 Release build has passed on the branding/PDF implementation commit. The archive-management changes are newer and their CI run is pending. A live Docker deployment and runtime acceptance test on jsplserver have not yet been completed.

| Area | Current status | Notes |
|---|---|---|
| Local authentication | Implemented, basic | Cookie auth; BCrypt password hashes; initial admin seeded from environment variables. Login redirect is restricted to local URLs. Login throttling/lockout still required. |
| Roles | Implemented, basic | Administrator, User and ReadOnly; access rules need security testing. |
| User administration | Implemented, basic | Create, disable/enable and reset password. |
| Dashboard | Implemented | Total, today, month, year and latest 20. |
| Letter creation/edit | Implemented, basic | Required fields, rich-text editor integration, creator/admin edit permission. |
| Reference numbering | Implemented | Yearly SQL counter, serializable transaction and unique index; failed saves may leave a sequence gap. |
| Search | Implemented, basic | Reference/subject/department/creator and date range; first 500 matches only; no paging or body-text indexing. |
| Letter archive management | Implemented, basic | Administrator archive/restore actions, Active/Archived/All filter and audit entries; archive workflow CI validation pending. |
| Company logo upload | Implemented | Administrator upload/remove, PNG/JPEG/WebP signature checks, 2 MB limit, persistent Docker volume; needs runtime/image-format testing. |
| Letterhead administration | Partially implemented | HTML header/footer fields; exact approved stationery geometry is not yet configured. |
| PDF generation | Partially implemented | Generated on save and stored in a private Docker volume; uploaded company logo and company heading are now included. Body content is sanitised and rendered as text; rich formatting and print fidelity need work. |
| PDF archive | Implemented, basic | File path is recorded in the database and PDF stored outside the web root. Backup/restore still needs testing. |
| Audit | Partially implemented | Create/update/PDF download and admin user/letterhead/archive events; login, view, search and other events are not yet covered. |
| Docker deployment | Scaffolded | Interactive port-selecting installer and Compose stack; SQL Server Developer edition must not be used as a production licence. |
| Database schema lifecycle | Not production-ready | Startup currently uses EnsureCreated. Replace with EF Core migrations and a controlled migration process. |
| CI build | Verified for branding/PDF commit | .NET 8 restore and Release build passed with 0 warnings and 0 errors; latest archive UI/controller commits still require CI confirmation. |
| HTTPS/security hardening | Not production-ready | Configure and test trusted reverse-proxy forwarded headers, secure cookies, rate limiting, lockout, secrets and network restrictions. |
| Performance/capacity | Not tested | 100 concurrent users / 100,000 documents targets require load testing. |
| Licensing | Needs review | Confirm CKEditor 5 and QuestPDF licence eligibility before production use. |

## Immediate next engineering steps
1. Confirm CI for archive management and add automated tests.
2. Add EF Core migrations and startup/deployment migration procedure.
3. Improve PDF rich-text rendering and validate against the approved company letterhead.
4. Add comprehensive audit events, authentication throttling/lockout and secure reverse-proxy configuration.
5. Test database and all file-volume backup/restore.
6. Load-test search, numbering and PDF generation.
7. Deploy to a test environment and complete role-based acceptance tests before production.
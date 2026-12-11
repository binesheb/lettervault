# Implementation status — initial foundation

Last updated: 2026-12-11

This is a working foundation commit, not a production release. Source has been committed to the main branch. A .NET build and runtime smoke test have not yet been completed in this environment.

| Area | Current status | Notes |
|---|---|---|
| Local authentication | Implemented | Cookie auth; BCrypt password hashes; initial admin seeded from environment variables. |
| Roles | Implemented, basic | Administrator, User and ReadOnly; access rules need security testing. |
| User administration | Implemented, basic | Create, disable/enable and reset password. |
| Dashboard | Implemented | Total, today, month, year and latest 20. |
| Letter creation/edit | Implemented, basic | Required fields, rich-text editor integration, creator/admin edit permission. |
| Reference numbering | Implemented | Yearly SQL counter, serializable transaction and unique index; failed saves may leave a sequence gap. |
| Search | Implemented, basic | Reference/subject/department/creator and date range; first 500 matches only; no paging or body-text indexing. |
| Letterhead administration | Partially implemented | HTML header/footer fields; actual approved logo/artwork and exact stationery geometry are not yet configured. |
| PDF generation | Partially implemented | PDF is generated on save and stored in a private Docker volume; current renderer flattens HTML to text and is not yet print-approved. |
| PDF archive | Implemented, basic | File path is recorded in the database and PDF stored outside the web root. Backup/restore still needs testing. |
| Audit | Partially implemented | Create/update/PDF download and admin user/letterhead events; login, view, search and other events are not yet covered. |
| Docker deployment | Scaffolded | Compose stack is for development/testing; SQL Server Developer edition must not be used as a production licence. |
| Database schema lifecycle | Not production-ready | Startup currently uses EnsureCreated. Replace with EF Core migrations and a controlled migration process. |
| CI build | Added, not verified | GitHub Actions build workflow is present; no completed run has been confirmed yet. |
| HTTPS/security hardening | Not production-ready | Configure and test trusted reverse-proxy forwarded headers, secure cookies, rate limiting, lockout, secrets and network restrictions. |
| Performance/capacity | Not tested | 100 concurrent users / 100,000 documents targets require load testing. |
| Licensing | Needs review | Confirm CKEditor 5 and QuestPDF licence eligibility before production use. |

## Immediate next engineering steps
1. Run and fix the .NET 8 build.
2. Add EF Core migrations and startup/deployment migration procedure.
3. Validate PDF output against the approved company letterhead; replace text-flattening renderer if necessary.
4. Add comprehensive audit events, authentication throttling/lockout and secure reverse-proxy configuration.
5. Test database and PDF-volume backup/restore.
6. Load-test search, numbering and PDF generation.
7. Deploy to a test environment before production.

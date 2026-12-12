# Implementation status — verified CI build

Last updated: 2026-12-11

LetterVault remains an active development build, not a production release. GitHub Actions run 51 passed for the current code: .NET 8 restore, Release build (0 warnings / 0 errors), installer syntax validation, Docker Compose configuration, container startup against SQL Server, and HTTP login-endpoint smoke test all succeeded. The application has not yet been deployed and acceptance-tested on jsplserver.

| Area | Current status | Notes |
|---|---|---|
| Local authentication | Implemented, basic | Cookie auth; BCrypt password hashes; initial admin seeded from environment variables; local-only post-login redirects. |
| Login protection | Implemented, basic | Five POST attempts per client IP per minute. No persistent account lockout or alerting. |
| Reverse proxy support | Implemented, configurable | Forwarded headers are accepted only from known proxies; configure one trusted proxy IP using `LETTERVAULT_TRUSTED_PROXY`. |
| Roles and scoped authorization | Implemented on security branch; CI pending | Administrator global access; other users: own letters OR matching assigned department AND showroom. Strict 404 for out-of-scope letter IDs. Requires integration acceptance tests before production. |
| User administration | Implemented, basic | Create, disable/enable and reset password. |
| Dashboard | Implemented | Total, today, month, year and latest 20. |
| Letter creation/edit | Implemented, basic | Required fields, rich-text editor integration, creator/admin edit permission. |
| Reference numbering | Implemented, configurable | Administrator configures prefix, format template and sequence padding in Administration → Company branding & letterhead. Default JS/YYYY/000001. Yearly SQL counter, serializable transaction and unique index; existing references remain unchanged when the format changes; failed saves may leave a sequence gap. |
| Search | Implemented with server-side scope filter | Reference/subject/department/showroom/creator and date range; counts and pagination are scoped. No body-text indexing. |
| Letter archive management | Implemented, basic | Administrator archive/restore actions, Active/Archived/All filter and audit entries. |
| Company logo upload | Implemented | Administrator upload/remove, PNG/JPEG/WebP signature checks, 2 MB limit, persistent Docker volume; runtime/image-format acceptance testing remains. |
| Letterhead administration | Partially implemented | HTML header/footer fields; exact approved stationery geometry is not yet configured. |
| PDF generation | Partially implemented | Generated on save and stored in a private Docker volume; uploaded company logo and company heading are included. Body is sanitised and rendered as text; rich formatting and print fidelity need work. |
| PDF archive | Implemented, basic | PDF stored outside the web root and path recorded in SQL. Backup/restore still needs testing. |
| Audit | Partially implemented | Create/update/PDF download and admin user/letterhead/archive events; login, view, search and other events are not yet covered. |
| Docker deployment | Implemented, not production-certified | Interactive port-selecting installer, Compose stack, persistent SQL/PDF/branding volumes. SQL Server Developer edition is for development/testing only. |
| CI | Verified | Current GitHub Actions run passed .NET 8 restore/build, `bash -n install.sh` and Docker image build. |
| Database schema lifecycle | Not production-ready | Startup currently uses EnsureCreated. A controlled EF Core migration/adoption plan is required before schema evolution on an existing database. |
| HTTPS/security hardening | Not production-ready | Configure HTTPS, trusted proxy, secure cookie policy, network restrictions, secrets handling and monitoring. Validate rate-limit behaviour through the actual proxy path. |
| Performance/capacity | Not tested | 100 concurrent users / 100,000 documents targets require load testing. |
| Licensing | Needs review | Confirm SQL Server production licensing and CKEditor 5 / QuestPDF licence eligibility. |

## Immediate next engineering steps
1. Run the access-control tests and deploy to an isolated test environment on jsplserver; complete docs/ACCESS_CONTROL_TEST_PLAN.md.
2. Create a safe EF Core migrations and existing-database adoption plan.
3. Improve PDF rich-text rendering and validate against the approved company letterhead.
4. Complete audit coverage, security hardening and monitoring.
5. Test database and all file-volume backup/restore.
6. Load-test search, numbering and PDF generation.
7. Select a production SQL Server edition/licence before staff rollout.
# LetterVault architecture

Browser -> HTTPS reverse proxy on jsplserver -> ASP.NET Core 10 -> EF Core -> SQL Server 2022. PDFs live in a persistent archive volume.

## Reference numbers
Format: JS/YYYY/000001. A year-specific counter is incremented in a SQL Server serializable transaction. A unique index on ReferenceNo is the duplicate guard. Numbers are allocated on first save and never reused.

## Lifecycle
- Draft: editable by creator or Administrator.
- Issued: PDF generated and archived; locked in this initial release.
- Creation timestamp remains unchanged; modifications record user and UTC timestamp.

## Roles
- Administrator: all correspondence and system administration.
- User: create letters, edit own drafts, view and download.
- ReadOnly: view, search and download.

## Production decisions
1. Confirm approved letterhead artwork, dimensions, logo and footer.
2. Confirm whether the reference prefix is exactly JS.
3. Confirm QuestPDF licence eligibility.
4. Add strict HTML allow-list sanitisation before untrusted content/uploads.
5. Commit EF Core migrations before production.
6. Configure tested SQL/PDF backups and restore drills.
7. Full rich-text PDF rendering is pending; current PDF baseline extracts text and applies header/footer and page numbering.

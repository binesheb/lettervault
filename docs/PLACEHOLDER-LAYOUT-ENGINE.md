# Placeholder Layout Engine

## Status

Implementation contract for the visual placeholder editor. This document is not evidence that the features below are already implemented.

## Goal

Every variable document element must be selectable and positionable in Letterhead Studio using realistic sample content. A placeholder is a semantic field bound to document data, not a hard-coded text string or a fixed offset inside the PDF renderer.

## Supported element model

Each element has:
- Stable key and semantic binding (for example `letter.reference`, `letter.date`, `letter.department`, `letter.showroom`, `letter.subject`, `letter.preparedBy`, `letter.printedBy`, `showroom.name`, `showroom.address`, `showroom.state`, `showroom.phone`, `showroom.email`).
- Page scope: every page for fixed placeholders. Letter body content remains a separate flowing region bounded by the content start/end controls.
- Position and size in millimetres relative to the A4 page or the body-flow region.
- Typography: size, colour and alignment are configurable; font family, weight, style and line-height remain controlled by the renderer theme.
- Overflow policy: wrap, shrink to a minimum of 5 pt, or hide when the optional value is empty.
- Visibility; render order follows the saved element order.
- A versioned layout schema.

The editor must reject unknown semantic bindings and invalid/out-of-page geometry. User-authored text must be treated as text, never as executable HTML.

## Studio interaction

- Show a real A4 canvas with zoom and page boundaries.
- Select, drag and resize every supported element.
- Provide numeric X, Y, width and height controls in mm.
- Provide alignment, font size, text colour and overflow controls.
- Provide a properties panel showing the semantic binding and sample value.
- Provide deterministic sample profiles, numeric geometry editing and persisted changes.
- Keep the showroom details block as a group whose individual fields can also be selected when required.
- Keep body-flow content distinct from fixed-position fields so long letters paginate naturally.

## Sample data and stress profiles

The Studio must provide deterministic sample profiles:
1. Typical: ordinary reference, date, department, showroom, subject and short paragraphs.
2. Long fields: long reference, showroom identity, department and subject values.
3. Dense: long body, headings, lists and a multi-page table.
4. Sparse: missing optional recipient/contact/signature values.
5. Multi-page: extended body text for checking pagination in the Create/Edit preview and generated PDF. The Studio canvas itself represents one A4 page.

A sample profile is preview data only. It must never be persisted into a real letter.

## One rendering contract

The same versioned layout definition must be consumed by:
- Letterhead Studio.
- Create and edit preview.
- Pending approval and review preview.
- QuestPDF generation.

Use a shared geometry model in millimetres. Browser pixels are only a display conversion. PDF coordinates must not be independently re-authored as offsets. The browser and PDF renderers must implement the same every-page scope, wrapping, alignment, colour and shrink sizing semantics. Fixed placeholders reserve their vertical space before the body-flow region; prepared-by and printed-by fields remain in the lower signature area.

## Approval immutability

At approval, snapshot the complete layout JSON and schema version together with the artwork asset identity. Issued PDF generation and any future regeneration must use that snapshot, not the currently active layout. Existing issued PDFs remain byte-for-byte unchanged.

## Persistence and migration

Store the layout definition in a dedicated database column on LetterHeads and include it in the immutable letterhead snapshot. Add an EF Core migration and update the EF model snapshot. Do not overload legacy HeaderHtml/FooterHtml fields with serialized layout data.

## Security and validation

- Superadmin-only changes to the shared layout.
- Validate JSON schema, element count, unique keys, known bindings, finite numeric values, maximum canvas dimensions and allowed font/style values server-side.
- Never trust client-supplied geometry or sample values.
- Keep antiforgery validation and audit every published layout revision.
- Escape all sample values in the Studio.

## Acceptance criteria

- Every supported non-body placeholder can be independently selected, positioned and resized.
- Saving and reloading preserves all positions and typography.
- Studio, create/edit/review previews and PDF agree at 100% A4 print scale within a 1 mm tolerance.
- All five sample profiles pass without clipping, unintended overlap or content entering the reserved footer.
- Body content paginates; fixed first-page fields do not repeat unless their page scope says so.
- Optional empty fields follow their configured hide/retain-space policy.
- A layout change after approval does not change an issued document.
- Migration succeeds on an existing PostgreSQL installation and on a fresh installation.
- Automated tests cover schema validation, coordinate conversion, page scopes, snapshot compatibility and long-content overflow.


## Compatibility and rollout

The PostgreSQL baseline includes `PlaceholderLayoutJson`. Application startup also performs an idempotent `ADD COLUMN IF NOT EXISTS` and backfills only empty legacy rows, so databases that already recorded the single baseline migration are upgraded without adding a second EF migration. Existing customised layouts are not overwritten.

New approval snapshots include the normalized semantic layout. Legacy snapshots without that field remain on the legacy renderer path rather than silently adopting today's default layout. This protects previously issued documents if an old PDF must be regenerated.

# Placeholder Layout Engine

## Status

Implementation contract for the visual placeholder editor. This document is not evidence that the features below are already implemented.

## Goal

Every variable document element must be selectable and positionable in Letterhead Studio using realistic sample content. A placeholder is a semantic field bound to document data, not a hard-coded text string or a fixed offset inside the PDF renderer.

## Supported element model

Each element has:
- Stable key and semantic binding (for example `letter.reference`, `letter.date`, `letter.recipient.name`, `letter.subject`, `letter.body`, `letter.preparedBy`, `letter.printedBy`, `showroom.name`, `showroom.address`, `showroom.phone`, `showroom.email`).
- Page scope: first page, every page, last page, or body-flow.
- Position and size in millimetres relative to the A4 page or the body-flow region.
- Typography: family, size, weight, style, colour, line-height and alignment.
- Overflow policy: wrap, shrink within a configured minimum, continue in flow, clip only when explicitly chosen, or hide when optional data is empty.
- Visibility and z-order.
- A versioned layout schema.

The editor must reject unknown semantic bindings and invalid/out-of-page geometry. User-authored text must be treated as text, never as executable HTML.

## Studio interaction

- Show a real A4 canvas with zoom and page boundaries.
- Select, drag and resize every supported element.
- Provide numeric X, Y, width and height controls in mm.
- Provide alignment, font, line-height, padding and overflow controls.
- Provide a properties panel showing the semantic binding and sample value.
- Include undo/redo, reset-to-default and unsaved-change state.
- Keep the showroom details block as a group whose individual fields can also be selected when required.
- Keep body-flow content distinct from fixed-position fields so long letters paginate naturally.

## Sample data and stress profiles

The Studio must provide deterministic sample profiles:
1. Typical: ordinary reference, date, recipient, subject and short paragraphs.
2. Long fields: maximum-length reference, long recipient name, multi-line address and long subject.
3. Dense: long body, headings, lists and a multi-page table.
4. Sparse: missing optional recipient/contact/signature values.
5. Multi-page: enough content to force at least three pages.

A sample profile is preview data only. It must never be persisted into a real letter.

## One rendering contract

The same versioned layout definition must be consumed by:
- Letterhead Studio.
- Create and edit preview.
- Pending approval and review preview.
- QuestPDF generation.

Use a shared geometry model in millimetres. Browser pixels are only a display conversion. PDF coordinates must not be independently re-authored as offsets. The browser and PDF renderers must implement the same page-scope, wrapping, alignment and overflow semantics.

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

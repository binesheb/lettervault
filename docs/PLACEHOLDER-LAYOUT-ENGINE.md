# Placeholder Layout Engine

## Current implementation status

The versioned semantic placeholder layout is implemented in `main` and is used by Letterhead Studio, correspondence previews and QuestPDF output. This document describes the current supported contract; the acceptance items below remain release checks, not claims of production acceptance.

## Supported element model

Each fixed element has:
- Stable key and semantic binding: `letter.reference`, `letter.date`, `letter.department`, `letter.showroom`, `letter.subject`, `letter.preparedBy`, `letter.approvedBy`, `letter.printedBy`, `showroom.addressBlock`. Older approved snapshots may still use `showroom.name`, `showroom.address`, `showroom.state`, `showroom.phone`, or `showroom.email`; those bindings remain readable.
- Page scope: currently `every` only. First-page/last-page scopes are not supported by the current server validator or renderers.
- Position and size in millimetres relative to the A4 portrait page.
- Font size, text colour, alignment, visibility and overflow mode (`wrap`, `shrink`, `hide`).
- A sample value and a versioned schema. Schema 2 adds `first` and `last` scopes; schema 1 snapshots remain valid.

The flowing letter body is not a fixed-position placeholder. It remains normal document content and paginates within the effective content start and footer-reserve boundaries.

## Studio interaction

The Studio currently supports:
- Select placeholders from the page or selector.
- Drag to move and resize using the corner handle.
- Numeric X/Y/width/height controls in millimetres.
- Font size, text colour, alignment, visibility and overflow controls.
- Typical, long, sparse, dense and multi-page sample profiles.
- A blue body-start guide and orange footer-reserve guide with live millimetre labels.
- Dragging the body boundaries or editing their numeric margin values.

Hidden placeholders remain visible as selectable ghost items. Sample profiles affect only the preview and are not saved as real letter content.

## Effective content boundaries

The configured body-top margin and footer-bottom reserve are minimum values. The effective body start is moved below the lowest visible top-of-document placeholder, with a 4 mm gap. The effective footer reserve is increased when visible prepared-by or printed-by fields require signature space.

The boundary guide displays and drags from the effective position, not merely the configured minimum. The usable body region must retain at least 25 mm when settings are saved.

The browser converts millimetres to page-relative percentages for display. QuestPDF uses the same millimetre geometry. The PDF renderer reserves an 18 mm page-footer region consistently with the browser preview.

## Overflow and visibility

- `wrap`: render the value in its assigned box and allow wrapping.
- `shrink`: reduce the font size using the shared sizing helper, with a 5 pt minimum.
- `hide`: omit an empty value.
- Visibility false: the field is not printed but remains selectable as a ghost in Studio.

The body start is calculated from visible top placeholders to prevent the flowing body from colliding with fixed fields. Optional empty values may still reserve their configured area; this preserves a stable document layout as showroom data changes.

## Approval immutability

At approval, the active artwork identity and normalized placeholder layout are captured in the letterhead snapshot. Issued PDF generation uses that snapshot rather than the current active layout. Replacing the current master does not silently change already issued correspondence.

## Persistence and compatibility

The layout is stored in `LetterHeads.PlaceholderLayoutJson` and copied into the approval snapshot. The PostgreSQL baseline migration includes the column. Startup also performs an idempotent compatibility patch for databases that already recorded the earlier single baseline migration. Legacy snapshots without semantic layout remain on the legacy rendering path.

## Validation and security

- Only Superadmin can change the shared semantic layout.
- Server validation checks schema version, element count, unique keys, supported bindings, finite geometry, A4 bounds, allowed page scope, alignment, overflow and colour.
- Sample values render as text, not executable HTML.
- Layout changes are audited with a SHA-256 digest.
- Antiforgery validation is required for the settings POST.

## Remaining acceptance checks

- Compare Studio, create/edit/review previews and QuestPDF at 100% A4 scale; target alignment tolerance is 1 mm.
- Verify all five sample profiles for clipping, overlap and footer collisions.
- Verify long showroom names/addresses and missing optional fields.
- Verify multi-page body flow and page numbering.
- Verify approval snapshots remain stable after changing active artwork/layout.
- Verify the experience in supported browsers and at mobile widths.
- Confirm the production master is the approved high-resolution CorelDRAW export.

### Mandatory active showroom header

The grouped `showroom.addressBlock` is visible on every page of new letters. Active-layout normalization restores it for previously hidden legacy/current configurations, without changing valid saved grouped geometry. The Studio prevents hiding the mandatory field; optional document placeholders remain configurable. Approved snapshots retain historical visibility and page scope.

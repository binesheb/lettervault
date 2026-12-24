# Letterhead Studio and approved stationery

## Purpose

Letterhead Studio manages one shared Jayalakshmi Silks corporate letterhead. It is not a per-showroom template. The same A4 artwork is used across the showroom network, with showroom-specific details populated from the selected showroom record.

## Design authority and asset handoff

The supplied CorelDRAW CDR is the design authority. Its intended fixed artwork includes the red header, logo, pale mnemonic watermark, gold divider and corporate footer. The footer contains the approved showroom locations, GST number and CIN.

The current CDR file contains editable vector curves and embedded fonts, but the available thumbnail preview is only 181 × 256 pixels. A conversion available in this environment did not preserve the artwork accurately. Do not use that thumbnail or an enlarged copy for production.

For production, export from CorelDRAW:
- A4 portrait.
- PNG, 300–600 DPI (minimum 2480 × 3508 px; maximum 4961 × 7016 px).
- Full page, with the fixed logo, header, watermark, divider and corporate footer.
- Remove/clear the variable showroom name/address/phone/email placeholder copy while preserving the designed empty area for the dynamic block.
- Preserve the approved company logo and static legal footer artwork.

Upload the exported PNG in Administration → Letterhead studio. The upload is validated for PNG signature, A4 portrait ratio and pixel dimensions. The file is stored in the persistent branding volume and is not committed to Git.

## Dynamic showroom data

The preview and PDF use one movable `showroom.addressBlock`, populated from Organization → Showrooms. The block is required on every page of new letters; active legacy layouts with hidden showroom fields and current layouts with a hidden grouped block are repaired automatically. Its saved position, dimensions, font and colour remain editable. Previously approved snapshots and original PDFs are unchanged. The lines are rendered in this order:
- JAYALAKSHMI SILKS PRIVATE LIMITED
- Showroom name
- Address line 1 (existing Address column)
- Address line 2
- State, PIN code
- Phone number
- Email address
- Website

Existing showroom addresses are preserved during the additive PostgreSQL migration. Complete the new fields in Organization setup; missing values are omitted rather than invented. Older active showroom fields are upgraded to the reference block geometry; saved new layouts remain editable. Existing approved layout snapshots and stored PDFs are preserved; new approvals also pin the grouped address text for PDF regeneration. Clear any duplicate company/address text from the stationery master before accepting the printed layout.

## Header visual reference (22 December 2026)

Use the approved red header with the logo on the left, and one white, left-aligned contact block in the right third, inset from all edges and visually centred vertically. Company name is bold; the remaining lines use a readable, consistent font. Starting geometry on A4: X 140 mm, Y 10 mm, W 65 mm, H 31 mm, 8.5 pt, shrink only when needed. Retain the eight-line sequence above rather than copying the old address literally from the sample.

New approvals capture the preparer and actual approver's display names. The three labelled footer fields are user-positionable: Prepared by, Approved by and Printed by. The original issued PDF does not include a printer name; the explicit Print action creates a separate copy labelled with the requesting user and records the request in the audit log. This is evidence of opening a print copy, not proof that a physical printer completed the job. Historical issued PDF bytes and layout snapshots are preserved.

## Page flow (schema 2)

The common left and right text margins are 20 mm. Reference, date, department, showroom and subject appear only on the first page. The continuation starts beneath the repeating stationery, not beneath the first page's metadata. Paragraph gaps use 3 pt, and the last page alone carries the attribution row. Page numbers are on their own right-aligned line above the fixed footer. Older approved schema-1 snapshots retain their original flow and PDF bytes. The live A4 artwork still requires a print-scale sign-off.

## Layout controls

Superadmin can:
- Choose a showroom for sample data.
- Drag the showroom detail block across the A4 canvas.
- Adjust its horizontal/vertical position, width, height, font size, text colour and alignment.
- Drag the **Content start** and **Content end** boundary lines to define the usable writing area, or enter their distances in millimetres.
- Save the shared settings.

Showroom-block coordinates are stored as percentages of the 210 × 297 mm page. Content boundaries are stored as millimetres from the top and bottom page edges. Browser previews and generated PDFs use the same A4 geometry: the content starts at the configured top coordinate and ends at the configured bottom reserve, with an 18 mm footer region reserved consistently.

## Where the shared master is used

- Letterhead Studio: live design preview.
- Create: updates showroom information as the user selects a showroom and updates document content as they type.
- Edit: same live preview and master.
- Pending approval/review: same master and document content before the approval decision.
- Approval: PDF is generated and stored after successful approval/reference allocation.
- Print and download: use the stored issued PDF. Changing the corporate master later does not silently change an already issued letter.

## Permissions and audit

- Preview is available to users with correspondence viewing access.
- Only Superadmin can replace the corporate master or change its shared placeholder geometry.
- Upload, removal and layout changes are audit events.
- The active master image is stored under the persistent branding volume and referenced by the LetterHead record. Superseded artwork is retained because issued letters may refer to a previous version through LetterheadSnapshotJson; do not manually delete old master assets.

## Release/acceptance checks

- Install the high-resolution approved PNG and verify its colour, crop, page size and print margins against the original CDR in CorelDRAW.
- Check all showroom records for complete address, phone and email values.
- Compare studio, create, edit, approval and generated PDF at 100% print scale.
- Drag both content-boundary lines and verify the numeric millimetre values, create/edit previews and PDF all move to the same positions.
- Change the active master after approval and verify the issued letter preview still uses its captured artwork and layout snapshot.
- Test long showroom names and addresses for clipping.
- Test create/edit/approval preview for all showrooms.
- Verify issued PDF remains unchanged after replacing the active master.
- Confirm only Superadmin can upload, remove or reposition the shared master.


## Semantic placeholder editor

The Studio now has a versioned semantic placeholder layout model stored separately from legacy HeaderHtml/FooterHtml. The editor supports selecting, dragging and resizing every supported semantic placeholder in millimetres, numeric X/Y/width/height, font size, colour, alignment and overflow settings. The showroom address fields move together as one grouped placeholder; previously approved separate placeholders remain supported for historical snapshots. Typical, long, sparse, dense and three-page stress profiles are available. Server-side validation checks schema version, element count, unique keys, known bindings, finite geometry, page scope, alignment, overflow and colour values.

The same layout now drives the Letterhead Studio, Create/Edit/Details previews and QuestPDF placeholder layers. The approval snapshot includes the normalized layout and artwork identity. The body-flow start is reserved below the lowest visible top-of-document placeholder; prepared-by, approved-by and printed-by remain in the lower signature area. The PDF and browser renderers share the millimetre geometry and shrink-to-fit sizing helper. Automated tests cover geometry, normalization, shrink sizing and snapshot immutability. Final release remains gated on a clean CI run and print-scale validation.

See [PLACEHOLDER-LAYOUT-ENGINE.md](PLACEHOLDER-LAYOUT-ENGINE.md) for the canonical schema, sample profiles, renderer contract, security requirements and acceptance criteria.

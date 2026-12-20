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

The preview/PDF currently maps:
- Company name → shared company name (bold first line)
- Address line 1 and line 2 → Showroom.Address (separate lines in the stored multiline address)
- State, country and PIN → Showroom.State + Showroom.Country + Showroom.PostalCode
- Phone → Showroom.Phone
- Email → Showroom.Email
- Website → Showroom.Website

The Organization → Showrooms form requires the official showroom name, full address, state, country, PIN/postal code, telephone, correspondence email and website. GSTIN and the optional locality/city and shortcode remain separate fields. Each field has a visible label and an example/helper hint. The same labelled structure is used when editing an existing showroom. The website must be a valid absolute HTTP or HTTPS URL.

The dynamic contact block is rendered as separate bold lines: company name, address line 1, address line 2 (when supplied), state/country/PIN, phone, email and website. Satoshi is used for contact lines and Clash Grotesk Semibold for the company name.

The address field stores the street/building and locality address lines. State, country and PIN/postal code are stored separately so the letterhead can consistently format the final address line as “State, Country - PINCODE”.

## Layout controls

Superadmin can:
- Choose a showroom for sample data.
- Drag the showroom detail block across the A4 canvas.
- Adjust its horizontal/vertical position, width, height, font size, text colour and alignment.
- Set the body start and footer reserve margins.
- Save the shared settings.

Coordinates are stored as percentages of the 210 × 297 mm page and consumed by both the browser preview and PDF renderer.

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
- Compare browser preview and generated PDF at 100% print scale.
- Test long showroom names and addresses for clipping.
- Test create/edit/approval preview for all showrooms.
- Verify issued PDF remains unchanged after replacing the active master.
- Confirm only Superadmin can upload, remove or reposition the shared master.

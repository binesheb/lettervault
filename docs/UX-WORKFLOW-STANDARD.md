# LetterVault interaction and workflow standard

## Primary navigation order

1. **Dashboard** — operational overview.
2. **Correspondence** — All correspondence, Create new letter, Approval queue (each item permission-gated).
3. **Administration** — Users & access, Organization setup, Letterhead studio, Activity log (each item permission-gated).
4. **Account** — signed-in identity and Sign out.

A user with multiple permissions must see all permitted links. Do not use mutually exclusive navigation branches that hide other valid destinations.

## Page structure

Administrative pages use a consistent structure:
- Page title and one-sentence purpose.
- Status/validation messages directly below the title.
- Numbered work areas in the order users complete them.
- Primary action at the end of the work area; destructive actions are visually separated and require confirmation.
- A preview or result panel remains visible beside configuration where it materially helps the user verify the outcome.
- Save confirmation identifies what changed and whether it applies globally.

## Correspondence lifecycle

1. **Create** — choose letter date, showroom and department; enter subject/body. Show the shared A4 letterhead preview while editing. Drafts have no reference number.
2. **Edit** — only the creator edits Draft or Rejected correspondence. Preview reflects the current saved master and selected showroom.
3. **Submit** — show the selected Reporting Manager/approval routing and move to Pending Approval. Do not allocate a reference.
4. **Review** — approver sees the same A4 master, dynamic showroom details, date, subject and content before deciding.
5. **Approve** — approval, reference allocation and audit are transactional. Generate and persist the issued PDF against the approved master.
6. **Reject** — require a reason; return to creator; preserve the absence of a reference number.
7. **Print / Download** — serve the same persisted issued PDF. Later letterhead changes must not rewrite previously issued documents.
8. **Archive / Restore** — preserve the issued PDF and reference number.

## Shared letterhead standard

- Exactly one active corporate master is shared across all showrooms.
- Fixed artwork is supplied from the approved CDR master. Dynamic fields are populated from the showroom record.
- Superadmin can replace the A4 artwork and position/size the showroom details block in Letterhead Studio.
- Upload artwork as A4 portrait PNG, 300–600 DPI. Do not upscale a thumbnail or use a low-resolution CDR preview.
- The artwork should contain the fixed logo, red header, pale watermark, gold divider and corporate footer. Remove placeholder copy for showroom contact details before export; those fields are rendered dynamically over the artwork.
- Preview and PDF use identical artwork, coordinates, typography settings and showroom values.
- Replacing the master affects new drafts and new approvals only. Existing issued PDFs remain immutable.

## Action hierarchy

- Primary: the next permitted lifecycle action (Save draft, Submit for approval, Approve).
- Secondary: Print, Download, Edit, Back/Cancel.
- Destructive/state-changing administrative actions: Archive, Disable, Remove artwork; isolate and confirm.
- Never show an action that the current role cannot execute.
- Use consistent labels and placement across list, detail, edit and approval screens.

## Access and audit

- Letterhead master replacement and shared placeholder layout changes are Superadmin-only.
- Every master artwork replacement/removal and layout save is audited.
- Regular correspondence users can preview but cannot alter approved stationery.

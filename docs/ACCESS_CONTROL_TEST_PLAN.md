# LetterVault access-control test plan

## Authorization rule
- Superadmin: all letters.
- Every non-Superadmin role, including Administrator: own letters OR letters whose department AND showroom both match active user assignments; explicitly assigned approvers receive only the narrow approval exception.
- Department and showroom are an intersection for shared access, not independent grants.
- Unknown and out-of-scope letter IDs return the same HTTP 404 response.
- Apply scope before filtering, counting, sorting, paging, details and PDF generation.

## Automated tests
The xUnit policy suite covers creator access, default deny, department/showroom intersection, multiple assignments, Superadmin bypass and legacy records without showroom metadata. CI runs it before the container smoke test.

## Required integration / acceptance tests
| Scenario | Expected result |
|---|---|
| User assigned HR + Kochi opens HR/Kochi letter created by another user | Allow |
| User assigned HR + Kochi opens HR/Thrissur | 404 |
| User assigned HR + Kochi opens Finance/Kochi | 404 |
| User assigned HR + Kochi opens Finance/Thrissur | 404 |
| User opens own letter outside assigned scope | Allow |
| User opens another user's legacy letter with no showroom | 404 |
| Administrator opens a legacy letter with no showroom metadata | Allow until the record is reviewed and assigned a showroom |
| User changes Details URL to an out-of-scope ID | 404 |
| User requests an out-of-scope PDF URL directly | 404; no file bytes |
| Search for known out-of-scope reference | No row and no count leakage |
| Dashboard totals and pagination | Only authorized records included |
| User or ReadOnly account is created without department/showroom assignments | Validation failure |\n| Administrator-profile account has no assignments | Allowed; can access only its own letters until assigned a scope |\n| User creates with unassigned department or showroom | Validation failure |
| User edits own letter to unassigned department or showroom | Validation failure |
| User requests edit of another user's in-scope draft | Deny (403/Access Denied); out-of-scope letter | 404 |
| ReadOnly attempts Create/Edit | Authorization denied |
| Non-admin attempts Archive/Restore | Authorization denied |
| Superadmin opens any letter and PDF | Allow |
| Administrator opens a letter/PDF outside assigned department + showroom scope | 404 |
| Remove user's department or showroom assignment | Shared-scope access revoked on next request |
| Rename/deactivate a department or showroom already referenced by letters | Validation blocked; historical scope remains stable |

## Existing-data rollout
The PostgreSQL baseline includes showroom and department metadata on letters. Startup does not guess showroom ownership for historical records that lack it. Until an Administrator reviews and assigns the correct showroom, non-Superadmin visibility is limited to the original creator. Back up PostgreSQL data and all file volumes before deploying and verify historical letter access with records owners.

## Security review
- Confirm PDF storage remains outside wwwroot and no static route exposes it.
- Test using deployed PostgreSQL and reverse proxy, not only policy unit tests.
- Check every future endpoint or download route that reads letters applies LetterAccessService.
- Disabling an account or changing its role must invalidate the existing authentication cookie on the next request; verify both paths.


## Reporting Manager approval authorization tests

| Scenario | Expected result |
|---|---|
| Create a new letter | Draft; ReferenceNo remains NULL |
| Submit with active Reporting Manager | Pending Approval; assigned manager is snapshotted; no number |
| Creator attempts to approve while a manager is assigned | Denied, including direct POST |
| Assigned manager opens approval inbox | Only letters assigned to that manager are listed |
| Assigned manager reviews a letter outside normal department/showroom scope | Access only to that explicitly assigned pending letter |
| Assigned manager approves | Approved; one unique reference; decision and audit event committed atomically |
| Assigned manager rejects without a reason | Validation failure |
| Assigned manager rejects with a reason | Rejected; no reference; reason visible to creator |
| Creator edits and resubmits a rejected letter | New Pending Approval submission; no reference; current manager re-resolved |
| User has no Reporting Manager | Creator can approve own draft; no other user can |
| Reporting Manager is inactive or lacks approval permission | Submission blocked; never falls back to self-approval |
| Deactivate a user with pending approvals assigned to them | Denied until pending approvals are resolved |
| Remove approval permission from a role with pending approvals | Denied until pending approvals are resolved |
| Assign self as Reporting Manager or create a reporting cycle | Validation failure |
| Concurrent approvals in same numbering scope | Unique references; no duplicate allocation |
| Approval transaction fails | No partial approval, reference allocation, counter increment or audit decision |
| Existing issued letters are upgraded | Reference values remain unchanged; legacy numbered records remain issued |

These cases are implemented in the application/CI workflow to varying degrees. Passing the current CI workflow does not replace restored-legacy-database migration rehearsal, staging authorization tests or production acceptance.

Letterhead artwork access must permit the `settings.manage` policy as well as `letters.view`, without granting correspondence permissions to a settings-only account.

- [ ] Reset a user's password and verify that an existing authentication cookie is rejected on the next request.

- [ ] A settings.manage-only user can read the approved artwork asset but cannot access correspondence endpoints.
- [ ] A settings.manage-only user cannot POST shared letterhead layout, footer or reference settings; only Superadmin can save them.

- [ ] Custom role without correspondence permissions can be assigned without a department/showroom scope.
- [ ] Custom role with any correspondence permission requires at least one active department and showroom assignment.

## Content image access

- [ ] A user without correspondence create/edit permission cannot upload a content image.
- [ ] A non-image, spoofed MIME type, oversized image, invalid PNG/JPEG structure or image above the pixel/dimension limit is rejected.
- [ ] An uploader can retrieve their own unsaved image while composing a draft.
- [ ] Another user can retrieve an image only when it is referenced by a letter visible under their own scope or explicitly assigned approval workflow.
- [ ] A user cannot retrieve another user's unreferenced upload by guessing a filename.
- [ ] Image URLs are allowlisted by the shared sanitizer; remote and data-URI images are removed.
- [ ] An approved PDF embeds uploaded image content and the image remains available after coordinated backup/restore.

## Recovery acceptance

- [ ] Backup captures PostgreSQL, correspondence PDFs/content images, branding assets and the protected .env configuration.
- [ ] SHA-256 verification rejects a modified or incomplete backup.
- [ ] Restore creates a pre-restore backup and requires the exact confirmation phrase.
- [ ] Restore reproduces database records, PDFs, content images and approved letterhead artwork byte-for-byte in disposable CI/staging.
- [ ] Failed restore leaves the application stopped rather than serving partial state.

# LetterVault access-control test plan

## Authorization rule
- Administrator: all letters.
- User and ReadOnly: own letters OR letters whose department AND showroom both match active user assignments.
- Department and showroom are an intersection for shared access, not independent grants.
- Unknown and out-of-scope letter IDs return the same HTTP 404 response.
- Apply scope before filtering, counting, sorting, paging, details and PDF generation.

## Automated tests
The xUnit policy suite covers creator access, default deny, department/showroom intersection, multiple assignments, administrator bypass and legacy records without showroom metadata. CI runs it before the container smoke test.

## Required integration / acceptance tests
| Scenario | Expected result |
|---|---|
| User assigned HR + Kochi opens HR/Kochi letter created by another user | Allow |
| User assigned HR + Kochi opens HR/Thrissur | 404 |
| User assigned HR + Kochi opens Finance/Kochi | 404 |
| User assigned HR + Kochi opens Finance/Thrissur | 404 |
| User opens own letter outside assigned scope | Allow |
| User opens another user's legacy letter with no showroom | 404 |
| User changes Details URL to an out-of-scope ID | 404 |
| User requests an out-of-scope PDF URL directly | 404; no file bytes |
| Search for known out-of-scope reference | No row and no count leakage |
| Dashboard totals and pagination | Only authorized records included |
| User creates with unassigned department or showroom | Validation failure |
| User edits own letter to unassigned department or showroom | Validation failure |
| User edits another user's letter | 404 |
| ReadOnly attempts Create/Edit | Authorization denied |
| Non-admin attempts Archive/Restore | Authorization denied |
| Administrator opens any letter and PDF | Allow |
| Remove user's department or showroom assignment | Shared-scope access revoked on next request |

## Existing-data rollout
The schema upgrade adds nullable Letters.Showroom. It does not guess showroom ownership for historical letters. Until an Administrator reviews and assigns the correct showroom, non-admin visibility is limited to the original creator. Back up SQL data before deploying and verify historical letter access with records owners.

## Security review
- Confirm PDF storage remains outside wwwroot and no static route exposes it.
- Test using deployed SQL Server and reverse proxy, not only policy unit tests.
- Check every future endpoint or download route that reads letters applies LetterAccessService.
- Disabling an account or changing its role must invalidate the existing authentication cookie on the next request; verify both paths.

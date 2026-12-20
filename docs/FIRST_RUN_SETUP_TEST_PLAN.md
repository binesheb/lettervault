# First-run setup and Superadmin acceptance test plan

Run only against a disposable database or isolated staging copy. Do not reset production data.

## Fresh installation

1. Start LetterVault with an empty PostgreSQL database and no seeded administrator environment variables.
2. Open / and confirm the browser is routed to /Setup.
3. Confirm the setup form requests the one-time installer token, company name, Superadmin username, password and confirmation.
4. Submit an incorrect setup token and confirm it is rejected without creating a user.
5. Submit a weak password with the correct token and confirm password validation rejects it.
6. Submit valid values and confirm the browser redirects to /Account/Login.
7. Refresh /Setup and confirm it redirects to Login; no setup reset route is exposed.
8. Sign in with the Superadmin credentials.
9. Confirm the Superadmin can open Dashboard, Correspondence, Users, Organization, Letterhead and Audit.
10. Confirm Superadmin can view letters outside ordinary department/showroom scope.
11. Confirm the last active Superadmin cannot be disabled or demoted.
12. As Superadmin, grant Superadmin to a second active account and revoke it again; confirm the second account's old session is invalidated.

## Concurrency and restart

1. Submit two valid first-run requests concurrently against an empty database.
2. Confirm exactly one Superadmin is created and only one setup completion state exists.
3. Restart the application and confirm Setup remains closed and Login remains available.

## Custom role permissions

1. As Superadmin, create a custom role with letters.view and letters.pdf only.
2. Assign it to a user with active department and showroom scope.
3. Confirm the user can list and open only letters within the allowed scope and download PDFs.
4. Confirm Create, Edit, Archive, Restore, User administration, Organization and Letterhead endpoints return access denied.
5. Attempt each restricted endpoint by direct URL and POST, not only by hiding UI controls.
6. Add letters.create without letters.view and confirm role validation rejects the permission set.
7. Attempt to create or update a user with a role containing permissions beyond the acting user's own; confirm the request is rejected. Standard User/ReadOnly assignment remains available.
8. Change the role permissions while the user is signed in; confirm the stale session is rejected and the user must sign in again.
9. Confirm department AND showroom scope are both required for shared access: a letter matching both assignments is visible, while a letter matching only the department is not.
10. Attempt Create and Edit POSTs with an unassigned department or showroom and confirm server-side validation rejects them.
11. Confirm an in-scope custom archivist can archive and restore a letter, but direct Archive and Restore POSTs for an out-of-scope letter return 404.
12. Confirm an in-scope PDF download succeeds and an out-of-scope PDF request returns 404.
13. Create letters for two different showroom/department pairs and verify the reference format, financial year and independent 000001 counters.
14. Generate a PDF and verify the response is a valid PDF; confirm company and showroom profile details appear in the letter preview.

## Existing installation upgrade

1. Restore a copy of an existing LetterVault PostgreSQL database and all three persistent volumes into staging.
2. Record users, role assignments, letters, reference counters, PDF file count and branding logo.
3. Start the new version and confirm the idempotent compatibility schema patch and EF Core migration check completes.
4. Confirm existing users can still sign in; the existing Superadmin account and role permissions remain unchanged.
5. Confirm existing letters, reference numbers, PDFs, logo and counters remain unchanged.
6. Confirm setup is marked complete and /Setup cannot be re-entered.
7. Compare record counts and selected sample records before and after upgrade.

## Production gate

Do not deploy until all fresh-install, concurrency, restart, custom-permission and existing-install upgrade cases pass in staging.

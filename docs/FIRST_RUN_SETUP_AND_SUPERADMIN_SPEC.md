# First-Run Setup and Superadmin Access Specification

Status: Approved functional requirement
Date: 2026-12-13
Repository: binesheb/lettervault

## 1. First-run setup

A fresh LetterVault installation must present a browser-based first-run Setup page instead of the normal Login page.

The setup flow must:
1. Detect whether initial setup has been completed.
2. If no Superadmin exists and setup is incomplete, route anonymous visitors to the setup wizard.
3. Collect the company identity and the initial Superadmin account details.
4. Validate and persist the setup atomically; store only a strong password hash.
5. Mark setup complete only after the Superadmin and required initial configuration have been committed successfully.
6. Redirect to the normal Login page after completion.
7. Prevent public re-entry into setup after completion. Do not expose a setup reset route in production.
8. Be safe across application restarts and concurrent first requests. A database-level uniqueness/transaction strategy must prevent two initial Superadmins from being created by simultaneous setup submissions.

The setup page must not expose SQL Server credentials or require users to edit application source code.

## 2. Initial Superadmin

The first account created by the setup wizard is the **Superadmin**.

Superadmin has unrestricted access to every LetterVault module and all records, independent of department, showroom, creator, or ordinary role scope.

Superadmin capabilities include:
- All correspondence operations, including create, view, edit, archive, restore and PDF access.
- User account creation, activation/deactivation and password reset.
- Role and permission management.
- Department and showroom management and assignment.
- Company settings, branding, letterhead and reference-number configuration.
- Audit log access and administrative operations.

The Superadmin permission bypass must be enforced server-side, not merely by hiding or showing navigation links.

The system must prevent accidental removal of the last active Superadmin. Superadmin elevation must not be obtainable through a normal user-edit form or self-service registration.

## 3. Other users: role + organization scope

All accounts created after initial setup are governed by:
- **Role permissions:** determine which modules and actions are available (for example, view, create, edit, archive, restore, administer).
- **Department assignments:** determine which departmental records the user may access.
- **Showroom assignments:** apply where the record or workflow is showroom-scoped.

Effective access is the intersection of the user's granted role permissions and their assigned organization scope. A role must not grant access to records outside the user's scope, and a department assignment must not grant modules/actions excluded by the role.

Both UI navigation and every server-side controller/action/data query must enforce the same permission policy. Direct URL/API access must not bypass it.

## 4. Role and permission administration

The current code maps role names to only three fixed permission profiles (Administrator, User, ReadOnly). This is insufficient for the approved requirement.

Implementation must introduce an explicit, centrally defined module/action permission model. Administrators should be able to create named roles and assign allowed modules/actions, subject to Superadmin governance. Avoid relying on role-name string comparisons as the authorization system.

A practical initial permission matrix should cover:
- Dashboard
- Correspondence list and search
- Create correspondence
- Edit correspondence
- View/download PDF
- Archive and restore
- User administration
- Role and permission administration
- Department administration
- Showroom administration
- Company branding and letterhead
- Reference-number settings
- Audit logs

Use deny-by-default authorization. The Superadmin is the explicit system-wide exception.

## 5. Migration and deployment safety

- Existing SQL data, letter records, generated PDFs and branding must be preserved.
- Do not reset or recreate existing databases or Docker volumes to introduce setup.
- Existing installations with a seeded Administrator must be handled by an explicit, safe upgrade path; they must not unexpectedly become setup-open or lose access.
- The production deployment must not be updated until the new setup and authorization behavior passes build, automated tests and first-run/restart tests.
- Never use `docker compose down -v` or destructive volume/database operations for this change.

## 6. Required acceptance tests

1. Empty database: anonymous visitor is redirected to Setup, not Login.
2. Valid setup submission creates exactly one Superadmin and setup-complete state.
3. Setup completion redirects to Login.
4. Refresh/restart: Setup remains closed and Login is shown.
5. Concurrent setup submissions cannot create multiple Superadmins.
6. Setup endpoints reject attempts after completion.
7. Superadmin can access every module and record regardless of department/showroom assignment.
8. A normal role cannot access a module/action it has not been granted, including by direct URL.
9. A user cannot read or modify records outside assigned department/showroom scope even if their role allows the module.
10. Role or assignment changes take effect for existing sessions without stale permissions.
11. At least one active Superadmin must remain; ordinary administrators cannot promote themselves or another user to Superadmin.
12. Upgrade of an existing installation preserves users, roles, letters, counters, PDFs and branding.

## 7. Current implementation gap

At the time this specification was approved, the repository:
- Seeds an `Administrator` account from environment variables during database startup.
- Sends users to the Login page after installation.
- Uses fixed `Administrator`, `User`, and `ReadOnly` permission profiles.
- Has department and showroom scoping for correspondence, but not a complete configurable module/action permission matrix.

Therefore, this specification is a requirement baseline, not a claim that the application already implements the setup wizard or full permissions model.

# First-Run Setup and Superadmin Access Specification

**Status:** Approved functional baseline; current implementation is in main  
**Last reconciled:** 2026-12-20  
**Database:** PostgreSQL 18

## 1. First-run setup

A fresh LetterVault installation presents a browser-based Setup page instead of Login until the first Superadmin account is created.

The installer generates a one-time setup token and stores it in the protected `.env` file. The setup wizard collects:
- One-time setup token.
- Company name.
- Initial Superadmin username.
- Password and confirmation.

The server validates the token using a fixed-time comparison, validates the company/account/password fields, hashes the password with BCrypt, and commits the initial account, role and setup-complete state in a PostgreSQL transaction protected by a transaction-scoped advisory lock.

Setup is closed after completion. If setup is already complete or a user already exists, the wizard redirects to Login. The installer token is not a password and must not be exposed in URLs, logs or tickets.

## 2. Initial Superadmin

The first account created by the setup wizard is Superadmin. Superadmin has global access to correspondence and administrative modules, independent of ordinary department/showroom scope.

Superadmin can:
- View and manage correspondence globally.
- Manage users, active status, password resets and role assignments.
- Manage departments and showrooms.
- Manage shared company settings, letterhead and reference numbering.
- View audit records.
- Grant/revoke Superadmin status, subject to last-active-Superadmin safeguards.

Superadmin access is a separate database-backed flag and server-side policy, not an ordinary role form value. The application revalidates active status, role permissions and Superadmin state on authenticated requests so stale cookies cannot retain revoked access.

## 3. Roles, permissions and organization scope

Role permissions are stored as a validated permission set. The current catalog includes dashboard, correspondence view/create/edit/PDF/archive/approve, user administration, organization administration, settings and audit permissions. Custom roles may use only permissions in this catalog.

The effective access rule is the intersection of:
1. The user's active role permissions.
2. The user's active department and showroom scope.

Superadmin is the explicit global-scope exception. Other users may access their own letters and letters whose department AND showroom both match their active assignments. Approval assignment grants only the minimum additional access needed to review that specific pending item and the final item they personally decided.

The server enforces policies on controllers and data queries; hiding navigation controls is not authorization. Direct GET/POST requests must be covered by integration tests.

## 4. Setup and governance safeguards

- Passwords are BCrypt-hashed; plaintext passwords are never stored.
- Setup POST is rate-limited to three requests per client IP per minute.
- Login POST is rate-limited to five requests per client IP per minute.
- Setup creation is serialized by a PostgreSQL transaction-scoped advisory lock.
- Only Superadmin can grant or revoke Superadmin status.
- The last active Superadmin cannot be disabled or demoted.
- A Superadmin with pending assigned approvals cannot be demoted until those approvals are resolved.
- Role/permission or Superadmin changes invalidate stale sessions on the next request.
- Reporting Manager assignment rejects inactive approvers, self-reporting and circular relationships.

## 5. Database and migration boundary

The supported clean-install platform is PostgreSQL 18 with Npgsql EF Core 10. Startup applies the checked-in EF Core migration and then runs the idempotent seeder. Startup also applies an idempotent compatibility patch for the semantic letterhead-layout column on PostgreSQL databases that already recorded the single baseline migration.

The release does not import existing SQL Server users, letters, counters, audit history, PDFs or branding. The destructive `reinstall.sh` is a separate operator action and must never be run unless all LetterVault persistent data may be permanently deleted.

## 6. Acceptance tests

- Empty PostgreSQL database routes anonymous visitors to Setup.
- Invalid or missing setup token is rejected without creating an account.
- Weak password and mismatched confirmation are rejected.
- Valid setup creates exactly one Superadmin and one setup-complete state.
- Concurrent setup submissions cannot create multiple initial Superadmins.
- Setup remains closed after refresh and application restart.
- Superadmin can access all administrative modules and correspondence scopes.
- Custom roles cannot be granted permissions outside the catalog or beyond the acting administrator's authority.
- Role and Superadmin changes invalidate stale sessions.
- Last active Superadmin cannot be disabled or demoted.
- Direct requests to forbidden endpoints are denied.
- Existing PostgreSQL data survives a normal application update and compatible schema startup patch.
- SQL Server data migration is not claimed or implied.

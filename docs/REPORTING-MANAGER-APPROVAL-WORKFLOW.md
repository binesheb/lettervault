# Reporting Manager Approval Workflow

**Status:** Implemented on main; current CI smoke coverage exists. Failure-injection, migration rehearsal and staging acceptance remain open.  
**Scope:** Letter creation, approval, reference numbering, user administration and audit  
**Decision:** Reporting Manager assignment is optional. A user without an assigned Reporting Manager may approve their own letters.

## 1. Business workflow

1. An authorised user creates or edits a letter. The letter is saved as **Draft**.
2. A draft has no official reference number. The reference field is empty/null in persisted data; the UI may display “Assigned after approval”.
3. The creator submits the draft for approval.
4. If the creator has an active Reporting Manager assigned, the letter enters **Pending Approval** and is routed to that manager. Only the assigned manager may approve or reject it.
5. If the creator has no Reporting Manager assigned at submission time, the creator may approve their own draft.
6. On successful approval, the system allocates the official reference number and records the approval event. Only then does the letter become an issued/approved correspondence record.
7. A rejection requires a reason and returns the letter to the creator for correction. A corrected letter must be resubmitted and approved again before numbering.

## 2. User administration

- Add an optional **Reporting Manager** field to user creation and editing.
- The selection must reference an existing active user; do not allow a user to report to themselves.
- Initially support one direct Reporting Manager per user. Multi-level approval chains and delegation are out of scope.
- A Reporting Manager must be an active account to receive and act on pending approvals.
- Deactivation of a Reporting Manager is blocked while pending approvals are assigned to that account. Changing or removing a creator's Reporting Manager assignment affects future submissions only; in-flight letters retain the approver snapshot captured at submission and cannot become self-approvable. Explicit reassignment of an in-flight approval is not part of this release.
- Changes to a user's Reporting Manager must be audit logged.
- Prevent circular reporting relationships (including indirect cycles).

## 3. Authorization rules

- A user can create and edit their own Draft or Rejected letters, subject to existing department/showroom scope and permissions.
- When a Reporting Manager is assigned, only that manager can approve/reject the submitted letter. The creator cannot bypass the manager by changing their own profile or submitting again.
- When no Reporting Manager is assigned, the creator may approve their own submitted draft.
- Superadmin or Administrator status alone must not silently bypass an assigned Reporting Manager decision. Any emergency override must be a separately permissioned, explicitly audited action if introduced in a future requirement.
- Users may see pending approvals assigned to them, but must not gain access to unrelated letters outside their existing scope unless the approval assignment explicitly grants the minimum access required to review that letter.
- Approval/rejection endpoints must enforce all rules server-side; hiding buttons is not authorization.

## 4. State model

| State | Meaning | Reference number |
|---|---|---|
| Draft | Created and editable by creator; not submitted | None |
| Pending Approval | Submitted to assigned Reporting Manager, or awaiting self-approval when no manager is assigned | None |
| Rejected | Returned to creator with mandatory rejection reason | None |
| Approved | Approved by the assigned manager, or self-approved when no manager is assigned | Allocated |
| Archived | An approved record archived under existing archive permissions | Retained |

A resubmission after rejection returns to Pending Approval. The approver is resolved according to the creator's Reporting Manager assignment at the time of resubmission. The system must preserve the previous rejection and submission/decision history.

## 5. Reference numbering and transaction safety

- Do not reserve or allocate an official number on draft creation or submission.
- Allocate the reference number only as part of successful approval.
- Approval state transition, counter increment, reference assignment and approval audit event must be atomic. A failed approval must not leave a numbered or partially approved record.
- Use the existing concurrency-safe reference counter mechanism. Enforce uniqueness at the database level.
- A rejected or abandoned draft must never consume a reference number.
- Once approved, the reference number is immutable. Editing an approved letter must follow an explicit amendment/reapproval policy; it must not silently change issued content or number.

## 6. Audit and history

Record, at minimum:
- Letter created and draft saved.
- Submission, submitter and timestamp.
- Approval/rejection decision, actor and timestamp.
- Rejection reason.
- Reference number allocated and numbering scope.
- Reporting Manager assignment changes and any pending-approval reassignment.
- Resubmissions and relevant content changes.

Audit records must identify the actor and target letter/user, and must not be editable through normal application workflows.

## 7. Acceptance criteria

- [x] New letters are persisted as Draft with no reference number.
- [x] Saving and submitting a draft do not increment any numbering counter.
- [x] With an active Reporting Manager assigned, submission routes to that manager; creator self-approval is denied.
- [x] Only the assigned manager can approve or reject the pending letter.
- [x] Without a Reporting Manager, the creator can approve their own letter.
- [x] Rejection requires a reason, assigns no number and allows creator correction/resubmission.
- [x] Successful approval assigns exactly one unique reference number.
- [x] Concurrent approvals cannot allocate duplicate numbers.
- [ ] Failed approval transactions leave no partial approval, reference assignment or counter increment.
- [ ] Manager assignment rejects inactive, self-referential and circular relationships.
- [ ] Manager deactivation/removal cannot silently convert pending manager approval into self-approval.
- [ ] An active Reporting Manager cannot be disabled or lose approval permission while active direct reports remain assigned.
- [x] Authorization is tested for direct HTTP requests and cross-scope access.
- [ ] Audit history is complete for creation, submission, decision, numbering and manager assignment changes.
- [ ] Existing issued correspondence and reference numbers remain unchanged during upgrade.

**CI evidence:** The current GitHub Actions workflow runs against disposable PostgreSQL and exercises setup, authentication, correspondence scope, approval/rejection/resubmission, PDF generation and concurrent reference allocation. See [the current implementation status](IMPLEMENTATION_STATUS.md) for the exact passing commit/run. Failure-injection rollback verification, a restored pre-change PostgreSQL upgrade rehearsal, remaining administrative edge cases and staging acceptance remain open.

## 8. Required implementation sequence

1. Preserve the implemented nullable reference model and checked-in PostgreSQL schema constraints.
2. Maintain manager assignment validation, approval snapshots and direct-route authorization.
3. Add failure-injection tests for rollback of approval, reference counter and audit event.
4. Rehearse compatible PostgreSQL upgrades against a restored representative database.
5. Complete audit coverage and MVC negative-route tests.
6. Validate the workflow on staging with real business roles and assignments.

## 9. Non-goals and open design constraints

- Multi-level approval chains, proxy/delegated approvals and parallel approval are not included.
- No administrator bypass is implied by this requirement.
- Existing approved/issued correspondence must be treated as legacy Approved records during migration; never renumber it.
- The current PostgreSQL schema permits a null ReferenceNo for Draft, Pending Approval and Rejected records; approval assigns the reference transactionally. This workflow is implemented, but rollback failure-injection and staging acceptance remain release gates.

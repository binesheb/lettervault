-- Run only on a disposable performance-test database after first-run setup.
-- Adds 100,000 synthetic approved letters owned by the active Superadmin.
-- This does not allocate production reference counters and must never be run on live data.
\set ON_ERROR_STOP on
BEGIN;
DO $$
DECLARE
    actor_id integer;
    department_name varchar(100);
    showroom_name varchar(150);
BEGIN
    SELECT "Id" INTO actor_id FROM "Users"
      WHERE "IsActive" = true AND "IsSuperAdmin" = true
      ORDER BY "Id" LIMIT 1;
    SELECT "Name" INTO department_name FROM "Departments"
      WHERE "IsActive" = true ORDER BY "Id" LIMIT 1;
    SELECT "Name" INTO showroom_name FROM "Showrooms"
      WHERE "IsActive" = true ORDER BY "Id" LIMIT 1;
    IF actor_id IS NULL OR department_name IS NULL OR showroom_name IS NULL THEN
        RAISE EXCEPTION 'Complete first-run setup and create an active department and showroom before seeding load-test data.';
    END IF;

    INSERT INTO "Letters"
      ("ReferenceNo", "LetterDate", "Department", "Showroom", "Subject", "ContentHtml",
       "Status", "ApproverUserId", "SubmittedDate", "DecisionById", "DecisionDate",
       "RejectionReason", "PdfFilePath", "LetterheadSnapshotJson", "CreatedById",
       "CreatedDate", "ModifiedById", "ModifiedDate")
    SELECT
      'LOADTEST/' || lpad(n::text, 10, '0'),
      (CURRENT_DATE - ((n % 3650)::integer))::timestamp without time zone,
      department_name, showroom_name,
      'Load test correspondence ' || n,
      '<p>Synthetic performance-test record ' || n || '</p>',
      'Approved', actor_id, now(), actor_id, now(),
      NULL, NULL, NULL, actor_id, now(), NULL, NULL
    FROM generate_series(1, 100000) AS n
    ON CONFLICT ("ReferenceNo") DO NOTHING;
END $$;
COMMIT;

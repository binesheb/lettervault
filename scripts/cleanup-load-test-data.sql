-- Run only against the disposable performance-test database.
-- Deletes only the synthetic rows inserted by seed-load-test-data.sql and drafts
-- created by tests/load/lettervault.js. Review the affected row count first.
BEGIN;
SELECT count(*) AS rows_to_delete FROM "Letters"
WHERE "ReferenceNo" LIKE 'LOADTEST/%'
   OR "Subject" LIKE 'Load test draft VU %';
DELETE FROM "Letters"
WHERE "ReferenceNo" LIKE 'LOADTEST/%'
   OR "Subject" LIKE 'Load test draft VU %';
COMMIT;

-- Run after bidagg_schema.sql, in the same database, as an administrator. Replace the password first and do not commit it.
-- The application's login can use BidAggregator's own tables only: it cannot read or change the newspaper's tables in dbo.
CREATE USER bidagg_app WITH PASSWORD = 'REPLACE_WITH_A_LONG_RANDOM_PASSWORD';
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::bidagg TO bidagg_app;
-- Invoice numbers come from a sequence.
GRANT UPDATE ON OBJECT::bidagg.InvoiceNumbers TO bidagg_app;

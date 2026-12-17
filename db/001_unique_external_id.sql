-- Change 3 - One row per customer. Remove existing duplicates before creating the index.

SELECT ExternalId, COUNT(*) AS Copies
FROM dbo.Customers
GROUP BY ExternalId
HAVING COUNT(*) > 1;

CREATE UNIQUE INDEX UX_Customers_ExternalId
    ON dbo.Customers (ExternalId);

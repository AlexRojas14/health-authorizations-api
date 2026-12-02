/*
  Bulk test data for performance checks of the authorization queries.

  Generates @Total authorizations (two services each) for active affiliates and
  active clinics, spread over the last three years; 10 % of them are inactive.
  Amounts follow the general cost-sharing policy so every CHECK constraint holds.
  Ids are reserved from the AuthorizationIds sequence, so the API keeps working
  normally afterwards.

  Run it with scripts/database/seed-bulk.ps1 (replaces __TOTAL__), or edit the
  value below and execute it with any SQL client against HealthAuthorizations.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
-- Required to write to tables with filtered indexes (sqlcmd turns it off by default).
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

DECLARE @Total int = __TOTAL__;
DECLARE @BatchSize int = 20000;
DECLARE @Done int = 0;
DECLARE @Size int;
DECLARE @FirstValue sql_variant;
DECLARE @FirstId bigint;
DECLARE @Today date = CAST(SYSDATETIMEOFFSET() AS date);
DECLARE @InsurerPercentage decimal(5, 2) =
    (SELECT TOP (1) InsurerPercentage FROM dbo.CostSharingPolicies
     WHERE ServiceTypeId IS NULL AND ValidFrom <= @Today AND (ValidTo IS NULL OR ValidTo >= @Today)
     ORDER BY ValidFrom DESC);

IF @InsurerPercentage IS NULL
    THROW 50000, 'No general cost-sharing policy in force.', 1;

DROP TABLE IF EXISTS #Affiliates;
DROP TABLE IF EXISTS #Providers;
DROP TABLE IF EXISTS #Lines;

SELECT ROW_NUMBER() OVER (ORDER BY a.Id) - 1 AS Idx, a.Id, a.PolicyholderId, p.IntermediaryId
INTO #Affiliates
FROM dbo.Affiliates a
JOIN dbo.Policyholders p ON p.Id = a.PolicyholderId
WHERE a.IsActive = 1;
DECLARE @AffiliateCount int = @@ROWCOUNT;

-- Clinics (provider type 3) may authorize service types 1 to 5.
SELECT ROW_NUMBER() OVER (ORDER BY Id) - 1 AS Idx, Id
INTO #Providers
FROM dbo.Providers
WHERE IsActive = 1 AND ProviderTypeId = 3;
DECLARE @ProviderCount int = @@ROWCOUNT;

CREATE TABLE #Lines
(
    Id bigint NOT NULL,
    K int NOT NULL,
    Line int NOT NULL,
    ServiceTypeId int NOT NULL,
    Claimed decimal(18, 2) NOT NULL,
    Insurer decimal(18, 2) NOT NULL
);

WHILE @Done < @Total
BEGIN
    SET @Size = CASE WHEN @Total - @Done < @BatchSize THEN @Total - @Done ELSE @BatchSize END;

    EXEC sys.sp_sequence_get_range
        @sequence_name = N'dbo.AuthorizationIds',
        @range_size = @Size,
        @range_first_value = @FirstValue OUTPUT;
    SET @FirstId = CAST(@FirstValue AS bigint);

    TRUNCATE TABLE #Lines;

    WITH Numbers AS
    (
        SELECT TOP (@Size) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS N
        FROM sys.all_objects a CROSS JOIN sys.all_objects b
    ),
    Lines AS
    (
        SELECT @FirstId + n.N AS Id,
               @Done + n.N AS K,
               l.Line,
               1 + ((@Done + n.N + l.Line * 2) % 5) AS ServiceTypeId,
               CAST(100 + ((CAST(@Done + n.N AS bigint) * 7919 + l.Line * 104729) % 50000) / 100.0 AS decimal(18, 2)) AS Claimed
        FROM Numbers n
        CROSS JOIN (VALUES (1), (2)) l(Line)
    )
    INSERT INTO #Lines (Id, K, Line, ServiceTypeId, Claimed, Insurer)
    SELECT Id, K, Line, ServiceTypeId, Claimed,
           CAST(ROUND(Claimed * @InsurerPercentage / 100, 2) AS decimal(18, 2))
    FROM Lines;

    BEGIN TRANSACTION;

    INSERT INTO dbo.Authorizations
        (Id, Number, AffiliateId, ProviderId, PolicyholderId, IntermediaryId, AuthorizationDate,
         Diagnosis, Status, DeactivationReason, DeactivatedAt,
         TotalClaimedAmount, TotalInsurerAmount, TotalAffiliateAmount, CreatedAt, CreatedBy)
    SELECT t.Id,
           CONCAT('AUT-', YEAR(@Today), '-',
                  RIGHT(CONCAT('00000000', t.Id), CASE WHEN LEN(t.Id) > 8 THEN LEN(t.Id) ELSE 8 END)),
           a.Id,
           p.Id,
           a.PolicyholderId,
           a.IntermediaryId,
           DATEADD(DAY, -(t.K % 1095), @Today),
           N'Carga masiva de prueba',
           CASE WHEN t.K % 10 = 0 THEN 2 ELSE 1 END,
           CASE WHEN t.K % 10 = 0 THEN N'Inactivada por la carga de prueba' END,
           CASE WHEN t.K % 10 = 0 THEN SYSDATETIMEOFFSET() END,
           t.Claimed,
           t.Insurer,
           t.Claimed - t.Insurer,
           SYSDATETIMEOFFSET(),
           N'bulk-seed'
    FROM (SELECT Id, K, SUM(Claimed) AS Claimed, SUM(Insurer) AS Insurer FROM #Lines GROUP BY Id, K) t
    JOIN #Affiliates a ON a.Idx = t.K % @AffiliateCount
    JOIN #Providers p ON p.Idx = t.K % @ProviderCount;

    INSERT INTO dbo.AuthorizationDetails
        (AuthorizationId, ServiceTypeId, Description, ClaimedAmount, InsurerPercentage, InsurerAmount, AffiliateAmount)
    SELECT Id, ServiceTypeId, CONCAT(N'Servicio de prueba ', Line), Claimed, @InsurerPercentage, Insurer, Claimed - Insurer
    FROM #Lines;

    COMMIT TRANSACTION;

    SET @Done += @Size;
    RAISERROR('%d / %d authorizations', 0, 1, @Done, @Total) WITH NOWAIT;
END;

-- Refresh statistics so the optimizer sees the new data distribution.
UPDATE STATISTICS dbo.Authorizations;
UPDATE STATISTICS dbo.AuthorizationDetails;

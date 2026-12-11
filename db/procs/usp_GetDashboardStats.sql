CREATE OR ALTER PROCEDURE dbo.usp_GetDashboardStats
    @From DATETIME2(3) = NULL,
    @To   DATETIME2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Result set 1: counts by status
    SELECT r.Status AS [Key], COUNT(*) AS [Count]
    FROM dbo.ServiceRequests r
    WHERE (@From IS NULL OR r.CreatedAt >= @From) AND (@To IS NULL OR r.CreatedAt < @To)
    GROUP BY r.Status;

    -- Result set 2: counts by department (unrouted requests grouped as 'Unassigned')
    SELECT COALESCE(d.Name, N'Unassigned') AS [Key], COUNT(*) AS [Count]
    FROM dbo.ServiceRequests r
    LEFT JOIN dbo.Departments d ON d.Id = r.DepartmentId
    WHERE (@From IS NULL OR r.CreatedAt >= @From) AND (@To IS NULL OR r.CreatedAt < @To)
    GROUP BY COALESCE(d.Name, N'Unassigned');

    -- Result set 3: counts by priority (untriaged grouped as 'Unset')
    SELECT COALESCE(r.Priority, N'Unset') AS [Key], COUNT(*) AS [Count]
    FROM dbo.ServiceRequests r
    WHERE (@From IS NULL OR r.CreatedAt >= @From) AND (@To IS NULL OR r.CreatedAt < @To)
    GROUP BY COALESCE(r.Priority, N'Unset');

    -- Result set 4: single summary row
    SELECT
        COUNT(*) AS Total,
        SUM(CASE WHEN r.AssignedToUserId IS NULL AND r.Status NOT IN (N'Resolved', N'Closed') THEN 1 ELSE 0 END) AS UnassignedOpen,
        CAST(AVG(CASE WHEN r.ResolvedAt IS NOT NULL
                      THEN DATEDIFF(MINUTE, r.CreatedAt, r.ResolvedAt) / 60.0 END) AS DECIMAL(10, 2)) AS AvgResolutionHours
    FROM dbo.ServiceRequests r
    WHERE (@From IS NULL OR r.CreatedAt >= @From) AND (@To IS NULL OR r.CreatedAt < @To);
END

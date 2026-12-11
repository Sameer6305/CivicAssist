CREATE OR ALTER PROCEDURE dbo.usp_AssignRequest
    @RequestId       INT,
    @AssigneeUserId  INT,
    @ChangedByUserId INT,
    @Note            NVARCHAR(1000) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @Status NVARCHAR(20), @OldAssignee INT;

        SELECT @Status = Status, @OldAssignee = AssignedToUserId
        FROM dbo.ServiceRequests WITH (UPDLOCK, HOLDLOCK)
        WHERE Id = @RequestId;

        IF @Status IS NULL
            THROW 50001, 'Service request not found.', 1;

        IF @Status IN (N'Resolved', N'Closed')
            THROW 50002, 'Resolved or closed requests cannot be assigned.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Id = @AssigneeUserId AND Role = N'Staff')
            THROW 50003, 'Assignee must be an existing staff user.', 1;

        UPDATE dbo.ServiceRequests
        SET AssignedToUserId = @AssigneeUserId,
            Status = CASE WHEN Status = N'Open' THEN N'Assigned' ELSE Status END,
            UpdatedAt = SYSUTCDATETIME()
        WHERE Id = @RequestId;

        INSERT dbo.RequestHistory (RequestId, Action, OldValue, NewValue, ChangedByUserId, Note, CreatedAt)
        VALUES (@RequestId, N'Assigned',
                CAST(@OldAssignee AS NVARCHAR(200)), CAST(@AssigneeUserId AS NVARCHAR(200)),
                @ChangedByUserId, @Note, SYSUTCDATETIME());

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END

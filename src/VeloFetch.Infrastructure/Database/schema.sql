-- ==========================================
-- VeloFetch Database Schema Setup Script
-- Database Engine: Microsoft SQL Server
-- Note: This script is idempotent. It can be run multiple times safely.
-- ==========================================

-- 1. Create the Database if it does not exist (Optional context check)
IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'VeloFetchDb')
BEGIN
    CREATE DATABASE VeloFetchDb;
END
GO

USE VeloFetchDb;
GO

-- 2. Create the 'ApplicationLogs' Table for application observability
IF OBJECT_ID('dbo.ApplicationLogs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApplicationLogs (
        Id BIGINT IDENTITY(1,1) PRIMARY KEY,
        LogLevel NVARCHAR(50) NOT NULL, -- Info, Warning, Error, Critical
        Message NVARCHAR(MAX) NOT NULL,
        Exception NVARCHAR(MAX) NULL,
        Timestamp DATETIME NOT NULL DEFAULT GETDATE(),
        Source NVARCHAR(200) NULL
    );

    ALTER TABLE dbo.ApplicationLogs
    ADD CONSTRAINT CK_ApplicationLogs_LogLevel CHECK (LogLevel IN ('Info', 'Warning', 'Error', 'Critical'));

    -- Create index on Timestamp for fast log queries
    CREATE NONCLUSTERED INDEX IX_ApplicationLogs_Timestamp 
    ON dbo.ApplicationLogs(Timestamp DESC);
END
ELSE
BEGIN
    IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE name = 'CK_ApplicationLogs_LogLevel')
    BEGIN
        ALTER TABLE dbo.ApplicationLogs
        ADD CONSTRAINT CK_ApplicationLogs_LogLevel CHECK (LogLevel IN ('Info', 'Warning', 'Error', 'Critical'));
    END

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name = 'IX_ApplicationLogs_Timestamp' AND object_id = OBJECT_ID('dbo.ApplicationLogs'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_ApplicationLogs_Timestamp
        ON dbo.ApplicationLogs(Timestamp DESC);
    END
END
GO

-- 3. Create the 'DownloadJobs' Table for History & Queue persistence
IF OBJECT_ID('dbo.DownloadJobs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.DownloadJobs (
        Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
        Title NVARCHAR(500) NOT NULL,
        Url NVARCHAR(2048) NOT NULL,
        FormatId NVARCHAR(100) NULL,
        Resolution NVARCHAR(100) NULL,
        FilePath NVARCHAR(1000) NULL,
        Status NVARCHAR(50) NOT NULL DEFAULT 'Pending' CONSTRAINT CK_DownloadJobs_Status CHECK (Status IN ('Pending', 'Downloading', 'Paused', 'Completed', 'Failed', 'Cancelled')),
        TotalSize BIGINT NOT NULL DEFAULT 0,
        DownloadedSize BIGINT NOT NULL DEFAULT 0,
        Speed NVARCHAR(100) NULL,
        ErrorMessage NVARCHAR(MAX) NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        FinishedAt DATETIME NULL
    );

    -- Create non-clustered index on CreatedAt for fast history queries
    CREATE NONCLUSTERED INDEX IX_DownloadJobs_CreatedAt 
    ON dbo.DownloadJobs(CreatedAt DESC);
    
    -- Create non-clustered index on Status for quick queue retrieval
    CREATE NONCLUSTERED INDEX IX_DownloadJobs_Status 
    ON dbo.DownloadJobs(Status);
END
ELSE
BEGIN
    -- Ensure constraint CK_DownloadJobs_Status exists even if table was created previously
    IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE name = 'CK_DownloadJobs_Status')
    BEGIN
        ALTER TABLE dbo.DownloadJobs ADD CONSTRAINT CK_DownloadJobs_Status CHECK (Status IN ('Pending', 'Downloading', 'Paused', 'Completed', 'Failed', 'Cancelled'));
    END

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name = 'IX_DownloadJobs_CreatedAt' AND object_id = OBJECT_ID('dbo.DownloadJobs'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_DownloadJobs_CreatedAt
        ON dbo.DownloadJobs(CreatedAt DESC);
    END

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name = 'IX_DownloadJobs_Status' AND object_id = OBJECT_ID('dbo.DownloadJobs'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_DownloadJobs_Status
        ON dbo.DownloadJobs(Status);
    END
END
GO

-- 4. Create the 'ApplicationSettings' Table for persistence of user configuration
IF OBJECT_ID('dbo.ApplicationSettings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApplicationSettings (
        SettingKey NVARCHAR(100) PRIMARY KEY,
        SettingValue NVARCHAR(MAX) NOT NULL,
        Description NVARCHAR(500) NULL,
        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- 5. Seed Default Settings if they do not exist
-- Default Download Directory
IF NOT EXISTS (SELECT 1 FROM dbo.ApplicationSettings WHERE SettingKey = 'DownloadDirectory')
BEGIN
    INSERT INTO dbo.ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES ('DownloadDirectory', '%USERPROFILE%\Downloads\VeloFetch', 'Default path where downloaded videos/audio are saved', GETDATE());
END

-- Max Concurrent Downloads
IF NOT EXISTS (SELECT 1 FROM dbo.ApplicationSettings WHERE SettingKey = 'MaxConcurrentDownloads')
BEGIN
    INSERT INTO dbo.ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES ('MaxConcurrentDownloads', '2', 'Number of simultaneous downloads allowed in the queue', GETDATE());
END

-- Speed Limit (0 = Unlimited)
IF NOT EXISTS (SELECT 1 FROM dbo.ApplicationSettings WHERE SettingKey = 'SpeedLimit')
BEGIN
    INSERT INTO dbo.ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES ('SpeedLimit', '0', 'Download speed limit in Bytes per second. 0 means no limit.', GETDATE());
END

-- Default UI Theme (Dark / Light)
IF NOT EXISTS (SELECT 1 FROM dbo.ApplicationSettings WHERE SettingKey = 'Theme')
BEGIN
    INSERT INTO dbo.ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES ('Theme', 'Dark', 'UI Color Theme (Light or Dark)', GETDATE());
END

-- Default UI Language (en = English, ar = Arabic)
IF NOT EXISTS (SELECT 1 FROM dbo.ApplicationSettings WHERE SettingKey = 'Language')
BEGIN
    INSERT INTO dbo.ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES ('Language', 'en', 'App language code (en for English, ar for Arabic)', GETDATE());
END

-- Auto update yt-dlp binary (True / False)
IF NOT EXISTS (SELECT 1 FROM dbo.ApplicationSettings WHERE SettingKey = 'AutoUpdateYtDlp')
BEGIN
    INSERT INTO dbo.ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
    VALUES ('AutoUpdateYtDlp', 'True', 'Enable or disable automatic checks/updates for the yt-dlp binary', GETDATE());
END
GO


-- ==========================================
-- 6. Stored Procedures Setup (with TRY...CATCH & Transactions where required)
-- ==========================================

-- sp_AddLog
IF OBJECT_ID('dbo.sp_AddLog', 'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_AddLog;
GO
CREATE PROCEDURE dbo.sp_AddLog
    @LogLevel NVARCHAR(50),
    @Message NVARCHAR(MAX),
    @Exception NVARCHAR(MAX),
    @Source NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        
        INSERT INTO dbo.ApplicationLogs (LogLevel, Message, Exception, Source)
        VALUES (@LogLevel, @Message, @Exception, @Source);
        
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- sp_GetDownloadJobById
IF OBJECT_ID('dbo.sp_GetDownloadJobById', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_GetDownloadJobById;
GO
CREATE PROCEDURE dbo.sp_GetDownloadJobById
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Title, Url, FormatId, Resolution, FilePath, Status, TotalSize, DownloadedSize, Speed, ErrorMessage, CreatedAt, FinishedAt
    FROM dbo.DownloadJobs 
    WHERE Id = @Id;
END;
GO

-- sp_GetAllDownloadJobs
IF OBJECT_ID('dbo.sp_GetAllDownloadJobs', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_GetAllDownloadJobs;
GO
CREATE PROCEDURE dbo.sp_GetAllDownloadJobs
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Title, Url, FormatId, Resolution, FilePath, Status, TotalSize, DownloadedSize, Speed, ErrorMessage, CreatedAt, FinishedAt
    FROM dbo.DownloadJobs 
    ORDER BY CreatedAt DESC;
END;
GO

-- sp_GetActiveDownloadJobs
IF OBJECT_ID('dbo.sp_GetActiveDownloadJobs', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_GetActiveDownloadJobs;
GO
CREATE PROCEDURE dbo.sp_GetActiveDownloadJobs
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Title, Url, FormatId, Resolution, FilePath, Status, TotalSize, DownloadedSize, Speed, ErrorMessage, CreatedAt, FinishedAt
    FROM dbo.DownloadJobs 
    WHERE Status IN ('Pending', 'Downloading', 'Paused')
    ORDER BY CreatedAt ASC;
END;
GO

-- sp_AddDownloadJob
IF OBJECT_ID('dbo.sp_AddDownloadJob', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_AddDownloadJob;
GO
CREATE PROCEDURE dbo.sp_AddDownloadJob
    @Id UNIQUEIDENTIFIER,
    @Title NVARCHAR(500),
    @Url NVARCHAR(2048),
    @FormatId NVARCHAR(100),
    @Resolution NVARCHAR(100),
    @FilePath NVARCHAR(1000),
    @Status NVARCHAR(50),
    @TotalSize BIGINT,
    @DownloadedSize BIGINT,
    @Speed NVARCHAR(100),
    @ErrorMessage NVARCHAR(MAX),
    @CreatedAt DATETIME,
    @FinishedAt DATETIME
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        
        INSERT INTO dbo.DownloadJobs (
            Id, Title, Url, FormatId, Resolution, FilePath, Status, 
            TotalSize, DownloadedSize, Speed, ErrorMessage, CreatedAt, FinishedAt
        )
        VALUES (
            @Id, @Title, @Url, @FormatId, @Resolution, @FilePath, @Status, 
            @TotalSize, @DownloadedSize, @Speed, @ErrorMessage, @CreatedAt, @FinishedAt
        );
        
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- sp_UpdateDownloadJob
IF OBJECT_ID('dbo.sp_UpdateDownloadJob', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_UpdateDownloadJob;
GO
CREATE PROCEDURE dbo.sp_UpdateDownloadJob
    @Id UNIQUEIDENTIFIER,
    @Title NVARCHAR(500),
    @Url NVARCHAR(2048),
    @FormatId NVARCHAR(100),
    @Resolution NVARCHAR(100),
    @FilePath NVARCHAR(1000),
    @Status NVARCHAR(50),
    @TotalSize BIGINT,
    @DownloadedSize BIGINT,
    @Speed NVARCHAR(100),
    @ErrorMessage NVARCHAR(MAX),
    @FinishedAt DATETIME
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        
        UPDATE dbo.DownloadJobs 
        SET Title = @Title,
            Url = @Url,
            FormatId = @FormatId,
            Resolution = @Resolution,
            FilePath = @FilePath,
            Status = @Status,
            TotalSize = @TotalSize,
            DownloadedSize = @DownloadedSize,
            Speed = @Speed,
            ErrorMessage = @ErrorMessage,
            FinishedAt = @FinishedAt
        WHERE Id = @Id;
        
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- sp_DeleteDownloadJob
IF OBJECT_ID('dbo.sp_DeleteDownloadJob', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_DeleteDownloadJob;
GO
CREATE PROCEDURE dbo.sp_DeleteDownloadJob
    @Id UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        
        DELETE FROM dbo.DownloadJobs WHERE Id = @Id;
        
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- sp_GetApplicationSetting
IF OBJECT_ID('dbo.sp_GetApplicationSetting', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_GetApplicationSetting;
GO
CREATE PROCEDURE dbo.sp_GetApplicationSetting
    @SettingKey NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SettingValue FROM dbo.ApplicationSettings WHERE SettingKey = @SettingKey;
END;
GO

-- sp_SetApplicationSetting
IF OBJECT_ID('dbo.sp_SetApplicationSetting', 'P') IS NOT NULL 
    DROP PROCEDURE dbo.sp_SetApplicationSetting;
GO
CREATE PROCEDURE dbo.sp_SetApplicationSetting
    @SettingKey NVARCHAR(100),
    @SettingValue NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        
        IF EXISTS (SELECT 1 FROM dbo.ApplicationSettings WHERE SettingKey = @SettingKey)
        BEGIN
            UPDATE dbo.ApplicationSettings 
            SET SettingValue = @SettingValue, 
                UpdatedAt = GETDATE() 
            WHERE SettingKey = @SettingKey;
        END
        ELSE
        BEGIN
            INSERT INTO dbo.ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
            VALUES (@SettingKey, @SettingValue, '', GETDATE());
        END
        
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

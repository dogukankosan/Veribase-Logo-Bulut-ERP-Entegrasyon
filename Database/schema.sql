-- VeriBaseEntegrasyon database schema (structure only, no data)
-- Default user (LOGO) is created automatically by the application on first run.

IF DB_ID(N'VeriBaseEntegrasyon') IS NULL
    CREATE DATABASE VeriBaseEntegrasyon;
GO

USE VeriBaseEntegrasyon;
GO

IF OBJECT_ID(N'dbo.BulutERPSettings', N'U') IS NULL
CREATE TABLE dbo.BulutERPSettings
(
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ClientId        NVARCHAR(500)  NOT NULL,   -- encrypted
    ClientSecret    NVARCHAR(500)  NOT NULL,   -- encrypted
    Username        NVARCHAR(500)  NOT NULL,   -- encrypted
    Password        NVARCHAR(500)  NOT NULL,   -- encrypted
    FirmNr          NVARCHAR(500)  NOT NULL,
    ServerUrl       NVARCHAR(500)  NOT NULL,
    MachineID       NVARCHAR(500)  NOT NULL,
    AccessToken     NVARCHAR(MAX)  NULL,
    RefreshToken    NVARCHAR(MAX)  NULL,
    TokenExpireDate DATETIME       NULL
);
GO

IF OBJECT_ID(N'dbo.VeribaseSettings', N'U') IS NULL
CREATE TABLE dbo.VeribaseSettings
(
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CompanyDomain   NVARCHAR(500)  NOT NULL,
    UserId          NVARCHAR(500)  NOT NULL,
    Password        NVARCHAR(500)  NOT NULL,   -- encrypted
    AccessToken     NVARCHAR(MAX)  NULL,
    TokenExpireDate DATETIME       NULL
);
GO

IF OBJECT_ID(N'dbo.Logs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Logs
    (
        Id              BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Level           INT            NOT NULL,
        Source          NVARCHAR(300)  NOT NULL,
        Message         NVARCHAR(MAX)  NOT NULL,
        ExceptionDetail NVARCHAR(MAX)  NULL,
        CreatedAt       DATETIME       NOT NULL DEFAULT (GETDATE())
    );
    CREATE NONCLUSTERED INDEX IX_Logs_CreatedAt ON dbo.Logs (CreatedAt DESC);
    CREATE NONCLUSTERED INDEX IX_Logs_Level     ON dbo.Logs (Level);
END
GO

IF OBJECT_ID(N'dbo.SiparisAktarimlari', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SiparisAktarimlari
    (
        Id                INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        VeribaseSiparisId BIGINT         NOT NULL,
        VeribaseSiparisNo NVARCHAR(100)  NULL,
        LogoFaturaNo      NVARCHAR(100)  NULL,
        Durum             INT            NOT NULL DEFAULT (0),
        HataMesaji        NVARCHAR(MAX)  NULL,
        OlusturmaTarihi   DATETIME       NOT NULL DEFAULT (GETDATE()),
        AktarimTarihi     DATETIME       NULL,
        SiparisTarihi     DATETIME       NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UX_SiparisAktarimlari_VeribaseSiparisId
        ON dbo.SiparisAktarimlari (VeribaseSiparisId);
END
GO

IF OBJECT_ID(N'dbo.SyncState', N'U') IS NULL
CREATE TABLE dbo.SyncState
(
    Id           INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    LastSyncDate DATETIME NULL,
    UpdatedAt    DATETIME NOT NULL DEFAULT (GETDATE())
);
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users
(
    Id           INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Username     NVARCHAR(100) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(200) NOT NULL,
    PasswordSalt NVARCHAR(200) NOT NULL,
    CreatedAt    DATETIME      NOT NULL DEFAULT (GETDATE())
);
GO

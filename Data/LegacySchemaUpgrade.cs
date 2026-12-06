using System.Data.Common;
using Ins4ImageStudio.Data;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Services;

public static class LegacySchemaUpgrade
{
    private const string MigrationId = "20261104081433_AddMultiUserFoundation";

    public static async Task ApplyAsync(ImageStudioDbContext db, CancellationToken ct = default)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.GeneratedImages', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL THEN 1 ELSE 0 END";
            var isLegacy = Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1;
            if (!isLegacy)
            {
                await db.Database.MigrateAsync(ct);
                return;
            }
        }
        finally { await db.Database.CloseConnectionAsync(); }

        await db.Database.ExecuteSqlRawAsync(LegacyUpgradeSql, ct);
        await db.Database.MigrateAsync(ct);
    }

    private const string LegacyUpgradeSql = """
        SET XACT_ABORT ON;
        BEGIN TRANSACTION;

        IF OBJECT_ID(N'dbo.AspNetRoles', N'U') IS NULL
            CREATE TABLE dbo.AspNetRoles (Id nvarchar(450) NOT NULL PRIMARY KEY, Name nvarchar(256) NULL, NormalizedName nvarchar(256) NULL, ConcurrencyStamp nvarchar(max) NULL);
        IF OBJECT_ID(N'dbo.AspNetUsers', N'U') IS NULL
            CREATE TABLE dbo.AspNetUsers (
                Id nvarchar(450) NOT NULL PRIMARY KEY, DisplayName nvarchar(120) NOT NULL,
                IsActive bit NOT NULL CONSTRAINT DF_AspNetUsers_IsActive DEFAULT 1,
                CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_AspNetUsers_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
                UserName nvarchar(256) NULL, NormalizedUserName nvarchar(256) NULL, Email nvarchar(256) NULL,
                NormalizedEmail nvarchar(256) NULL, EmailConfirmed bit NOT NULL, PasswordHash nvarchar(max) NULL,
                SecurityStamp nvarchar(max) NULL, ConcurrencyStamp nvarchar(max) NULL, PhoneNumber nvarchar(max) NULL,
                PhoneNumberConfirmed bit NOT NULL, TwoFactorEnabled bit NOT NULL, LockoutEnd datetimeoffset NULL,
                LockoutEnabled bit NOT NULL, AccessFailedCount int NOT NULL);
        IF COL_LENGTH(N'dbo.AspNetUsers', N'DisplayName') IS NULL ALTER TABLE dbo.AspNetUsers ADD DisplayName nvarchar(120) NOT NULL CONSTRAINT DF_AspNetUsers_DisplayName DEFAULT N'';
        IF COL_LENGTH(N'dbo.AspNetUsers', N'IsActive') IS NULL ALTER TABLE dbo.AspNetUsers ADD IsActive bit NOT NULL CONSTRAINT DF_AspNetUsers_IsActive2 DEFAULT 1;
        IF COL_LENGTH(N'dbo.AspNetUsers', N'CreatedAtUtc') IS NULL ALTER TABLE dbo.AspNetUsers ADD CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_AspNetUsers_CreatedAtUtc2 DEFAULT SYSUTCDATETIME();

        IF OBJECT_ID(N'dbo.AspNetRoleClaims', N'U') IS NULL CREATE TABLE dbo.AspNetRoleClaims (Id int IDENTITY PRIMARY KEY, RoleId nvarchar(450) NOT NULL REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE, ClaimType nvarchar(max) NULL, ClaimValue nvarchar(max) NULL);
        IF OBJECT_ID(N'dbo.AspNetUserClaims', N'U') IS NULL CREATE TABLE dbo.AspNetUserClaims (Id int IDENTITY PRIMARY KEY, UserId nvarchar(450) NOT NULL REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE, ClaimType nvarchar(max) NULL, ClaimValue nvarchar(max) NULL);
        IF OBJECT_ID(N'dbo.AspNetUserLogins', N'U') IS NULL CREATE TABLE dbo.AspNetUserLogins (LoginProvider nvarchar(450) NOT NULL, ProviderKey nvarchar(450) NOT NULL, ProviderDisplayName nvarchar(max) NULL, UserId nvarchar(450) NOT NULL REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE, CONSTRAINT PK_AspNetUserLogins PRIMARY KEY(LoginProvider, ProviderKey));
        IF OBJECT_ID(N'dbo.AspNetUserRoles', N'U') IS NULL CREATE TABLE dbo.AspNetUserRoles (UserId nvarchar(450) NOT NULL REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE, RoleId nvarchar(450) NOT NULL REFERENCES dbo.AspNetRoles(Id) ON DELETE CASCADE, CONSTRAINT PK_AspNetUserRoles PRIMARY KEY(UserId, RoleId));
        IF OBJECT_ID(N'dbo.AspNetUserTokens', N'U') IS NULL CREATE TABLE dbo.AspNetUserTokens (UserId nvarchar(450) NOT NULL REFERENCES dbo.AspNetUsers(Id) ON DELETE CASCADE, LoginProvider nvarchar(450) NOT NULL, Name nvarchar(450) NOT NULL, Value nvarchar(max) NULL, CONSTRAINT PK_AspNetUserTokens PRIMARY KEY(UserId, LoginProvider, Name));

        IF OBJECT_ID(N'dbo.UserSocialConnections', N'U') IS NULL CREATE TABLE dbo.UserSocialConnections (
            Id uniqueidentifier NOT NULL PRIMARY KEY, UserId nvarchar(450) NOT NULL REFERENCES dbo.AspNetUsers(Id), Provider nvarchar(20) NOT NULL,
            ProtectedAccessToken nvarchar(max) NULL, ProtectedRefreshToken nvarchar(max) NULL, ExternalAccountId nvarchar(160) NULL,
            AccountName nvarchar(200) NULL, OrganizationId nvarchar(120) NULL, ChannelId nvarchar(120) NULL, ChannelName nvarchar(200) NULL,
            LoginType nvarchar(20) NULL, ApiVersion nvarchar(20) NULL, PublicBaseUrl nvarchar(500) NULL,
            AccessTokenExpiresAtUtc datetime2 NULL, Status nvarchar(30) NOT NULL, CreatedAtUtc datetime2 NOT NULL, UpdatedAtUtc datetime2 NOT NULL);
        IF OBJECT_ID(N'dbo.UserUsageReservations', N'U') IS NULL CREATE TABLE dbo.UserUsageReservations (
            Id uniqueidentifier NOT NULL PRIMARY KEY, UserId nvarchar(450) NOT NULL REFERENCES dbo.AspNetUsers(Id), Operation nvarchar(30) NOT NULL,
            Units int NOT NULL, UsageDateUtc date NOT NULL, ReservedAtUtc datetime2 NOT NULL,
            CompletedAtUtc datetime2 NULL, Status nvarchar(20) NOT NULL);

        IF COL_LENGTH(N'dbo.GeneratedImages', N'UserId') IS NULL ALTER TABLE dbo.GeneratedImages ADD UserId nvarchar(450) NULL;
        IF COL_LENGTH(N'dbo.GeneratedVideos', N'UserId') IS NULL ALTER TABLE dbo.GeneratedVideos ADD UserId nvarchar(450) NULL;
        IF COL_LENGTH(N'dbo.Mannequins', N'UserId') IS NULL ALTER TABLE dbo.Mannequins ADD UserId nvarchar(450) NULL;
        IF COL_LENGTH(N'dbo.InstagramPostDrafts', N'UserId') IS NULL ALTER TABLE dbo.InstagramPostDrafts ADD UserId nvarchar(450) NULL;
        IF COL_LENGTH(N'dbo.RuntimeAiSettings', N'DailyPromptLimitPerUser') IS NULL ALTER TABLE dbo.RuntimeAiSettings ADD DailyPromptLimitPerUser int NOT NULL CONSTRAINT DF_Runtime_DailyPrompt DEFAULT 30;
        IF COL_LENGTH(N'dbo.RuntimeAiSettings', N'DailyImageLimitPerUser') IS NULL ALTER TABLE dbo.RuntimeAiSettings ADD DailyImageLimitPerUser int NOT NULL CONSTRAINT DF_Runtime_DailyImage DEFAULT 20;
        IF COL_LENGTH(N'dbo.RuntimeAiSettings', N'DailyVideoLimitPerUser') IS NULL ALTER TABLE dbo.RuntimeAiSettings ADD DailyVideoLimitPerUser int NOT NULL CONSTRAINT DF_Runtime_DailyVideo DEFAULT 5;
        IF COL_LENGTH(N'dbo.RuntimeAiSettings', N'DailyCaptionLimitPerUser') IS NULL ALTER TABLE dbo.RuntimeAiSettings ADD DailyCaptionLimitPerUser int NOT NULL CONSTRAINT DF_Runtime_DailyCaption DEFAULT 30;
        IF COL_LENGTH(N'dbo.RuntimeAiSettings', N'MaxConcurrentOperationsPerUser') IS NULL ALTER TABLE dbo.RuntimeAiSettings ADD MaxConcurrentOperationsPerUser int NOT NULL CONSTRAINT DF_Runtime_UserConcurrent DEFAULT 2;
        IF COL_LENGTH(N'dbo.RuntimeAiSettings', N'MaxConcurrentOperationsGlobal') IS NULL ALTER TABLE dbo.RuntimeAiSettings ADD MaxConcurrentOperationsGlobal int NOT NULL CONSTRAINT DF_Runtime_GlobalConcurrent DEFAULT 8;

        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AspNetRoles') AND name = N'RoleNameIndex') CREATE UNIQUE INDEX RoleNameIndex ON dbo.AspNetRoles(NormalizedName) WHERE NormalizedName IS NOT NULL;
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AspNetUsers') AND name = N'UserNameIndex') CREATE UNIQUE INDEX UserNameIndex ON dbo.AspNetUsers(NormalizedUserName) WHERE NormalizedUserName IS NOT NULL;
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AspNetUsers') AND name = N'EmailIndex') CREATE INDEX EmailIndex ON dbo.AspNetUsers(NormalizedEmail);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AspNetRoleClaims') AND name = N'IX_AspNetRoleClaims_RoleId') CREATE INDEX IX_AspNetRoleClaims_RoleId ON dbo.AspNetRoleClaims(RoleId);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AspNetUserClaims') AND name = N'IX_AspNetUserClaims_UserId') CREATE INDEX IX_AspNetUserClaims_UserId ON dbo.AspNetUserClaims(UserId);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AspNetUserLogins') AND name = N'IX_AspNetUserLogins_UserId') CREATE INDEX IX_AspNetUserLogins_UserId ON dbo.AspNetUserLogins(UserId);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AspNetUserRoles') AND name = N'IX_AspNetUserRoles_RoleId') CREATE INDEX IX_AspNetUserRoles_RoleId ON dbo.AspNetUserRoles(RoleId);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.UserSocialConnections') AND name = N'IX_UserSocialConnections_UserId_Provider') CREATE UNIQUE INDEX IX_UserSocialConnections_UserId_Provider ON dbo.UserSocialConnections(UserId, Provider);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.UserUsageReservations') AND name = N'IX_UserUsageReservations_UserId_UsageDateUtc_Operation_Status') CREATE INDEX IX_UserUsageReservations_UserId_UsageDateUtc_Operation_Status ON dbo.UserUsageReservations(UserId, UsageDateUtc, Operation, Status);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.GeneratedImages') AND name = N'IX_GeneratedImages_UserId_Category') CREATE INDEX IX_GeneratedImages_UserId_Category ON dbo.GeneratedImages(UserId, Category);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.GeneratedVideos') AND name = N'IX_GeneratedVideos_UserId_Category') CREATE INDEX IX_GeneratedVideos_UserId_Category ON dbo.GeneratedVideos(UserId, Category);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Mannequins') AND name = N'IX_Mannequins_UserId') CREATE INDEX IX_Mannequins_UserId ON dbo.Mannequins(UserId);
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.InstagramPostDrafts') AND name = N'IX_InstagramPostDrafts_UserId_CreatedAtUtc') CREATE INDEX IX_InstagramPostDrafts_UserId_CreatedAtUtc ON dbo.InstagramPostDrafts(UserId, CreatedAtUtc);

        IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_GeneratedImages_AspNetUsers_UserId') ALTER TABLE dbo.GeneratedImages ADD CONSTRAINT FK_GeneratedImages_AspNetUsers_UserId FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id);
        IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_GeneratedVideos_AspNetUsers_UserId') ALTER TABLE dbo.GeneratedVideos ADD CONSTRAINT FK_GeneratedVideos_AspNetUsers_UserId FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id);
        IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Mannequins_AspNetUsers_UserId') ALTER TABLE dbo.Mannequins ADD CONSTRAINT FK_Mannequins_AspNetUsers_UserId FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id);
        IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_InstagramPostDrafts_AspNetUsers_UserId') ALTER TABLE dbo.InstagramPostDrafts ADD CONSTRAINT FK_InstagramPostDrafts_AspNetUsers_UserId FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id);

        IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL CREATE TABLE dbo.__EFMigrationsHistory (MigrationId nvarchar(150) NOT NULL PRIMARY KEY, ProductVersion nvarchar(32) NOT NULL);
        IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'20261104081433_AddMultiUserFoundation')
            INSERT INTO dbo.__EFMigrationsHistory(MigrationId, ProductVersion) VALUES (N'20261104081433_AddMultiUserFoundation', N'10.0.14');
        COMMIT TRANSACTION;
        """;
}

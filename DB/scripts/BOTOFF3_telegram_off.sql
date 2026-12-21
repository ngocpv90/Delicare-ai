/*
  BOT-OFF-3 (D-208 l – anh giao 21/12/2026): tắt kênh Telegram, KHÔNG xóa lịch sử, không xóa bảng / cột.
    1. IntegrationChannel ProviderCode = TELEGRAM (TELEGRAM_VH / DH / TRO_LY)  → ChannelStatus Inactive
    2. BotConfiguration VH / DH / TRO_LY (CHỈ 3 mã này – 13 dòng agent Hermes KITCHEN, ACC, VIVI… giữ nguyên) → BotStatus Inactive
    3. UserExternalIdentity trên kênh Telegram còn Active / PendingCode / Blocked → Revoked
    4. OutboundMessage trên kênh Telegram còn Queued / Sending → Cancelled (LastError ghi lý do). Không còn bộ gửi Telegram, nên dòng
       Sending sẽ không bao giờ xong → hủy luôn để chuông "tin gửi lỗi" không báo sai.
  Kênh WEB, ZALO_OA, HERMES không đụng. Ghi AuditChange (người sửa = "system") cho bước 1–3; bước 4 là sổ gửi tin (ghi LastError, không AuditChange từng tin).
  Chuyển đổi 1 lần (deploy/db/once.order); chạy lại lần 2 = 0.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/BOTOFF3_telegram_off.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/BOTOFF3_telegram_off.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Actor NVARCHAR(100) = N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | BOT-OFF (D-208) ';

DECLARE @Ch TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(50), Status NVARCHAR(30));
INSERT INTO @Ch SELECT Id, ChannelCode, ChannelStatus FROM dbo.IntegrationChannel WHERE ProviderCode = N'TELEGRAM' AND ISNULL(IsDeleted, 0) = 0;

DECLARE @Bot TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(50));
INSERT INTO @Bot SELECT Id, BotCode FROM dbo.BotConfiguration
WHERE BotCode IN (N'VH', N'DH', N'TRO_LY') AND ISNULL(IsDeleted, 0) = 0 AND BotStatus <> N'Inactive';

DECLARE @Idn TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Idn SELECT i.Id FROM dbo.UserExternalIdentity i JOIN @Ch c ON c.Id = i.IntegrationChannelId
WHERE ISNULL(i.IsDeleted, 0) = 0 AND i.IdentityStatus IN (N'Active', N'PendingCode', N'Blocked');

DECLARE @ChOn INT = (SELECT COUNT(*) FROM @Ch WHERE Status <> N'Inactive');
DECLARE @Msg INT = (SELECT COUNT(*) FROM dbo.OutboundMessage o JOIN @Ch c ON c.Id = o.IntegrationChannelId
                    WHERE ISNULL(o.IsDeleted, 0) = 0 AND o.MessageStatus IN (N'Queued', N'Sending'));

DECLARE @BotN INT = (SELECT COUNT(*) FROM @Bot), @IdnN INT = (SELECT COUNT(*) FROM @Idn);
PRINT CONCAT(N'Kênh Telegram cần tắt: ', @ChOn, N' · bot VH/DH/TRO_LY cần tắt: ', @BotN,
             N' · liên kết Telegram cần thu hồi: ', @IdnN, N' · tin Telegram chờ gửi cần hủy: ', @Msg);
IF @DryRun = 1
BEGIN
    PRINT N'Chạy thử – không ghi gì.';
    RETURN;
END

BEGIN TRAN;
    UPDATE c SET ChannelStatus = N'Inactive', ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.IntegrationChannel c JOIN @Ch x ON x.Id = c.Id WHERE c.ChannelStatus <> N'Inactive';

    UPDATE b SET BotStatus = N'Inactive', ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.BotConfiguration b JOIN @Bot x ON x.Id = b.Id;

    UPDATE i SET IdentityStatus = N'Revoked', ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.UserExternalIdentity i JOIN @Idn x ON x.Id = i.Id;

    UPDATE o SET MessageStatus = N'Cancelled', LastError = N'Đã tắt bot Telegram (D-208)', ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.OutboundMessage o JOIN @Ch c ON c.Id = o.IntegrationChannelId
    WHERE ISNULL(o.IsDeleted, 0) = 0 AND o.MessageStatus IN (N'Queued', N'Sending');

    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'IntegrationChannel', @Actor + N'tắt kênh ' + x.Code + N': ChannelStatus ' + x.Status + N' → Inactive <br />', @Now, @By, 0
    FROM @Ch x WHERE x.Status <> N'Inactive'
    UNION ALL
    SELECT NEWID(), x.Id, N'Modified', N'BotConfiguration', @Actor + N'tắt bot ' + x.Code + N': BotStatus → Inactive <br />', @Now, @By, 0 FROM @Bot x
    UNION ALL
    SELECT NEWID(), x.Id, N'Modified', N'UserExternalIdentity', @Actor + N'thu hồi liên kết Telegram: IdentityStatus → Revoked <br />', @Now, @By, 0 FROM @Idn x;
COMMIT;
PRINT N'Đã ghi.';

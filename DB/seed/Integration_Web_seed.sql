-- BOT-OFF-2 (D-208 e): kênh WEB = điểm nối thông báo web (hộp Thông báo + Firebase FCM do bạn FE làm – docs/claude/NOTIFY_WEB_CHANNEL.md).
-- NotificationService ghi 1 dòng OutboundMessage / người nhận trên kênh này (RecipientExternalId = UserId), trạng thái Queued.
-- Chỉ dữ liệu (không bảng / cột mới). Idempotent, CHỈ THÊM theo ChannelCode – không ghi đè trạng thái admin đã chỉnh trên màn Kênh tin nhắn.
-- Không chứa bí mật (SecretReference để trống – khóa FCM nằm ở biến môi trường của phần FE).
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @SeedBy UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM [dbo].[User] WHERE UserName = N'admin' AND IsDeleted = 0);
IF @SeedBy IS NULL THROW 50001, N'Không có tài khoản admin để ghi CreatedBy cho seed.', 1;
DECLARE @Now DATETIME2 = SYSDATETIME();

INSERT INTO [dbo].[IntegrationChannel] (Id, ChannelCode, ChannelName, ProviderCode, EnvironmentCode, ChannelStatus, ConfigJson, SecretReference, Note, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), N'WEB', N'Thông báo web', N'WEB', N'Development', N'Active', N'{}', NULL,
       N'Thông báo trên web (hộp Thông báo, đẩy điện thoại) – tạo sẵn khi cài đặt', @Now, @SeedBy, 0
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[IntegrationChannel] c WHERE c.ChannelCode = N'WEB' AND c.IsDeleted = 0);

PRINT CONCAT(N'Kênh WEB: thêm ', @@ROWCOUNT, N' dòng');

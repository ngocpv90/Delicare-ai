-- PUSH-1 (D-208 f – docs/claude/NOTIFY_WEB_CHANNEL.md §6): kênh FCM_WEB = nơi lưu mã máy nhận thông báo đẩy của từng người
-- (UserExternalIdentity: mỗi máy 1 dòng, ExternalUserId = mã máy; mã hỏng → Revoked). Tin vẫn ghi ở kênh WEB – kênh này không có OutboundMessage.
-- Chỉ dữ liệu (không bảng / cột mới). Idempotent, CHỈ THÊM theo ChannelCode – không ghi đè trạng thái admin đã chỉnh trên màn Kênh tin nhắn.
-- Không chứa bí mật (khóa Firebase nằm ở biến môi trường).
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @SeedBy UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM [dbo].[User] WHERE UserName = N'admin' AND IsDeleted = 0);
IF @SeedBy IS NULL THROW 50001, N'Không có tài khoản admin để ghi CreatedBy cho seed.', 1;
DECLARE @Now DATETIME2 = SYSDATETIME();

INSERT INTO [dbo].[IntegrationChannel] (Id, ChannelCode, ChannelName, ProviderCode, EnvironmentCode, ChannelStatus, ConfigJson, SecretReference, Note, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), N'FCM_WEB', N'Thông báo đẩy điện thoại', N'FCM', N'Development', N'Active', N'{}', NULL,
       N'Máy nhận thông báo đẩy của từng người (Firebase) – tạo sẵn khi cài đặt', @Now, @SeedBy, 0
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[IntegrationChannel] c WHERE c.ChannelCode = N'FCM_WEB' AND c.IsDeleted = 0);

PRINT CONCAT(N'Kênh FCM_WEB: thêm ', @@ROWCOUNT, N' dòng');

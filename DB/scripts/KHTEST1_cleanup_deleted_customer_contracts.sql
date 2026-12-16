/* KH-TEST-1 (D-199 d – T7): DỌN hợp đồng thử của khách ĐÃ XÓA – CHỈ CHẠY SAU KHI ANH DUYỆT danh sách của CHECK_deleted_customer_contracts.sql.
   Chỉ xóa mềm (IsDeleted = 1, không DELETE) hợp đồng + dòng suất / đơn giá (ContractMeal) của khách đã xóa mà hợp đồng CHƯA có
   đơn hàng / đối soát / bảng kê (DuocDon = CO). Hợp đồng đã có chứng từ → GIỮ (danh sách Hợp đồng đã ẩn mặc định – D-199 d).
   Ghi ModifiedBy = system + 1 dòng AuditChange / hợp đồng. Chạy lại = 0 việc.
   -v DryRun=1 (chỉ liệt kê) / 0 (thật). Production: sao lưu DB trước.
     sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -s "|" -W -i DB/scripts/KHTEST1_cleanup_deleted_customer_contracts.sql */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @SystemUser UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @SystemUser IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @K TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, SoHopDong NVARCHAR(100), Khach NVARCHAR(500));
INSERT INTO @K
SELECT k.Id, ISNULL(k.ContractNumber, k.ContractNo), ISNULL(c.DisplayName, c.Name)
FROM dbo.Contract AS k
JOIN dbo.Customer AS c ON c.Id = k.CustomerId
WHERE ISNULL(k.IsDeleted, 0) = 0 AND ISNULL(c.IsDeleted, 0) = 1
  AND NOT EXISTS (SELECT 1 FROM dbo.[Order] AS o WHERE o.ContractId = k.Id AND ISNULL(o.IsDeleted, 0) = 0)
  AND NOT EXISTS (SELECT 1 FROM dbo.AuditChange AS a WHERE a.EntityName = N'BillingStatement' AND a.IdChange = c.Id AND ISNULL(a.IsDeleted, 0) = 0);

SELECT SoHopDong, Khach FROM @K ORDER BY Khach, SoHopDong;

IF @DryRun = 0
BEGIN
    BEGIN TRANSACTION;
    UPDATE m SET m.IsDeleted = 1, m.DeletedDate = @Now, m.ModifiedDate = @Now, m.ModifiedBy = @SystemUser
    FROM dbo.ContractMeal AS m JOIN @K AS x ON x.Id = m.ContractId
    WHERE ISNULL(m.IsDeleted, 0) = 0;
    DECLARE @Meals INT = @@ROWCOUNT;
    UPDATE k SET k.IsDeleted = 1, k.DeletedDate = @Now, k.ModifiedDate = @Now, k.ModifiedBy = @SystemUser
    FROM dbo.Contract AS k JOIN @K AS x ON x.Id = k.Id;
    DECLARE @Contracts INT = @@ROWCOUNT;
    INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Contract', N'Delete', N'KH-TEST-1: dọn hợp đồng thử của khách đã xóa (anh duyệt)', @Now, @SystemUser, 0 FROM @K AS x;
    COMMIT TRANSACTION;
    SELECT @Contracts AS HopDongDaXoaMem, @Meals AS DongSuatDaXoaMem;
END
ELSE
    SELECT COUNT(*) AS SeXoaMem_DryRun FROM @K;

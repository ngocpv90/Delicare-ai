/*
  TDM-5 – QUAY LẠI DB/scripts/TDM5_drink_groups.sql (chỉ chạy khi anh yêu cầu bỏ nhóm Đồ uống).
    - Món nhóm "Đồ uống" có dòng "[TDM-5] Nhóm cũ: <mã>" trong Note → trả về nhóm có mã đó, bỏ dòng ghi chú.
    - Nhóm "Đồ uống" do TDM-5 tạo (Note bắt đầu "[TDM-5]") không còn món → Ngừng hoạt động + xóa mềm. Không DELETE.
    - Sau khi quay lại: sữa nằm ở nhóm Món ăn sáng / Món ăn đêm → bị báo trùng trong tuần như món thường (máy chủ không nhận theo tên).
    - Không khai báo trong deploy/db/once.order (chạy tay). Chạy lại lần 2 = 0 thay đổi.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/TDM5_drink_groups_rollback.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Tag NVARCHAR(50) = N'[TDM-5] Nhóm cũ: ';

DECLARE @Back TABLE (DishId UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(255), Name NVARCHAR(MAX), ToId UNIQUEIDENTIFIER, ToName NVARCHAR(MAX), Line NVARCHAR(100));
INSERT INTO @Back
SELECT d.Id, d.Code, d.Name, c.Id, c.Name, @Tag + c.Code
FROM dbo.Dishe d
JOIN dbo.DishCategorie g ON g.Id = d.DishCategoryId AND g.Name = N'Đồ uống'
JOIN dbo.DishCategorie c ON ISNULL(c.IsDeleted, 0) = 0 AND CHARINDEX(@Tag + c.Code, d.Note) > 0
WHERE ISNULL(d.IsDeleted, 0) = 0;

SELECT N'Món trả về nhóm cũ' AS [Việc], Code AS [Mã món], Name AS [Tên món], ToName AS [Về nhóm] FROM @Back ORDER BY ToName, Name;
IF @DryRun = 1
BEGIN
    SELECT N'DryRun' AS [Chế độ], (SELECT COUNT(*) FROM @Back) AS [Món sẽ trả về];
    RETURN;
END

BEGIN TRAN;
    UPDATE d SET d.DishCategoryId = b.ToId, d.ModifiedDate = @Now, d.ModifiedBy = @By,
           d.Note = NULLIF(LTRIM(RTRIM(REPLACE(REPLACE(d.Note, NCHAR(10) + b.Line, N''), b.Line, N''))), N'')
    FROM dbo.Dishe d JOIN @Back b ON b.DishId = d.Id;
    DECLARE @Moved INT = @@ROWCOUNT;
    UPDATE g SET g.Status = N'Inactive', g.IsDeleted = 1, g.DeletedDate = @Now, g.DeletedBy = @By, g.ModifiedDate = @Now, g.ModifiedBy = @By
    FROM dbo.DishCategorie g
    WHERE ISNULL(g.IsDeleted, 0) = 0 AND g.Name = N'Đồ uống' AND g.Note LIKE N'\[TDM-5\]%' ESCAPE N'\'
      AND NOT EXISTS (SELECT 1 FROM dbo.Dishe d WHERE d.DishCategoryId = g.Id AND ISNULL(d.IsDeleted, 0) = 0);
    DECLARE @Groups INT = @@ROWCOUNT;
COMMIT;
SELECT N'Đã chạy' AS [Chế độ], @Moved AS [Món đã trả về], @Groups AS [Nhóm đã ngừng];

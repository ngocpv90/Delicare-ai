/*
  GOLIVE-1.4 (D-194 gói 8 – G-DL-1, WH-E15-2, LOG-E19-2 phần DEMO): ĐÁNH DẤU NGỪNG dữ liệu danh mục [DEMO] trên DB UAT trước khi người dùng thật vào.
  ⚠ CHẠY TAY (deploy/db/scripts.merged mục "Chạy tay") – không tự chạy khi deploy. Chạy thử (DryRun=1) xem số dòng trước.
  Phạm vi: dòng chưa xóa mềm, đang "Active", có tên / biển số / họ tên bắt đầu bằng "[DEMO]" ở 15 bảng danh mục:
    Khách hàng · điểm giao · người liên hệ · NCC · kho · khu kho · đơn vị tính · nguyên liệu · nhóm nguyên liệu · món · nhóm món · dây chuyền ·
    trạm bếp · xe · nhân viên  →  Status = 'Inactive' (Ngừng hoạt động). Ô chọn của giao diện / máy chủ bỏ mục Ngừng hoạt động.
  KHÔNG xóa (không DELETE, không IsDeleted). KHÔNG đổi chứng từ có máy trạng thái (hợp đồng, thực đơn, đơn, mẻ, chuyến – vẫn xem được để truy vết);
  muốn xóa hẳn khách [DEMO] + chứng từ liên quan: DB/scripts/DEMO_purge_customers.sql (ngoại lệ anh duyệt 2026-12-08, backup trước).
  BẬT LẠI một dòng: màn danh mục tương ứng › Đang hoạt động. Không tạo / sửa bảng, cột. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 = 0.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/GOLIVE1_demo_inactive.sql -W -s "|"
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/GOLIVE1_demo_inactive.sql -W -s "|"
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

-- Danh sách cố định (bảng, cột tên) – tên bảng / cột lấy từ DDL chuẩn, không nhận từ ngoài vào.
DECLARE @T TABLE (Tbl SYSNAME, Col SYSNAME, Label NVARCHAR(100));
INSERT INTO @T VALUES
    (N'Customer', N'Name', N'Khách hàng'), (N'CustomerDeliveryLocation', N'Name', N'Điểm giao'), (N'CustomerContact', N'Name', N'Người liên hệ'),
    (N'Supplier', N'Name', N'Nhà cung cấp'), (N'Warehouse', N'Name', N'Kho'), (N'StorageZone', N'Name', N'Khu kho'), (N'UnitMeasure', N'Name', N'Đơn vị tính'),
    (N'Ingredient', N'Name', N'Nguyên liệu'), (N'IngredientCategorie', N'Name', N'Nhóm nguyên liệu'), (N'Dishe', N'Name', N'Món ăn'),
    (N'DishCategorie', N'Name', N'Nhóm món'), (N'ProductionLine', N'Name', N'Dây chuyền'), (N'KitchenWorkstation', N'Name', N'Trạm bếp / vị trí'),
    (N'Vehicle', N'LicensePlate', N'Xe'), (N'Employee', N'FullName', N'Nhân viên');

CREATE TABLE #X (Tbl SYSNAME, Id UNIQUEIDENTIFIER);
DECLARE @tbl SYSNAME, @col SYSNAME, @sql NVARCHAR(MAX);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Tbl, Col FROM @T;
OPEN c; FETCH NEXT FROM c INTO @tbl, @col;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'INSERT INTO #X (Tbl, Id) SELECT @t, Id FROM dbo.' + QUOTENAME(@tbl) + N' WHERE ISNULL(IsDeleted, 0) = 0 AND Status = N''Active'' AND '
             + QUOTENAME(@col) + N' LIKE N''\[DEMO\]%'' ESCAPE N''\'';';
    EXEC sp_executesql @sql, N'@t SYSNAME', @t = @tbl;
    FETCH NEXT FROM c INTO @tbl, @col;
END
CLOSE c; DEALLOCATE c;

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, t.Label AS DanhMuc, COUNT(x.Id) AS SoDongNgung
FROM @T t LEFT JOIN #X x ON x.Tbl = t.Tbl GROUP BY t.Label, t.Tbl ORDER BY t.Tbl;

IF @DryRun = 0 AND EXISTS (SELECT 1 FROM #X)
BEGIN
    BEGIN TRANSACTION;
    DECLARE u CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT Tbl FROM #X;
    OPEN u; FETCH NEXT FROM u INTO @tbl;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @sql = N'UPDATE t SET Status = N''Inactive'', ModifiedDate = @Now, ModifiedBy = @By FROM dbo.' + QUOTENAME(@tbl) + N' t JOIN #X x ON x.Id = t.Id AND x.Tbl = @t;';
        EXEC sp_executesql @sql, N'@Now DATETIME, @By UNIQUEIDENTIFIER, @t SYSNAME', @Now = @Now, @By = @By, @t = @tbl;
        FETCH NEXT FROM u INTO @tbl;
    END
    CLOSE u; DEALLOCATE u;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', x.Tbl,
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | GOLIVE-1.4 ngừng dữ liệu [DEMO] trước go-live (G-DL-1) <br />' + CHAR(13) + CHAR(10) + N'- Status: ''Active'' → ''Inactive'' <br />', @Now, @By, 0
    FROM #X x;
    COMMIT;
END
DROP TABLE #X;

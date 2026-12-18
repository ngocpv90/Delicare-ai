/*
  CUST-1.A (D-205 e – anh duyệt mockup bản 2, 18/12/2026): chuyển người đại diện / người liên hệ cũ của khách DOANH NGHIỆP sang CustomerContact (vai trò).
    - Chỉ khách BUSINESS chưa xóa. Khách INDIVIDUAL bỏ qua (D-205 d) – chỉ báo số khách cá nhân còn dữ liệu liên hệ cũ.
    - LegalRepresentativeName → liên hệ vai trò LEGAL_REP; ContactPersonName / Phone / Email → vai trò CONTACT, là liên hệ chính nếu khách chưa có liên hệ chính.
    - Hai tên trùng nhau (trim, không phân biệt hoa thường) → 1 dòng 2 vai trò.
    - Khách đã có CustomerContact cùng tên (FullName / Name) → GỘP vào dòng đó (thêm vai trò, điền SĐT / email đang trống), không tạo trùng.
    - Liên hệ của khách DN chưa có vai trò → CONTACT (form mới cần ≥ 1 vai trò). SortOrder trống → đánh số tiếp theo.
    - Điểm giao: khách chưa có điểm mặc định (đang hoạt động) → điểm đầu tiên theo mã; SortOrder trống → đánh số theo mã.
    - DisplayName trùng LegalName: cột Customer.DisplayName NOT NULL (DDL) → KHÔNG đổi; form coi "trùng tên doanh nghiệp" = Tên giao dịch trống
      (PROPOSED – BA/PO CONFIRM, ghi DECISIONS). Script chỉ đếm để báo.
    - Không đọc / xóa cột cũ (thôi ghi từ CUST-1.A; xóa cột ở CUST-1-DROP sau UAT). Không DELETE. Ghi AuditChange (người thao tác "system",
      chuỗi nhận diện "CUST-1 chuyển dữ liệu" – script lùi CUST1_rollback.sql dùng để tìm dòng do script này tạo).
  Chuyển đổi 1 lần (deploy/db/once.order); chạy lại lần 2 = 0 thay đổi.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/CUST1_migrate_contacts.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/CUST1_migrate_contacts.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Tag NVARCHAR(60) = N'CUST-1 chuyển dữ liệu';

-- 1. Người cần có theo cột cũ (mỗi khách tối đa 2 người; trùng tên → 1 người 2 vai trò).
DECLARE @Want TABLE (CustomerId UNIQUEIDENTIFIER, NameKey NVARCHAR(400), Name NVARCHAR(500), IsRep BIT, IsContact BIT, Phone NVARCHAR(100), Email NVARCHAR(255),
                     PRIMARY KEY (CustomerId, NameKey));
;WITH src AS (
    SELECT c.Id, NULLIF(LTRIM(RTRIM(c.LegalRepresentativeName)), N'') AS Rep, NULLIF(LTRIM(RTRIM(c.ContactPersonName)), N'') AS Cp,
           NULLIF(LTRIM(RTRIM(c.ContactPersonPhone)), N'') AS Ph, NULLIF(LTRIM(RTRIM(c.ContactPersonEmail)), N'') AS Em
    FROM dbo.Customer c
    WHERE ISNULL(c.IsDeleted, 0) = 0 AND UPPER(c.CustomerType) = N'BUSINESS'
), people AS (
    SELECT Id, Rep AS Name, CAST(1 AS BIT) AS IsRep, CAST(0 AS BIT) AS IsContact, CAST(NULL AS NVARCHAR(100)) AS Ph, CAST(NULL AS NVARCHAR(255)) AS Em FROM src WHERE Rep IS NOT NULL
    UNION ALL
    SELECT Id, Cp, 0, 1, Ph, Em FROM src WHERE Cp IS NOT NULL
)
INSERT INTO @Want (CustomerId, NameKey, Name, IsRep, IsContact, Phone, Email)
SELECT Id, LOWER(Name), MAX(Name), MAX(CAST(IsRep AS INT)), MAX(CAST(IsContact AS INT)), MAX(Ph), MAX(Em)
FROM people GROUP BY Id, LOWER(Name);

-- 2. Ghép với liên hệ đang có cùng tên (dòng đầu: liên hệ chính trước, cũ trước).
DECLARE @Match TABLE (CustomerId UNIQUEIDENTIFIER, NameKey NVARCHAR(400), ContactId UNIQUEIDENTIFIER, PRIMARY KEY (CustomerId, NameKey));
INSERT INTO @Match (CustomerId, NameKey, ContactId)
SELECT w.CustomerId, w.NameKey, x.Id
FROM @Want w
CROSS APPLY (SELECT TOP 1 k.Id FROM dbo.CustomerContact k
             WHERE k.CustomerId = w.CustomerId AND ISNULL(k.IsDeleted, 0) = 0
               AND (LOWER(LTRIM(RTRIM(k.FullName))) = w.NameKey OR LOWER(LTRIM(RTRIM(k.Name))) = w.NameKey)
             ORDER BY CASE WHEN k.IsPrimary = 1 THEN 0 ELSE 1 END, k.CreatedDate) x;

-- Khách đã có liên hệ chính (không đặt thêm).
DECLARE @HasPrimary TABLE (CustomerId UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @HasPrimary SELECT DISTINCT CustomerId FROM dbo.CustomerContact WHERE ISNULL(IsDeleted, 0) = 0 AND IsPrimary = 1;

-- 3a. Liên hệ mới cần tạo.
DECLARE @New TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, CustomerId UNIQUEIDENTIFIER, Name NVARCHAR(500), Roles NVARCHAR(100), Phone NVARCHAR(100), Email NVARCHAR(255), IsPrimary BIT);
INSERT INTO @New (Id, CustomerId, Name, Roles, Phone, Email, IsPrimary)
SELECT NEWID(), w.CustomerId, w.Name, CONCAT_WS(N',', IIF(w.IsRep = 1, N'LEGAL_REP', NULL), IIF(w.IsContact = 1, N'CONTACT', NULL)), w.Phone, w.Email,
       IIF(w.IsContact = 1 AND NOT EXISTS (SELECT 1 FROM @HasPrimary h WHERE h.CustomerId = w.CustomerId), 1, 0)
FROM @Want w
WHERE NOT EXISTS (SELECT 1 FROM @Match m WHERE m.CustomerId = w.CustomerId AND m.NameKey = w.NameKey);

-- 3b. Liên hệ đang có cần thêm vai trò / điền SĐT, email / đặt chính.
DECLARE @Upd TABLE (ContactId UNIQUEIDENTIFIER PRIMARY KEY, NewRoles NVARCHAR(100), Phone NVARCHAR(100), Email NVARCHAR(255), SetPrimary BIT);
INSERT INTO @Upd (ContactId, NewRoles, Phone, Email, SetPrimary)
SELECT k.Id,
       CONCAT_WS(N',',
           IIF(w.IsRep = 1 OR CHARINDEX(N',LEGAL_REP,', N',' + ISNULL(k.Roles, N'') + N',') > 0, N'LEGAL_REP', NULL),
           IIF(CHARINDEX(N',OWNER,', N',' + ISNULL(k.Roles, N'') + N',') > 0, N'OWNER', NULL),
           IIF(w.IsContact = 1 OR CHARINDEX(N',CONTACT,', N',' + ISNULL(k.Roles, N'') + N',') > 0, N'CONTACT', NULL)),
       IIF(NULLIF(LTRIM(RTRIM(k.Phone)), N'') IS NULL, w.Phone, NULL),
       IIF(NULLIF(LTRIM(RTRIM(k.Email)), N'') IS NULL, w.Email, NULL),
       IIF(w.IsContact = 1 AND ISNULL(k.IsPrimary, 0) = 0 AND NOT EXISTS (SELECT 1 FROM @HasPrimary h WHERE h.CustomerId = w.CustomerId), 1, 0)
FROM @Match m
JOIN @Want w ON w.CustomerId = m.CustomerId AND w.NameKey = m.NameKey
JOIN dbo.CustomerContact k ON k.Id = m.ContactId;
DELETE FROM @Upd
WHERE SetPrimary = 0 AND Phone IS NULL AND Email IS NULL
  AND NewRoles = ISNULL((SELECT Roles FROM dbo.CustomerContact k WHERE k.Id = ContactId), N'');

-- 3c. Liên hệ khác của khách DN chưa có vai trò → CONTACT.
DECLARE @NoRole TABLE (ContactId UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @NoRole
SELECT k.Id FROM dbo.CustomerContact k
JOIN dbo.Customer c ON c.Id = k.CustomerId AND ISNULL(c.IsDeleted, 0) = 0 AND UPPER(c.CustomerType) = N'BUSINESS'
WHERE ISNULL(k.IsDeleted, 0) = 0 AND NULLIF(LTRIM(RTRIM(k.Roles)), N'') IS NULL
  AND NOT EXISTS (SELECT 1 FROM @Upd u WHERE u.ContactId = k.Id);

-- 4. Điểm giao: khách chưa có điểm mặc định đang hoạt động → điểm đầu (theo mã).
DECLARE @Def TABLE (LocationId UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Def
SELECT x.Id FROM (
    SELECT l.Id, ROW_NUMBER() OVER (PARTITION BY l.CustomerId ORDER BY l.Code, l.CreatedDate) AS rn
    FROM dbo.CustomerDeliveryLocation l
    WHERE ISNULL(l.IsDeleted, 0) = 0 AND ISNULL(l.Status, N'Active') = N'Active'
      AND NOT EXISTS (SELECT 1 FROM dbo.CustomerDeliveryLocation d WHERE d.CustomerId = l.CustomerId AND ISNULL(d.IsDeleted, 0) = 0
                        AND ISNULL(d.Status, N'Active') = N'Active' AND d.IsDefault = 1)
) x WHERE x.rn = 1;

DECLARE @LocSort INT = (SELECT COUNT(*) FROM dbo.CustomerDeliveryLocation WHERE ISNULL(IsDeleted, 0) = 0 AND SortOrder IS NULL);
DECLARE @CntSort INT = (SELECT COUNT(*) FROM dbo.CustomerContact WHERE ISNULL(IsDeleted, 0) = 0 AND SortOrder IS NULL);

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo,
       (SELECT COUNT(DISTINCT CustomerId) FROM @Want) AS [Khách DN có dữ liệu cũ],
       (SELECT COUNT(*) FROM @Want WHERE IsRep = 1 AND IsContact = 1) AS [Trùng tên gộp 2 vai trò],
       (SELECT COUNT(*) FROM @New) AS [Liên hệ tạo mới],
       (SELECT COUNT(*) FROM @Upd) AS [Liên hệ có sẵn được gộp],
       (SELECT COUNT(*) FROM @NoRole) AS [Liên hệ khác gán CONTACT],
       @CntSort AS [Liên hệ đánh SortOrder],
       (SELECT COUNT(*) FROM @Def) AS [Điểm giao đặt mặc định],
       @LocSort AS [Điểm giao đánh SortOrder];
SELECT (SELECT COUNT(*) FROM dbo.Customer WHERE ISNULL(IsDeleted, 0) = 0 AND UPPER(CustomerType) = N'INDIVIDUAL'
          AND (NULLIF(LTRIM(RTRIM(LegalRepresentativeName)), N'') IS NOT NULL OR NULLIF(LTRIM(RTRIM(ContactPersonName)), N'') IS NOT NULL)) AS [Khách cá nhân có liên hệ cũ (bỏ qua)],
       (SELECT COUNT(*) FROM dbo.Customer WHERE ISNULL(IsDeleted, 0) = 0 AND UPPER(CustomerType) = N'BUSINESS' AND DisplayName = LegalName) AS [Khách DN tên giao dịch = tên DN (coi là trống)];

IF @DryRun = 0 AND (EXISTS (SELECT 1 FROM @New) OR EXISTS (SELECT 1 FROM @Upd) OR EXISTS (SELECT 1 FROM @NoRole) OR EXISTS (SELECT 1 FROM @Def) OR @LocSort > 0 OR @CntSort > 0)
BEGIN
    BEGIN TRANSACTION;
    INSERT INTO dbo.CustomerContact (Id, CustomerId, Name, FullName, Phone, Email, IsPrimary, Status, Roles, CreatedDate, CreatedBy, IsDeleted)
    SELECT n.Id, n.CustomerId, n.Name, n.Name, n.Phone, n.Email, n.IsPrimary, N'Active', n.Roles, @Now, @By, 0 FROM @New n;

    UPDATE k SET Roles = u.NewRoles, Phone = ISNULL(u.Phone, k.Phone), Email = ISNULL(u.Email, k.Email),
                 IsPrimary = IIF(u.SetPrimary = 1, 1, k.IsPrimary), ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.CustomerContact k JOIN @Upd u ON u.ContactId = k.Id;

    UPDATE k SET Roles = N'CONTACT', ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.CustomerContact k JOIN @NoRole r ON r.ContactId = k.Id;

    ;WITH s AS (
        SELECT k.SortOrder, ROW_NUMBER() OVER (PARTITION BY k.CustomerId ORDER BY CASE WHEN k.IsPrimary = 1 THEN 0 ELSE 1 END, k.CreatedDate, k.Id)
               + ISNULL((SELECT MAX(z.SortOrder) FROM dbo.CustomerContact z WHERE z.CustomerId = k.CustomerId AND ISNULL(z.IsDeleted, 0) = 0), 0) AS n
        FROM dbo.CustomerContact k WHERE ISNULL(k.IsDeleted, 0) = 0 AND k.SortOrder IS NULL)
    UPDATE s SET SortOrder = n;

    UPDATE l SET IsDefault = 1, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.CustomerDeliveryLocation l JOIN @Def d ON d.LocationId = l.Id;

    ;WITH s AS (
        SELECT l.SortOrder, ROW_NUMBER() OVER (PARTITION BY l.CustomerId ORDER BY l.Code, l.CreatedDate, l.Id)
               + ISNULL((SELECT MAX(z.SortOrder) FROM dbo.CustomerDeliveryLocation z WHERE z.CustomerId = l.CustomerId AND ISNULL(z.IsDeleted, 0) = 0), 0) AS n
        FROM dbo.CustomerDeliveryLocation l WHERE ISNULL(l.IsDeleted, 0) = 0 AND l.SortOrder IS NULL)
    UPDATE s SET SortOrder = n;

    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), n.Id, N'Added', N'CustomerContact',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ' + @Tag + N': tạo liên hệ ' + n.Name + N' (' + n.Roles + N') từ cột cũ <br />', @Now, @By, 0
    FROM @New n
    UNION ALL
    SELECT NEWID(), u.ContactId, N'Modified', N'CustomerContact',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ' + @Tag + N': gộp vai trò ' + u.NewRoles + N' từ cột cũ <br />', @Now, @By, 0
    FROM @Upd u
    UNION ALL
    SELECT NEWID(), d.LocationId, N'Modified', N'CustomerDeliveryLocation',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ' + @Tag + N': đặt điểm giao mặc định <br />', @Now, @By, 0
    FROM @Def d;
    COMMIT;
END

#nullable enable
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Implement
{
    public enum MasterImportColumnType { Text, Code, Phone, Number, Int, Percent, Date, Time, YesNo, List }

    /// <summary>NAP-1.1: một cột của bộ mẫu. <c>Ref</c> = mã bảng mà ô phải trỏ tới; <c>List</c> = chữ trong ô chọn → mã lưu.</summary>
    public sealed record MasterImportColumn(string Name, MasterImportColumnType Type = MasterImportColumnType.Text, bool Required = false,
        decimal? Min = null, decimal? Max = null, int MaxLength = 255, string? Ref = null, IReadOnlyDictionary<string, string>? List = null);

    /// <summary>NAP-1.1: một bảng của bộ mẫu. <c>UserCode</c> = mã nhóm G2 (chữ hoa không dấu – CodeRules); còn lại giữ nguyên mã trong tệp (mã AMIS).</summary>
    public sealed record MasterImportTable(string Code, string Sheet, string Name, string Owner, string Screen, int Wave, string[] Key, MasterImportColumn[] Columns,
        bool InitialOnly = false, bool UserCode = false)
    {
        public MasterImportColumn Column(string name) => Columns.First(c => c.Name == name);
    }

    /// <summary>
    /// NAP-1.1 (D-223): định nghĩa cố định của bộ mẫu 23 bảng (docs/frontend-handoff/assets/nhap-du-lieu-goc). Tên cột = tiêu đề dòng 4 bỏ dấu *.
    /// Cột tự hiện / tự tính / "Kiểm tra" của Excel không khai ở đây nên không đọc – máy chủ tự kiểm lại toàn bộ.
    /// </summary>
    public static class MasterImportSchema
    {
        private static Dictionary<string, string> Map(params string[] pairs)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < pairs.Length; i += 2) d[pairs[i]] = pairs[i + 1];
            return d;
        }

        public static readonly IReadOnlyDictionary<string, string> UnitTypes = Map("Công ty", "COMPANY", "Ban giám đốc", "BOARD", "Phòng / bộ phận", "DEPARTMENT", "Tổ", "TEAM");
        public static readonly IReadOnlyDictionary<string, string> Genders = Map("Nam", "MALE", "Nữ", "FEMALE");
        public static readonly IReadOnlyDictionary<string, string> Storage = Map("Khô", "DRY", "Mát", "CHILLED", "Đông lạnh", "FROZEN");
        public static readonly IReadOnlyDictionary<string, string> WarehouseTypes = Map("Nguyên liệu", "RAW", "Kho lạnh", "COLD", "Kho bảo quản", "KITCHEN", "Thành phẩm", "FINISHED", "Bao bì", "PACKAGING");
        public static readonly IReadOnlyDictionary<string, string> SupplierTypes = Map("Thịt", "MEAT", "Rau củ", "VEGETABLE", "Hàng khô", "DRY_GOODS", "Bao bì", "PACKAGING", "Khác", "OTHER");
        public static readonly IReadOnlyDictionary<string, string> PackTypes = UnitMeasureService.PackTypes.ToDictionary(x => x, x => x, StringComparer.OrdinalIgnoreCase);
        public static readonly IReadOnlyDictionary<string, string> Meals = Map("Sáng", "SANG", "Trưa", "TRUA", "Tối", "TOI", "Đêm", "DEM");
        public static readonly IReadOnlyDictionary<string, string> CustomerKinds = Map("Doanh nghiệp", "BUSINESS", "Cá nhân", "INDIVIDUAL");
        public static readonly IReadOnlyDictionary<string, string> Billing = Map("Số khách nhận", "RECEIVED", "Số đặt", "ORDERED", "Số đã giao", "DELIVERED", "Số nghiệm thu", "ACCEPTED", "Số đã phục vụ", "SERVED");
        public static readonly IReadOnlyDictionary<string, string> Forms = Map("Thô / nguyên bao", "RAW", "Đã sơ chế", "PREPPED");
        public static readonly IReadOnlyDictionary<string, string> Packaging = Map("Khay inox", "KHAY", "Hộp giữ nhiệt", "HOP_GIU_NHIET", "Thùng giữ nhiệt", "THUNG_GIU_NHIET");
        public static readonly IReadOnlyDictionary<string, string> Roles = Map("Tổng giám đốc", "CEO", "Trợ lý Tổng giám đốc", "CEO-PMO", "Giám đốc vận hành", "COO",
            "Trưởng phòng nhân sự", "FIN-HR-HEAD", "Nhân sự", "FIN-HR", "Kế toán trưởng", "FIN-ACC-HEAD", "Nhân viên kế toán", "FIN-ACC", "Trưởng phòng kinh doanh", "SAL-HEAD",
            "Nhân viên kinh doanh", "SAL-SALES", "Nhân viên QA", "QA", "Bếp trưởng", "OPS-KIT-HEAD", "Nhân viên bếp", "OPS-KIT", "Quản lý kho", "OPS-SCM-HEAD", "Nhân viên kho", "OPS-WH",
            "Quản lý giao vận", "OPS-LOG", "Nhân viên giao vận", "OPS-DRV", "Quản lý bảo vệ", "SEC-HEAD", "Nhân viên bảo vệ", "SEC", "Quản trị hệ thống", "FIN-IT", "Hỗ trợ vận hành", "OPS-SUPPORT");

        private const MasterImportColumnType T = MasterImportColumnType.Text, C = MasterImportColumnType.Code, P = MasterImportColumnType.Phone, N = MasterImportColumnType.Number,
            I = MasterImportColumnType.Int, Pct = MasterImportColumnType.Percent, D = MasterImportColumnType.Date, H = MasterImportColumnType.Time, Y = MasterImportColumnType.YesNo, L = MasterImportColumnType.List;
        private const decimal Tiny = 0.0001m;
        private const int Long = 4000;

        public static readonly IReadOnlyList<MasterImportTable> Tables =
        [
            new("01", "01_DonVi", "Đơn vị", "Nhân sự", "adm-orgunit", 1, ["Mã đơn vị"],
                [new("Mã đơn vị", C, true, MaxLength: 50), new("Tên đơn vị", T, true), new("Loại đơn vị", L, true, List: UnitTypes), new("Thuộc đơn vị (mã)", C, Ref: "01")], UserCode: true),
            new("02", "02_ChucVu", "Chức vụ", "Nhân sự", "adm-position", 1, ["Mã chức vụ"],
                [new("Mã chức vụ", C, true, MaxLength: 50), new("Tên chức vụ", T, true)], UserCode: true),
            new("05", "05_DVT", "Đơn vị tính", "Kho, Kế toán", "scm-uom", 1, ["Mã ĐVT"],
                [new("Mã ĐVT", C, true, MaxLength: 50), new("Tên ĐVT", T, true), new("Ký hiệu", T, true, MaxLength: 50), new("Số chữ số lẻ", I, true, 0, 6)]),
            new("10", "10_NhomNL", "Nhóm nguyên liệu", "Mua hàng", "scm-ingredient", 1, ["Tên nhóm nguyên liệu"],
                [new("Tên nhóm nguyên liệu", T, true)]),
            new("11", "11_NCC", "Nhà cung cấp", "Mua hàng, Kế toán", "scm-supplier", 1, ["Mã NCC"],
                [new("Mã NCC", C, true, MaxLength: 50), new("Tên NCC", T, true), new("Loại NCC", L, true, List: SupplierTypes), new("Mã số thuế", T, MaxLength: 100), new("Điện thoại", P, true, MaxLength: 100),
                 new("Email"), new("Địa chỉ"), new("Người liên hệ"), new("SĐT liên hệ", P, MaxLength: 100)]),

            new("03", "03_NhanVien", "Nhân viên", "Nhân sự", "adm-employee", 2, ["Mã nhân viên"],
                [new("Mã nhân viên", C, true, MaxLength: 50), new("Họ tên", T, true, MaxLength: 500), new("Mã đơn vị", C, true, Ref: "01"), new("Mã chức vụ", C, true, Ref: "02"), new("Điện thoại", P, true, MaxLength: 100),
                 new("Email"), new("Giới tính", L, List: Genders), new("Ngày sinh", D), new("Ngày vào làm", D), new("Địa chỉ", MaxLength: 500), new("Là trưởng đơn vị", Y), new("Vai trên hệ thống", L, List: Roles)]),
            new("04", "04_Xe", "Xe giao hàng", "Giao vận", "log-vehicle", 2, ["Mã xe"],
                [new("Mã xe", C, true, MaxLength: 50), new("Biển số", T, true, MaxLength: 100), new("Loại xe", MaxLength: 100), new("Tải trọng (kg)", N, true, 1), new("Tài xế mặc định (mã NV)", C, Ref: "03")]),
            new("06", "06_QuyCach", "Quy cách đóng gói", "Mua hàng", "scm-uom", 2, ["Mã quy cách"],
                [new("Mã quy cách", C, true, MaxLength: 50), new("Loại bao gói", L, true, List: PackTypes), new("Số lượng bên trong", N, true, Tiny), new("ĐVT bên trong", C, true, Ref: "05")]),
            new("07", "07_Kho", "Kho", "Kho", "scm-warehouse", 2, ["Mã kho"],
                [new("Mã kho", C, true, MaxLength: 50), new("Tên kho", T, true), new("Loại kho", L, true, List: WarehouseTypes), new("Mã đơn vị quản lý", C, true, Ref: "01"), new("Địa chỉ")]),
            new("08", "08_KhuKho", "Khu trong kho", "Kho", "scm-warehouse", 2, ["Mã khu"],
                [new("Mã kho", C, true, Ref: "07"), new("Mã khu", C, true, MaxLength: 50), new("Tên khu", T, true), new("Nhiệt độ thấp nhất (°C)", N, Min: -60, Max: 100), new("Nhiệt độ cao nhất (°C)", N, Min: -60, Max: 100)], UserCode: true),
            new("09", "09_DayChuyen", "Dây chuyền nấu", "Bếp trưởng", "prod-line", 2, ["Mã dây chuyền"],
                [new("Mã dây chuyền", C, true, MaxLength: 50), new("Tên dây chuyền", T, true), new("Số suất / mẻ", N, true, 1), new("Số phút / mẻ", N, true, 1), new("Mã đơn vị", C, true, Ref: "01")], UserCode: true),
            new("12", "12_NguyenLieu", "Nguyên liệu", "Mua hàng, Kế toán", "scm-ingredient", 2, ["Mã nguyên liệu"],
                [new("Mã nguyên liệu", C, true, MaxLength: 50), new("Tên nguyên liệu", T, true, MaxLength: 240), new("Nhóm", T, true, Ref: "10"), new("ĐVT kho", C, true, Ref: "05"), new("Kiểu bảo quản", L, true, List: Storage),
                 new("Cần sơ chế", Y, true), new("Hao hụt sơ chế (%)", Pct, Min: 0, Max: 99), new("Quản lý hạn dùng", Y, true), new("Số ngày hạn dùng", I, Min: 1, Max: 3650), new("Tồn tối thiểu", N, Min: 0),
                 new("Tồn an toàn", N, Min: 0), new("Giờ giữ ở kho bảo quản", I, Min: 1, Max: 720)]),
            new("14", "14_NhomMon", "Nhóm món", "Bếp trưởng", "menu-dish", 2, ["Tên nhóm món"],
                [new("Tên nhóm món", T, true), new("Mã dây chuyền", C, true, Ref: "09")]),

            new("13", "13_BangGia", "Bảng giá nhà cung cấp", "Mua hàng", "scm-supplier-material", 3, ["Mã NCC", "Mã nguyên liệu"],
                [new("Mã NCC", C, true, Ref: "11"), new("Mã nguyên liệu", C, true, Ref: "12"), new("Đơn giá chưa VAT (đ)", N, true, 1), new("ĐVT mua", C, true), new("Áp dụng từ", D, true), new("Đến ngày", D),
                 new("NCC ưu tiên", Y), new("Đặt tối thiểu", N, Min: 0), new("Số ngày đặt trước", I, Min: 0, Max: 60), new("Ngày giao", MaxLength: 100)], InitialOnly: true),
            new("15", "15_Mon", "Món ăn", "Bếp trưởng", "menu-dish", 3, ["Mã món"],
                [new("Mã món", C, true, MaxLength: 50), new("Tên món", T, true), new("Nhóm món", T, true, Ref: "14"), new("Định lượng chín (g / suất)", N, Min: 1, Max: 5000), new("Mô tả", MaxLength: Long)]),
            new("16", "16_CongThuc", "Công thức", "Bếp trưởng", "menu-recipe", 3, ["Mã món", "Mã nguyên liệu"],
                [new("Mã món", C, true, Ref: "15"), new("Mã nguyên liệu", C, true, Ref: "12"), new("Lượng tinh / 100 suất", N, true, Tiny), new("ĐVT", C, true), new("Hao hụt sơ chế (%)", Pct, Min: 0, Max: 99),
                 new("Hao hụt chế biến (%)", Pct, Min: 0, Max: 99), new("Bếp trưởng xác nhận đúng", Y), new("Ghi chú sơ chế", MaxLength: Long)], InitialOnly: true),
            new("17", "17_KhachHang", "Khách hàng", "Kinh doanh, Kế toán", "crm-customer", 3, ["Mã khách"],
                [new("Mã khách", C, true, MaxLength: 50), new("Loại khách", L, true, List: CustomerKinds), new("MST / CCCD", T, true, MaxLength: 50), new("Tên khách", T, true), new("Tên giao dịch"), new("Điện thoại", P, true, MaxLength: 50),
                 new("Email"), new("Địa chỉ", T, true, MaxLength: 500), new("NV phụ trách (mã NV)", C, Ref: "03")]),
            new("18", "18_LienHe", "Người liên hệ", "Kinh doanh", "crm-customer", 3, ["Mã khách", "Họ tên"],
                [new("Mã khách", C, true, Ref: "17"), new("Họ tên", T, true), new("Chức vụ"), new("Điện thoại", P, true, MaxLength: 100), new("Email"), new("Đại diện pháp luật", Y), new("Chủ doanh nghiệp", Y),
                 new("Người liên hệ", Y), new("Liên hệ chính", Y)]),
            new("19", "19_DiemGiao", "Điểm giao hàng", "Kinh doanh", "crm-customer", 3, ["Mã điểm giao"],
                [new("Mã khách", C, true, Ref: "17"), new("Mã điểm giao", C, true, MaxLength: 50), new("Tên điểm giao", T, true, MaxLength: 500), new("Địa chỉ", T, true, MaxLength: 1000), new("Người nhận", MaxLength: 500),
                 new("SĐT người nhận", P, MaxLength: 100), new("Nhận từ giờ", H), new("Đến giờ", H), new("Vĩ độ", N, Min: -90, Max: 90), new("Kinh độ", N, Min: -180, Max: 180), new("Mặc định", Y)]),
            new("20", "20_HopDong", "Hợp đồng", "Kinh doanh", "crm-contract", 3, ["Số hợp đồng giấy"],
                [new("Số hợp đồng giấy", T, true, MaxLength: 200), new("Mã khách", C, true, Ref: "17"), new("Ngày ký", D), new("Hiệu lực từ", D, true), new("Hiệu lực đến", D), new("Thời hạn thanh toán", MaxLength: 2000),
                 new("Tính tiền theo", L, List: Billing), new("Chỉ dùng nguyên liệu chuẩn", Y)], InitialOnly: true),
            new("21", "21_GiaSuat", "Giá suất", "Kinh doanh, Kế toán", "crm-contract", 3, ["Số hợp đồng giấy", "Bữa"],
                [new("Số hợp đồng giấy", T, true, Ref: "20"), new("Bữa", L, true, List: Meals), new("Đơn giá chưa VAT (đ / suất)", N, true, 1)], InitialOnly: true),

            new("22", "22_TonDauKy", "Tồn kho đầu kỳ", "Kho, Kế toán", "scm-inv-txn", 4, ["Mã kho", "Mã nguyên liệu", "Dạng hàng", "Mã NCC", "Ngày nhập", "Hạn dùng"],
                [new("Mã kho", C, true, Ref: "07"), new("Mã nguyên liệu", C, true, Ref: "12"), new("Dạng hàng", L, true, List: Forms), new("Số lượng", N, true, Tiny), new("Giá vốn / ĐVT kho (đ)", N, true, 0),
                 new("Mã NCC", C, Ref: "11"), new("Ngày nhập", D), new("Hạn dùng", D)], InitialOnly: true),
            new("23", "23_KhayHop", "Khay, hộp đầu kỳ", "Bếp, Giao vận", "log-packaging-ledger", 4, ["Loại khay / hộp", "Mã khách đang giữ"],
                [new("Loại khay / hộp", L, true, List: Packaging), new("Mã khách đang giữ", C, Ref: "17"), new("Số lượng", I, true, 1), new("Ghi chú", MaxLength: Long)], InitialOnly: true),
        ];

        public static readonly IReadOnlyDictionary<string, MasterImportTable> ByCode = Tables.ToDictionary(t => t.Code);

        public static readonly IReadOnlyList<(int Wave, string Name, string Need, bool Approval)> Waves =
        [
            (1, "Danh mục gốc", "Nạp ngay được", false),
            (2, "Danh mục phụ thuộc", "Cần đợt 1", false),
            (3, "Dữ liệu liên kết", "Cần đợt 2 · phải duyệt", true),
            (4, "Số đầu kỳ", "Cần đợt 3 · phải duyệt · nạp sau kiểm kê", true),
        ];
    }

    /// <summary>NAP-1.1: mã quy tắc ổn định trả về giao diện (NAP1_HOP_DONG.md mục 3).</summary>
    public static class MasterImportRule
    {
        public const string Required = "REQUIRED", NumberText = "NUMBER_TEXT", NumberInvalid = "NUMBER_INVALID", NumberRange = "NUMBER_RANGE", DateInvalid = "DATE_INVALID", TimeInvalid = "TIME_INVALID",
            CellError = "CELL_ERROR", NotInList = "NOT_IN_LIST", RefMissing = "REF_MISSING", Duplicate = "DUPLICATE", CodeFormat = "CODE_FORMAT", UnitConvert = "UNIT_CONVERT", PortionBlock = "PORTION_BLOCK",
            Expired = "EXPIRED", Rule = "RULE";
        public const string PortionHigh = "PORTION_HIGH", PortionLow = "PORTION_LOW", PriceDeviation = "PRICE_DEVIATION", PriceLate = "PRICE_LATE", ContractLate = "CONTRACT_LATE", WasteSmall = "WASTE_SMALL",
            NameDuplicate = "NAME_DUPLICATE", ContractMulti = "CONTRACT_MULTI", OpeningCostZero = "OPENING_COST_ZERO";
    }
}

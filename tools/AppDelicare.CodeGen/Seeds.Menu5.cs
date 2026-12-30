using System.Text;

namespace AppDelicare.CodeGen;

/// <summary>
/// MENU-5 (D-79, anh chốt 2026-11-23): NGUỒN DUY NHẤT của phân quyền theo TỪNG MÀN + bố cục menu theo vai trò.
/// Thay ma trận theo nhóm màn của ORG_STRUCTURE §2 (GAP-PERM-02) và gộp các ngoại lệ cũ (RightOverrides D-69, RestrictedScreens D-71,
/// TechScreens D-78 (6), ApproverOverrides BIZ-2.1, nhóm duyệt của ExtraApprovals) vào một chỗ.
/// Sinh: <c>DB/seed/ObjectMenu_seed.sql</c> (khối MENU-5), <c>DB/seed/UserRole_seed.sql</c> (chỉ thêm dòng thiếu),
/// <c>DB/scripts/D79_menu_regroup.sql</c>, <c>DB/scripts/D79_permission_matrix.sql</c> (DB đang chạy – DryRun bắt buộc).
/// Không thêm bảng / cột: nhóm quyền (UserGroup.Name = mã), mục menu, quyền đều là dữ liệu.
/// </summary>
public static partial class Seeds
{
    // ------------------------------------------------------------------ cờ quyền
    /// <summary>Cờ UserRole: A = AllowAccess, Ad = Add, E = Edit, D = Delete, P = Print, X = Export, I = Import.</summary>
    public sealed record Right(bool A, bool Ad, bool E, bool D, bool P, bool X, bool I)
    {
        public static readonly Right None = new(false, false, false, false, false, false, false);
        public Right Or(Right o) => new(A || o.A, Ad || o.Ad, E || o.E, D || o.D, P || o.P, X || o.X, I || o.I);
        public bool Any => A || Ad || E || D || P || X || I;
        /// <summary>ROLE-2: chỉ giữ các cờ có trong <paramref name="keep"/> (vd "chỉ xem" = giữ Xem + In + Xuất).</summary>
        public Right Mask(Right keep) => new(A && keep.A, Ad && keep.Ad, E && keep.E, D && keep.D, P && keep.P, X && keep.X, I && keep.I);
        public string Bits => string.Concat(new[] { A, Ad, E, D, P, X, I }.Select(b => b ? '1' : '0'));
    }

    /// <summary>X = Xem.</summary>
    private static readonly Right ViewR = new(true, false, false, false, false, false, false);
    /// <summary>S = Thêm + Sửa.</summary>
    private static readonly Right EditR = new(true, true, true, false, false, false, false);
    /// <summary>Q = Thêm + Sửa + Xóa + Nhập (nhóm chủ dữ liệu – D-79 a2).</summary>
    private static readonly Right OwnR = new(true, true, true, true, false, false, true);
    /// <summary>(IX) = In + Xuất.</summary>
    private static readonly Right PrintR = new(true, false, false, false, true, true, false);
    /// <summary>Quyền D-71 / D-78 (6) giữ nguyên cho FIN-IT trên màn tích hợp / kỹ thuật: Thêm + Sửa + In + Xuất, không Xóa / Nhập.</summary>
    private static readonly Right TechAdminR = new(true, true, true, false, true, true, false);
    /// <summary>Quyền Duyệt (D-31): AllowAccess + AllowEdit trên mục <c>#/wf-inbox?type=&lt;id&gt;</c>.</summary>
    private static readonly Right ApproveR = new(true, false, true, false, false, false, false);

    // ------------------------------------------------------------------ nhóm quyền
    /// <summary>16 nhóm chuẩn cũ (ORG_STRUCTURE §2) + 3 nhóm mới D-79 (b). Thứ tự = thứ tự in báo cáo.</summary>
    /// <remarks>ROLE-2 (D-202 a, b – anh duyệt 18/12/2026): 20 vai thực tế = 19 nhóm ở đây (+ OPS-SUPPORT khối SYSTEM, ngoài danh sách – admin cấp tay);
    /// 7 nhóm ngừng (<see cref="LegacyRoles"/>) GIỮ trong danh sách + ma trận làm vai soi agent (0 người, khối LEGACY).</remarks>
    public static readonly string[] StandardRoles =
    [
        "CEO", "CEO-PMO", "COO", "OPS-PLAN", "OPS-SCM", "OPS-WH", "OPS-KSTORE", "OPS-SCM-HEAD", "OPS-KIT", "OPS-KIT-HEAD", "OPS-LOG", "OPS-DRV", "OPS-POS", "OPS-MNT",
        "SAL-SALES", "SAL-CON", "SAL-HEAD", "SAL-CS", "FIN-ACC", "FIN-ACC-HEAD", "FIN-HR", "FIN-HR-HEAD", "FIN-IT", "QA", "SEC-HEAD", "SEC",
    ];

    /// <summary>D-79 (b): 3 nhóm mới – admin chuyển người sang trên màn Tài khoản; nhóm cũ giữ nguyên.</summary>
    public static readonly string[] NewRoles = ["SAL-HEAD", "OPS-SCM-HEAD", "OPS-WH", "OPS-KSTORE", "OPS-DRV", "OPS-KIT-HEAD", "FIN-ACC-HEAD", "FIN-HR-HEAD", "SEC-HEAD", "SEC"]; // KHO-2.1 (D-164 b): + Nhân viên kho bảo quản // GH-2.3 (D-198 f): + Tài xế // ROLE-2 (D-202 a): + 3 trưởng kiểu cộng thêm + 2 bảo vệ

    /// <summary>ROLE-2 (D-202 b): 7 nhóm ngừng – chuyển hết người, khối LEGACY (ẩn khỏi ô chọn), giữ ma trận nền làm vai soi agent (PLAN ← OPS-PLAN, PROC ← OPS-SCM, CSKH ← SAL-CS).</summary>
    public static readonly string[] LegacyRoles = ["OPS-PLAN", "OPS-SCM", "OPS-KSTORE", "OPS-POS", "OPS-MNT", "SAL-CON", "SAL-CS"];

    /// <summary>ROLE-2 (D-202 a): 20 vai thực tế theo thứ tự mockup (mã nhóm, tên hiển thị). OPS-SUPPORT không trong StandardRoles (D-202 g).</summary>
    public static readonly (string Code, string Name)[] Role20 =
    [
        ("CEO", "Tổng giám đốc"), ("CEO-PMO", "Trợ lý TGĐ"), ("COO", "Giám đốc vận hành"), ("FIN-HR-HEAD", "TP nhân sự"), ("FIN-HR", "Nhân sự"),
        ("FIN-ACC-HEAD", "Kế toán trưởng"), ("FIN-ACC", "Nhân viên kế toán"), ("SAL-HEAD", "TP kinh doanh"), ("SAL-SALES", "Nhân viên kinh doanh"), ("QA", "Nhân viên QA"),
        ("OPS-KIT-HEAD", "Bếp trưởng"), ("OPS-KIT", "Nhân viên bếp"), ("OPS-SCM-HEAD", "Quản lý kho"), ("OPS-WH", "Nhân viên kho"), ("OPS-LOG", "Quản lý giao vận"),
        ("OPS-DRV", "Nhân viên giao vận"), ("SEC-HEAD", "Quản lý bảo vệ"), ("SEC", "Nhân viên bảo vệ"), ("FIN-IT", "Quản trị hệ thống"), ("OPS-SUPPORT", "Hỗ trợ vận hành"),
    ];

    /// <summary>ROLE-2 (D-202 d): nhóm trưởng KIỂU CỘNG THÊM – người là trưởng = nhóm nhân viên + nhóm này (chỉ phần duyệt / sửa riêng).</summary>
    public static readonly (string Head, string Staff)[] AdditiveHeads = [("OPS-KIT-HEAD", "OPS-KIT"), ("FIN-ACC-HEAD", "FIN-ACC"), ("FIN-HR-HEAD", "FIN-HR")];

    /// <summary>ROLE-2 (D-202 b, i, m): nhóm cũ → nhóm mới khi chuyển người (DB/scripts/ROLE2_user_groups.sql, test quét theo người).</summary>
    public static readonly (string From, string[] To)[] Role2Moves =
    [
        ("OPS-PLAN", ["SAL-SALES"]), ("OPS-SCM", ["SAL-SALES"]), ("SAL-CON", ["SAL-SALES"]), ("SAL-CS", ["SAL-SALES"]),
        ("OPS-KSTORE", ["OPS-WH"]), ("OPS-POS", ["OPS-DRV"]), ("OPS-MNT", ["OPS-KIT"]), // PROPOSED – BA/PO CONFIRM: kỹ thuật → Nhân viên bếp; Sửa Dây chuyền theo việc sang Bếp trưởng (D-202 c) – admin thêm OPS-KIT-HEAD nếu cần
    ];

    // ------------------------------------------------------------------ bố cục menu (MENU-5.4)
    /// <summary>Nhóm menu cấp 1: MetaLink, tên, tên seed cũ (đổi tên chỉ khi DB đang mang 1 trong các tên này), thứ tự nhóm, ShortName, các mục cấp 2 theo thứ tự.</summary>
    public sealed record MenuGroup(string Link, string Name, string[] OldNames, int Order, string ShortName, string[] Items);

    public const string MyWorkGroupLink = "#/group/00";

    /// <summary>HOME-1 (D-200 g) → ROLE-2 (D-202 o – anh duyệt 18/12 12:40): nhóm có quyền Thêm "Giao việc" (wf-task) = CEO, CEO-PMO, COO + 7 trưởng.</summary>
    public static readonly string[] WorkTaskAssigners = ["CEO", "CEO-PMO", "COO", "FIN-HR-HEAD", "FIN-ACC-HEAD", "SAL-HEAD", "OPS-KIT-HEAD", "OPS-SCM-HEAD", "OPS-LOG", "SEC-HEAD"];

    /// <summary>Danh sách HOME-1 trước ROLE-2 – chỉ dùng cho ma trận nền (vai soi agent; agent chỉ có cờ Xem nên không đổi gì).</summary>
    private static readonly string[] WorkTaskAssignersBase = ["CEO", "COO", "SAL-HEAD", "OPS-SCM-HEAD", "OPS-PLAN", "OPS-KIT", "OPS-LOG", "OPS-POS", "OPS-MNT", "QA", "FIN-ACC", "FIN-HR"];

    public static readonly MenuGroup[] Menu5Groups =
    [
        new(MyWorkGroupLink, "Trang chủ", ["Việc của tôi"], 10, "my", ["home", "wf-task", "hr-my", "ai-bot-tro-ly", "ai-phan-tich-tep"]), // AI-29 (D-216 b): Trợ lý phân tích tệp – mục quyền ẩn (nút đính tệp trong màn Trợ lý) // AI-28.9b (D-215 a): Trợ lý – nhóm Trang chủ (không lên thanh bên), FE ghim mục đơn "Trợ lý" ngay trên Phê duyệt // HOME-1 (D-200 a, g): Trang chủ mục đầu + Giao việc cạnh Phê duyệt; hr-my ẩn (Ui6HiddenLinks)
        new(ApprovalGroupLink, "Phê duyệt", [], 20, "approve",
        [
            "wf-inbox?type=wf-inbox", "wf-inbox?type=crm-contract", "wf-inbox?type=crm-price-policy", "wf-inbox?type=crm-order", "wf-inbox?type=menu-recipe",
            "wf-inbox?type=menu-recipe-l1", // FIX-E2E-1.7 (D-163 j): công thức cấp 1 bếp trưởng – chỉ dùng khi bật ApprovalSteps:RECIPE_VERSION
            "wf-inbox?type=menu-menu", "wf-inbox?type=menu-change-request",
            "wf-inbox?type=week-plan-menu-l1", "wf-inbox?type=week-plan-menu-l2", "wf-inbox?type=week-plan-l1", "wf-inbox?type=week-plan-l2", // KHT (D-228 c, f): thực đơn + kế hoạch tuần duyệt COO → Tổng giám đốc
            "wf-inbox?type=scm-pm", // PM-1 (D-180 d): Phê duyệt › Phiếu mua – một cấp; MH-1.9 (D-217 k): chỉ CEO; 4 mục duyệt mua cũ dưới đây ẩn + thu quyền
            "wf-inbox?type=scm-pr-l1", "wf-inbox?type=scm-pr-l2", "wf-inbox?type=scm-po",
            "wf-inbox?type=scm-po-director", "wf-inbox?type=scm-stockcount", "wf-inbox?type=scm-stockcount-l2", "wf-inbox?type=scm-adjustment",
            "wf-inbox?type=prod-plan", "wf-inbox?type=qc-inspection", "wf-inbox?type=prod-batch", "wf-inbox?type=scm-lot", "wf-inbox?type=qc-hold", "wf-inbox?type=hr-leave",
            "wf-inbox?type=hr-swap", "wf-inbox?type=scm-pr", "wf-inbox?type=adm-user",
            "wf-inbox?type=log-load-short", // UI-6.49 (6) (D-127 e): xếp xe khi chuyến chưa đủ thực đơn
            "wf-inbox?type=log-plan", // GV-2.3 (D-213 b): duyệt kế hoạch giao vận tuần – COO
            "wf-inbox?type=crm-recon-reopen", // ACC-3 (D-131 g): mở lại đối soát đã chốt
            "wf-inbox?type=acc-period-unlock", // ACC-4 (D-131 h): mở khóa kỳ kế toán
            "wf-inbox?type=sys-import", // NAP-1.6 (D-223): duyệt nạp dữ liệu gốc đợt 3, 4
            "wf-inbox?type=scm-disposal", // KHO-2.4b (D-164 g): đề xuất hủy hàng (Kho + kho bảo quản)
            "wf-inbox?type=dash-waste-std", // SCB-4.2 (D-161 j): chuẩn hao hụt – lãnh đạo duyệt
            "wf-inbox?type=ai-agent-cmd", // AI-9 (D-133): lệnh ghi của agent (ghi 2 pha)
            "wf-inbox?type=kb-sop", // AI-12 (D-133): duyệt SOP / hướng dẫn / quyết định của kho tri thức
            "wf-inbox?type=sal-portal-article", // PORTAL-BV-1 (D-234 c): bài viết trang khách – Trưởng phòng Kinh doanh hoặc COO, một cấp
        ]),
        // MENU-7 (D-212 b, c – anh duyệt 2026-12-22 11:32): 12 nhóm theo mảng việc – mã nhóm giữ (#/group/xx), đổi tên / chuyển mục; mục hiện trên thanh bên đứng trước,
        // mục ẩn / tab (giữ dòng + quyền) đứng sau. Trang chủ (#/group/00) không lên thanh bên (FE dbNav); Phê duyệt là một mục đơn đầu thanh bên (FE).
        new("#/group/01", "Ban điều hành", ["Tổng quan điều hành", "Điều hành"], 100, "kpi", ["dash-exec", "dash-waste", "kpi-daily", "kpi-monthly", "cost-meal", "dash-pl", "ai-ban-tin-sang", "ai-ban-tin-chieu", "ai-ban-tin-kho", "ai-ban-tin-bep", "ai-ban-tin-kd"]) /* AI-28.9b (D-215 a): Trung tâm Agent rời Ban điều hành → Vận hành trợ lý (Quản trị hệ thống); Trợ lý (ai-bot-tro-ly) = mục đơn trên Phê duyệt – nhóm Trang chủ, FE ghim */, // AI-28.8 (D-215 h): Báo cáo sử dụng trợ lý (mục quyền ẩn) · AI-23.1 (D-142): Dùng bot Trợ lý (mục quyền ẩn) · AI-25.4 (D-143): 5 mục quyền nhận bản tin (ẩn khỏi sidebar – tab quyền của Trung tâm Agent) // AI-21 (D-138 a, b): Trung tâm Agent dưới Phê duyệt; 5 mục tab ẩn khỏi sidebar (FE), giữ dòng quyền IsActive = 1 // UI-6.27 (D-108) Giá vốn & lãi gộp; UI-6.28 (D-109): kpi-monthly ẩn (gộp vào Chỉ số kinh doanh), Phê duyệt cuối nhóm
        // MENU-7 (D-212 b): "Khách hàng & NCC" (thay Kinh doanh) – Khách hàng · Hợp đồng · Phản ánh khách hàng · Nhà cung cấp & báo giá · Nguyên liệu.
        new("#/group/02", "Khách hàng & NCC", ["Kinh doanh & Đơn hàng", "Kinh doanh"], 200, "sales",
            ["crm-customer", "crm-contract", "log-complaint", "scm-supplier", "scm-ingredient", "crm-price-policy", "crm-location", "crm-contact", "scm-supplier-material", "scm-ingredient-cat"]),
        // RETAIL-1 (D-135) – D-134: đưa vào nguồn hội tụ (trước đây chỉ ở DB/seed/ObjectMenu_retail_seed.sql) – quyền ở RetailRights.
        new("#/group/02c", "Bán lẻ", [], 260, "retail", ["sal-retail-order", "sal-retail-product"]), // PORTAL-BV-1 (D-234 l): Nội dung trang khách chuyển sang Danh mục & tài liệu (#/group/12)
        // MENU-7 (D-212 b): "Kế hoạch kinh doanh" (thay Thực đơn & Món ăn + Mua hàng) – đúng trình tự làm: Món ăn → Danh sách menu → Thực đơn tuần → Đăng ký suất tuần →
        // Đơn hàng theo ngày → Mua hàng (MENU-SET-1 D-207 k: Danh sách menu; MH-1.9 D-217 c: Đơn mua hàng ẩn – giữ dòng + quyền).
        new("#/group/03", "Kế hoạch kinh doanh", ["Thực đơn & Món ăn"], 300, "menu",
            ["menu-dish", "menu-set", "menu-menu", "crm-order-week", "crm-order", "scm-purchase", "week-plan", "scm-po", "menu-assignment", "menu-change-request", "menu-recipe", "menu-dish-cat", "crm-forecast", "scm-requirement", "scm-pr", "week-plan-money"]),
        // MENU-7 (D-212 c): nhóm "Mua hàng" bỏ – mục sang Khách hàng & NCC / Kế hoạch kinh doanh; dòng nhóm giữ, tắt (Ui6HiddenLinks). Ghi chú cũ – PM-1 (D-180 f): một màn "Mua hàng" (3 tab) thay Kế hoạch mua + Đề nghị mua (ẩn + thu quyền); Đơn mua giữ để tra cứu (chỉ xem) // KHM-1.3 (D-166 g, k): Đề nghị mua xuống sau Bảng giá NCC (tra cứu – đề nghị vẫn là chứng từ duyệt dưới khối NCC); quyền giữ
        new("#/group/04", "Mua hàng", ["Mua hàng & Kho"], 400, "scm", []),
        new("#/group/04b", "Kho", ["Quản lý Kho"], 450, "wh", // MENU-7 (D-212 c): Quản lý Kho → Kho
            ["scm-today", "scm-kstore", "scm-prep", "scm-inv-balance", "scm-docs", "scm-wh-status", "scm-gr", "scm-issue", "scm-transfer", "scm-stockcount", "scm-supplier-return", "scm-disposal", "scm-label", "scm-lot", "scm-inv-txn", "scm-reservation", "scm-consumption-var", "scm-inv-policy"]), // KHO-4.3 (D-185 e): Kho 11 → 6 mục hiện – 6 loại chứng từ thành tab của Chứng từ kho (MenuTabs, giữ quyền)
        new("#/group/05", "Sản xuất", ["Sản xuất & Giá thành"], 500, "production", ["prod-plan", "prod-kitchen-today", "log-packing-order", "prod-book", "prod-order", "prod-batch", "prod-output", "prod-waste"]), // MENU-7 (D-212 c): Kế hoạch sản xuất lên đầu nhóm // SX-1.4 (D-191): Bếp hôm nay · Kế hoạch sản xuất · Sổ sản xuất; MENU-6 (D-201 h): + Chia suất & đóng gói (việc của Bếp) – 4 mục
        new("#/group/05b", "Giá thành", [], 550, "cost", ["cost-standard", "cost-actual"]), // UI-6.27 (D-108): nhóm ẩn – 2 mục ẩn, quyền theo cost-meal
        new("#/group/06", "Chất lượng & ATTP", ["QC & An toàn thực phẩm"], 600, "qc",
            ["qc-record", "qc-review", "qc-supplier-issue", "qc-book", "qc-checklist", // QA-1.5 (D-190): hiện 5 mục – Ghi ATTP hôm nay · Hậu kiểm QA · Sự cố NCC · Sổ ATTP · Bộ kiểm tra
             "qc-inspection", "qc-checklist-result", "qc-temperature", "qc-cleaning", "qc-cleaning-result"]), // tab (QcTabs – giữ dòng quyền IsActive = 1, không lên thanh bên): form ghi + API cũ
        new("#/group/07", "Giao vận", ["Đóng gói & Giao nhận", "Đóng gói & Giao hàng", "Giao hàng"], 700, "logistics", // MENU-7 (D-212 c): Giao hàng → Giao vận
        [
            // GH-2.3 (D-198 b): hiện 4 mục – Chia suất & đóng gói · Giao hàng hôm nay · Chuyến của tôi · Sổ giao hàng; Khay hộp theo khách = tab Khay hộp của Sổ giao hàng
            // (giữ dòng quyền, không lên thanh bên – TabItems); Loại hộp / khay + Định mức bao bì sang Danh mục hệ thống.
            // MENU-6 (D-201 h): Chia suất & đóng gói sang nhóm Sản xuất → nhóm đổi tên "Giao hàng", 3 mục.
            // GV-2 (D-213 b): Kế hoạch giao vận tuần – mục đầu nhóm (OPS-LOG lập, COO duyệt ở Phê duyệt › Kế hoạch giao vận).
            "log-plan", "log-route", "log-my-trip", "log-execution", "log-packaging-ledger", "log-packing-result", "log-delivery-order", "log-loading", "log-gps", "log-pod",
            "log-container-return", "log-return-inspection",
        ]),
        // ACC-1 (D-131 b – anh chốt 2026-11-26): nhóm "Kế toán" – Bảng kê thanh toán CHUYỂN từ Kinh doanh (giữ screen-id crm-billing, không mất quyền).
        // MENU-7 (D-212 b, c): Kế toán sau Giao vận – Đối soát suất ăn (từ Kinh doanh – đầu chuỗi doanh thu) · Bảng kê thanh toán · Chứng từ kế toán · Chốt sổ tháng.
        new("#/group/02b", "Kế toán", [], 750, "acc", ["crm-reconciliation", "crm-billing", "acc-voucher", "acc-period", "acc-amis-code", "acc-amis-recon"]),
        // #/wf-inbox (Hộp phê duyệt cũ) giữ dòng – là quyền của API duyệt (xem chi tiết mọi yêu cầu); FE bỏ khỏi sidebar khi có "Tất cả yêu cầu duyệt".
        new("#/group/08", "Nhân sự", ["Nhân sự & Phê duyệt"], 800, "hr", ["adm-employee", "hr-shift-assign", "hr-attendance", "hr-leave", "hr-swap", "wf-inbox"]),
        // UI-6.40 (D-121): nhóm "Danh mục hệ thống" – 10 mục (+ mục ẩn đi theo màn cha), ngay trên Quản trị hệ thống; chỉ đổi nhóm / thứ tự, quyền giữ nguyên.
        // MENU-6 (D-201 b): một mục "Danh mục" (#/sys-catalog – dòng ObjectMenu thật, trang thẻ); các danh mục khác giữ dòng + quyền (IsActive = 1) nhưng không lên thanh bên (FE CHILD).
        // MENU-7 (D-212 b, c): "Danh mục & tài liệu" = Danh mục hệ thống + Tài liệu & Tri thức – hiện 2 mục: Danh mục · Tài liệu & Tri thức (Kho tri thức).
        // AI-6 (D-133): mục quyền từng thư mục kho (knowledge?folder=<mã>: Xem = đọc, Sửa = soạn) không lên sidebar – điều hướng trong màn. Kho tri thức không tính là màn nghiệp vụ (KnowledgeItem).
        new("#/group/12", "Danh mục & tài liệu", ["Danh mục hệ thống"], 950, "catalog",
        [
            "sys-catalog", "knowledge",
            "sal-portal-content", "sal-portal-article", // PORTAL-BV-1 (D-234 l): Nội dung trang khách; Bài viết = tab (mục quyền riêng, không lên thanh bên – TabItems)
            "adm-orgunit", "adm-company", "adm-position", "hr-shift", "scm-uom", "scm-uom-conversion", "scm-warehouse", "scm-zone", "scm-location",
            "prod-line", "prod-workstation", "log-vehicle", "log-packaging-type", "log-packaging-norm", "adm-reference", "adm-admin-unit", "kpi-definition",
            "user-guide", "knowledge?folder=10", "knowledge?folder=20", "knowledge?folder=30", "knowledge?folder=40", "knowledge?folder=45", "knowledge?folder=50", "knowledge?folder=55", "knowledge?folder=60", "knowledge?folder=70", "knowledge?folder=80", "knowledge?folder=95", "knowledge?folder=96", "knowledge?folder=97", "knowledge?folder=98", "knowledge?folder=99", "knowledge?folder=bod",
            "knowledge?folder=05", "knowledge?folder=15", "knowledge?folder=20-hd", "knowledge?folder=40-hd", "knowledge?folder=60-ct", "knowledge?folder=70-hs", "knowledge?folder=80-hdsd"]), // AI-22.1 (D-141, §7.9): vùng tài liệu doanh nghiệp
        // MENU-7 (D-212 c): nhóm "Tài liệu & Tri thức" gộp vào Danh mục & tài liệu – dòng nhóm giữ, tắt (Ui6HiddenLinks).
        new("#/group/13", "Tài liệu & Tri thức", ["Tri thức"], 980, "knowledge", []),
        // MENU-6 (D-201 d): gộp nhóm "Nhật ký & Tích hợp" (#/group/09 – tắt) vào Quản trị hệ thống: 9 mục trên thanh bên (… · Nhật ký hệ thống · Kênh tin nhắn – BOT-OFF-4, D-208 k);
        // Truy cập / Tích hợp / Tính chỉ số = tab của Nhật ký hệ thống, Tin đến / Kênh / Bot / Liên kết chat = tab của Kênh tin nhắn (giữ dòng + quyền, MenuTabs).
        new("#/group/10", "Quản trị hệ thống", [], 1000, "admin",
        [
            "adm-user", "adm-usergroup", "adm-permission", "adm-objectmenu", "ai-agents", "sys-import", "adm-document", // AI-28.9b (D-215 a): Vận hành trợ lý sau Cấu hình menu
            "adm-job", "adm-audit", "adm-access-log", "int-log", "kpi-refresh", "adm-merge-conflict", "int-outbound", "int-inbound", "int-channel", "int-bot", "int-identity",
            "ai-agent-log", "ai-flow", "ai-tasks", "ai-schedule", "ai-cost", "ai-bao-cao-ngay", // AI-28.9b: mục quyền tab của Vận hành trợ lý (không lên thanh bên – MenuTabs)
            "bot-van-hanh", "bot-dieu-hanh",
        ]),
        // bot-van-hanh / bot-dieu-hanh: mục "quyền vào bot" (D-62) – BOT-OFF-4 (D-208 k): ngừng (IsActive = 0, Ui6HiddenLinks), giữ dòng + quyền cũ để tra cứu; ma trận không quản.
        // MENU-6 (D-201 d): nhóm cũ – các mục chuyển sang Quản trị hệ thống; dòng nhóm giữ, tắt (Ui6HiddenLinks).
        new("#/group/09", "Nhật ký & Tích hợp", ["Tích hợp & Chỉ số", "Tích hợp & KPI"], 1050, "kpi", []),
        // AI-6 (D-133): nhóm "Trợ lý AI" – AI-21 (D-138 a): bỏ khỏi sidebar (IsActive = 0, giữ dòng), các mục chuyển vào nhóm Điều hành.
        new("#/group/14", "Trợ lý AI", [], 1060, "ai", []),
    ];

    /// <summary>RETAIL-1 (D-135): nhóm × mục Bán lẻ × cờ XemThemSuaXoaInXuatNhap (nguồn: ObjectMenu_retail_seed.sql).</summary>
    public static readonly (string Role, string Link, string Flags)[] RetailRights =
    [
        ("SAL-HEAD", "sal-retail-order", "1111111"), ("SAL-HEAD", "sal-retail-product", "1111111"),
        // KD-1.8 (D-165 n): NV kinh doanh (SAL-SALES) không còn mục Bán lẻ (menu KD ~10 mục) – Bán lẻ do SAL-HEAD / SAL-CS / điểm phát.
        ("SAL-CS", "sal-retail-order", "1110110"), ("SAL-CS", "sal-retail-product", "1000000"),
        ("OPS-POS", "sal-retail-order", "1110110"), ("OPS-POS", "sal-retail-product", "1000000"),
        ("OPS-LOG", "sal-retail-order", "1010100"),
        ("OPS-KIT", "sal-retail-order", "1000100"), ("OPS-PLAN", "sal-retail-order", "1000100"),
        ("FIN-ACC", "sal-retail-order", "1000110"), ("FIN-ACC", "sal-retail-product", "1000110"),
        ("CEO", "sal-retail-order", "1000110"), ("CEO", "sal-retail-product", "1000110"),
        ("COO", "sal-retail-order", "1000110"), ("COO", "sal-retail-product", "1000110"),
        ("CEO-PMO", "sal-retail-order", "1000000"), ("CEO-PMO", "sal-retail-product", "1000000"),
        ("FIN-IT", "sal-retail-order", "1000000"), ("FIN-IT", "sal-retail-product", "1000000"),
        // PORTAL-CONTENT-1 (2026-12-08 – PROPOSED – BA/PO CONFIRM): Trưởng KD soạn nội dung trang khách (thêm / sửa / ẩn chính sách); Ban GĐ + CSKH xem.
        ("SAL-HEAD", "sal-portal-content", "1111000"), ("SAL-CS", "sal-portal-content", "1000000"),
        ("CEO", "sal-portal-content", "1000000"), ("COO", "sal-portal-content", "1000000"),
        // PORTAL-BV-1 (D-234, đặc tả BV1-1): Bài viết = mã quyền riêng. Xem / Thêm / Sửa (soạn, gửi duyệt); Xóa = quản lý chuyên mục (Trưởng phòng Kinh doanh);
        // Duyệt + Ẩn / Hiện = mục #/wf-inbox?type=sal-portal-article (Approvers5: SAL-HEAD, COO).
        ("SAL-SALES", "sal-portal-article", "1110000"), ("SAL-HEAD", "sal-portal-article", "1111000"),
        ("COO", "sal-portal-article", "1000000"), ("CEO", "sal-portal-article", "1000000"),
    ];

    /// <summary>MENU-SET-1 (D-207 k – anh duyệt 2026-12-20): Danh sách menu – NV kinh doanh, TP kinh doanh lập / sửa; Bếp trưởng, COO, QA xem (cờ A Ad E D P X I).</summary>
    public static readonly (string Role, string Link, string Flags)[] MenuSetRights =
    [
        ("SAL-SALES", "menu-set", "1110010"), ("SAL-HEAD", "menu-set", "1110010"),
        ("OPS-KIT-HEAD", "menu-set", "1000000"), ("COO", "menu-set", "1000000"), ("QA", "menu-set", "1000000"), ("CEO", "menu-set", "1000000"),
    ];

    /// <summary>AI-6 (D-133) §7.4: thư mục kho tri thức → nhóm được xem / chủ thư mục (Sửa). Ban GĐ xem mọi thư mục (kể cả BOD); 80 + 99 mọi nhóm xem.</summary>
    public static readonly (string Folder, string[] Viewers, string[] Owners)[] KnowledgeFolderRights =
    [
        ("10", [], ["CEO", "COO"]),
        ("20", ["SAL-SALES", "SAL-CON", "SAL-HEAD", "SAL-CS", "FIN-ACC", "OPS-LOG"], ["SAL-HEAD"]),
        ("30", ["OPS-PLAN", "OPS-SCM", "OPS-SCM-HEAD", "OPS-KIT", "SAL-HEAD", "QA"], ["OPS-KIT"]),
        ("40", ["OPS-SCM", "OPS-SCM-HEAD", "OPS-WH", "OPS-PLAN", "QA", "FIN-ACC"], ["OPS-WH", "OPS-SCM-HEAD"]),
        ("45", ["QA", "OPS-KIT", "OPS-WH", "OPS-LOG"], ["QA"]),
        ("50", ["OPS-KIT", "OPS-PLAN", "QA"], ["OPS-KIT"]),
        ("55", ["OPS-LOG", "SAL-CS", "SAL-HEAD", "QA"], ["OPS-LOG"]),
        ("60", ["FIN-ACC", "OPS-SCM-HEAD"], ["FIN-ACC"]),
        ("70", [], ["FIN-HR"]), // AI-22.1: Nội quy / quy định ca – mọi nhóm nội bộ xem (vòng StandardRoles)
        ("80", [], ["COO"]),
        ("95", ["FIN-IT"], ["FIN-IT"]),
        ("96", ["FIN-IT"], []),
        ("97", ["FIN-IT"], []),
        ("98", ["FIN-IT"], []),
        ("99", [], ["FIN-IT"]),
        ("bod", [], ["CEO"]),
        // AI-22.1 (D-141, §7.9) – Ban GĐ (CEO / CEO-PMO / COO) xem ở vòng riêng; vùng cá nhân chỉ Nhân sự + CEO.
        ("05", [], ["CEO-PMO"]),
        ("15", ["SAL-HEAD", "OPS-SCM-HEAD", "OPS-KIT", "OPS-WH", "OPS-LOG", "QA", "FIN-ACC", "FIN-HR"], ["CEO", "COO", "SAL-HEAD", "OPS-SCM-HEAD", "OPS-KIT", "QA", "FIN-ACC", "FIN-HR"]),
        ("20-hd", ["FIN-ACC"], ["SAL-HEAD", "SAL-CON"]),
        ("40-hd", ["FIN-ACC", "OPS-SCM"], ["OPS-SCM-HEAD"]),
        ("60-ct", [], ["FIN-ACC"]),
        ("70-hs", ["CEO"], ["FIN-HR"]),
    ];

    /// <summary>Mục do seed / màn khác quản quyền – ma trận không đặt cờ (D-62 quyền vào bot).</summary>
    /// <summary>
    /// KHT (D-228 a, l – anh chốt 2026-12-26): Kế hoạch tuần – xem: các nhóm đang xem Thực đơn tuần / Đăng ký suất tuần (người thật) + Kế toán;
    /// trình / rút kế hoạch (Sửa): NV + TP kinh doanh. Từng bước vẫn theo quyền màn cũ. Xem doanh thu, lãi lỗ: Tổng giám đốc, COO, TP kinh doanh, Kế toán.
    /// </summary>
    public static readonly (string Role, string Link, string Flags)[] WeekPlanRights =
    [
        ("SAL-SALES", "week-plan", "1110010"), ("SAL-HEAD", "week-plan", "1110010"), // KHT-GO-3: Xuất danh sách – như quyền Xuất của Đăng ký suất tuần
        ("CEO", "week-plan", "1000000"), ("CEO-PMO", "week-plan", "1000000"), ("COO", "week-plan", "1000000"), ("OPS-KIT-HEAD", "week-plan", "1000000"), ("OPS-KIT", "week-plan", "1000000"),
        ("OPS-SCM-HEAD", "week-plan", "1000000"), ("OPS-LOG", "week-plan", "1000000"), ("QA", "week-plan", "1000000"), ("FIN-IT", "week-plan", "1000000"),
        ("FIN-ACC", "week-plan", "1000000"), ("FIN-ACC-HEAD", "week-plan", "1000000"),
        // KHT-GO-1 (D-228 v): các vai đang có quyền ở Thực đơn tuần / Đăng ký suất tuần mà chưa có dòng Kế hoạch tuần – chỉ Xem (từng bước theo quyền màn cũ, không xem tiền).
        ("OPS-PLAN", "week-plan", "1000000"), ("OPS-SCM", "week-plan", "1000000"), ("OPS-POS", "week-plan", "1000000"), ("SAL-CON", "week-plan", "1000010"), ("SAL-CS", "week-plan", "1000000"),
        ("CEO", "week-plan-money", "1000000"), ("COO", "week-plan-money", "1000000"), ("SAL-HEAD", "week-plan-money", "1000000"),
        ("FIN-ACC", "week-plan-money", "1000000"), ("FIN-ACC-HEAD", "week-plan-money", "1000000"),
    ];

    public static readonly string[] MatrixSkipLinks = ["#/bot-van-hanh", "#/bot-dieu-hanh"];

    /// <summary>Mục mới MENU-5 (chưa có trong seed cũ): link → (tên, ShortName/phase).</summary>
    public static readonly IReadOnlyDictionary<string, (string Name, string Phase)> Menu5NewItems = new Dictionary<string, (string, string)>
    {
        ["hr-my"] = ("Việc của tôi", "P8"),
        ["home"] = ("Trang chủ", "P8"), // HOME-1 (D-200 a)
        ["menu-set"] = ("Menu món ăn", "MENU-SET"),
        // KHT (D-228 a, c, f, l): Kế hoạch tuần + 4 mục duyệt hai cấp + mục quyền xem doanh thu / lãi lỗ (ẩn khỏi thanh bên, giữ quyền).
        ["week-plan"] = ("Kế hoạch tuần", "KHT"),
        ["wf-inbox?type=week-plan-menu-l1"] = ("Thực đơn tuần – cấp COO", "KHT"),
        ["wf-inbox?type=week-plan-menu-l2"] = ("Thực đơn tuần – cấp Tổng giám đốc", "KHT"),
        ["wf-inbox?type=week-plan-l1"] = ("Kế hoạch tuần – cấp COO", "KHT"),
        ["wf-inbox?type=week-plan-l2"] = ("Kế hoạch tuần – cấp Tổng giám đốc", "KHT"),
        ["week-plan-money"] = ("Xem doanh thu, lãi lỗ kế hoạch tuần", "KHT"), // MENU-SET-1 (D-207 a, k): menu lập sẵn cho 1 bữa, gắn nhiều bữa – trần FC
        ["sys-catalog"] = ("Danh mục", "MENU-6"), // MENU-6 (D-201 b): trang thẻ danh mục – dòng ObjectMenu thật (trước UI-6.40 chỉ là mục FE "Tổng quan danh mục")
        ["wf-task"] = ("Giao việc", "P8"), // HOME-1 (D-200 g): danh sách đủ việc được giao (WorkTask)
        ["wf-inbox?type=menu-recipe-l1"] = ("Công thức – cấp 1", "FIX-E2E-1.7"), // D-163 j: bếp trưởng duyệt cấp 1 (khi bật ApprovalSteps:RECIPE_VERSION)
        ["adm-job"] = ("Job tự động", "P0"),
        ["sys-import"] = ("Nhập dữ liệu gốc", "P0"),
        // ACC-1 (D-131 b): nhóm Kế toán – Chứng từ kế toán (ACC-2), Khớp mã AMIS (ACC-1), Đối chiếu với AMIS (ACC-8), Khóa kỳ (ACC-4).
        ["acc-voucher"] = ("Chứng từ kế toán", "ACC"),
        ["wf-inbox?type=crm-recon-reopen"] = ("Mở lại đối soát", "ACC"), // ACC-3 (D-131 g)
        ["wf-inbox?type=acc-period-unlock"] = ("Mở khóa kỳ", "ACC"), // ACC-4 (D-131 h)
        ["wf-inbox?type=sys-import"] = ("Nhập dữ liệu gốc", "SYS"), // NAP-1.6 (D-223)
        ["wf-inbox?type=scm-disposal"] = ("Đề xuất hủy hàng", "KHO"), // KHO-2.4b (D-164 g)
        ["wf-inbox?type=dash-waste-std"] = ("Chuẩn hao hụt", "SCB"), // SCB-4.2 (D-161 j)
        ["scm-purchase"] = ("Mua hàng", "PM"), // PM-1 (D-180 f); MENU-6 (D-201 g): "Kế hoạch & phiếu mua"; MH-1.9 (D-217 c): "Mua hàng" (đổi tên DB qua MenuRenames)
        ["wf-inbox?type=scm-pm"] = ("Phiếu mua", "PM"), // PM-1 (D-180 d)
        ["wf-inbox?type=ai-agent-cmd"] = ("Lệnh của agent", "AI"), // AI-9 (D-133)
        ["wf-inbox?type=kb-sop"] = ("Duyệt SOP", "AI"), // AI-12 (D-133)
        ["ai-tasks"] = ("Giao xử lý câu hỏi trợ lý", "AI"), // AI-12 (D-133); AI-21 (D-138 b): tab Giao việc của Trung tâm Agent
        ["dash-pl"] = ("Kết quả kinh doanh", "RPT"), // RPT-1.1 (D-140 a): tab Kết quả kinh doanh của Bảng điều hành – mục quyền ẩn
        // AI-25.4 (D-143): mục quyền nhận bản tin dựng bằng mẫu (ban-tin.yaml muc_quyen) – ẩn khỏi sidebar.
        ["ai-bot-tro-ly"] = ("Trợ lý", "AI"), // AI-23.1 (D-142): người hỏi Trợ lý trên web phải có quyền Xem (thay Agent:AskingGroups); BOT-OFF-4 (D-208 k): đổi tên, bỏ bot Telegram
        ["ai-ban-tin-sang"] = ("Bản tin sáng – Ban GĐ", "AI"),
        ["ai-ban-tin-chieu"] = ("Báo cáo cuối ngày – Ban GĐ", "AI"),
        ["ai-ban-tin-kho"] = ("Bản tin kho buổi sáng", "AI"),
        ["ai-ban-tin-bep"] = ("Bản tin bếp đầu ca", "AI"),
        ["ai-ban-tin-kd"] = ("Nhắc chốt suất", "AI"),
        ["ai-phan-tich-tep"] = ("Trợ lý phân tích tệp", "AI"), // AI-29 (D-216 b): mục quyền ẩn – đính tệp Excel ở màn Trợ lý (kiểm lỗi · đối soát doanh thu · lãi giảm); mặc định CEO, COO
        ["ai-bao-cao-ngay"] = ("Báo cáo sử dụng trợ lý", "AI"), // AI-28.8 (D-215 h): mục quyền ẩn – báo cáo ngày (07:00), mặc định chỉ CEO
        ["ai-cost"] = ("Chi phí & hạn mức", "AI"), // AI-21 (D-138 g): mục quyền ẩn – chi phí AI chỉ CEO / COO / FIN-IT
        ["acc-amis-code"] = ("Khớp mã AMIS", "ACC"),
        ["acc-amis-recon"] = ("Đối chiếu với AMIS", "ACC"),
        ["acc-period"] = ("Chốt sổ tháng", "ACC"), // MENU-6 (D-201 c, g): Chốt sổ tháng = tab Đối chiếu AMIS · Khóa kỳ
        ["scm-supplier-return"] = ("Trả hàng NCC", "ACC"),
        ["scm-disposal"] = ("Hủy hàng", "KHO"), // KHO-3.2 (D-182 f): mục quyền riêng Hủy hàng (thay mượn quyền Kiểm kê / Sổ kho)
        ["scm-docs"] = ("Chứng từ kho", "KHO"), // KHO-4.3 (D-185 d): một màn tra cứu 6 loại chứng từ kho – tab theo quyền Xem từng loại; quyền = hợp quyền Xem 6 mã
        ["scm-wh-status"] = ("Tổng quan kho (Trưởng kho)", "KHO"), // KHO-3.2 (D-182 i) → KHO-5.5 (D-188 b, n): mục quyền ẩn – tab Tất cả + chỉ số "nghi không cân" của Việc kho hôm nay
        ["scm-label"] = ("Chờ in tem", "KHO"), // KHO-2.3 (D-164 k): lô chưa in tem – in loạt một PDF (Nhân viên kho + Nhân viên kho bảo quản)
        ["scm-today"] = ("Việc kho hôm nay", "KHO"), // KHO-2.2 (D-164 c) → KHO-5.5 (D-188 c): một màn tab theo bước đi của hàng (gộp Kho hôm nay · Kho bảo quản hôm nay · Sơ chế hôm nay)
        ["scm-transfer"] = ("Chuyển kho", "KHO"), // KHO-2.5 (D-164 f, l): phiếu chuyển kho 2 bước (Xuất chuyển → Nhận chuyển), trả nguyên bao kho bảo quản → Kho
        ["scm-kstore"] = ("Kho bảo quản hôm nay", "KHO"), // SCB-2.2 (D-164 d): trang đầu Nhân viên kho bảo quản – Nhận dư · Cấp cho mẻ · Hạn giữ · Cuối ngày
        ["log-plan"] = ("Kế hoạch giao vận", "LOG"), // GV-2 (D-213 b): kế hoạch xe theo tuần, chi tiết ngày × ca; tab Tuyến cố định
        ["log-my-trip"] = ("Chuyến của tôi", "LOG"), // GH-1.2 (D-194 gói 3): tài xế – chuyến theo ca trên điện thoại (Đã đến · Bàn giao · Giao thất bại · Xuất bến)
        ["prod-book"] = ("Sổ sản xuất", "SX"), // SX-1.3 (D-191): tra cứu mẻ · sản lượng · hao hụt suất · lệnh SX (thay tab Sản lượng của Mẻ nấu + màn Hao hụt)
        ["prod-kitchen-today"] = ("Bếp hôm nay", "SCB"), // SCB-2.3 / 2.4b (D-161 e, D-162 g): tổ bếp – nhận hàng cho mẻ · nấu · kết thúc mẻ · giao dư
        ["scm-prep"] = ("Sơ chế hôm nay", "SCB"), // SCB-1.4 (D-161 c): phiếu sơ chế – máy tính bảng khu sơ chế (Kho › Sơ chế hôm nay)
        ["dash-waste"] = ("Hao hụt & nhà cung cấp", "SCB"), // SCB-1.5 (D-161 i): Điều hành › Hao hụt & nhà cung cấp (mockup M6)
        ["log-packaging-type"] = ("Loại hộp / khay", "ACC"), // PKG-FEE (anh duyệt 2026-11-28): danh mục loại hộp / khay + phí thất thoát / cái
        ["log-packaging-norm"] = ("Định mức bao bì", "ACC"), // ACC-6 (D-131 j): Đóng gói & Giao hàng › Định mức bao bì // ACC-5 (D-131 i): Kho › Trả hàng NCC
        ["wf-inbox?type=prod-batch"] = ("Mẻ nấu", "P5"),
        ["wf-inbox?type=scm-lot"] = ("Giữ / thả lô", "P4"),
        ["wf-inbox?type=qc-hold"] = ("Tạm giữ khẩn cấp", "P5"), // QA-1.2 (D-190 – mockup qa-hau-kiem): COO / CEO quyết Thả / Đề xuất hủy lô / mẻ QA tạm giữ khẩn cấp – mục quyền ẩn
        ["qc-record"] = ("Ghi ATTP hôm nay", "QA"), // QA-1.3 (D-190): vận hành tự kiểm – kiểm tra theo ca · nhiệt độ · vệ sinh khay, chỉ khu của vai
        ["qc-review"] = ("Hậu kiểm QA", "QA"), // QA-1.3 (D-190): trang đầu QA – hậu kiểm 8 loại, sự cố & tạm giữ khẩn cấp
        ["qc-book"] = ("Sổ ATTP", "QA"), // QA-1.4 (D-190): tra cứu 6 tab (thay Kiểm tra hàng nhập + tab Sổ của 3 màn ghi)
        // UI-6.49 (6) (D-127 e): xếp xe có điều kiện khi chuyến chưa đủ thực đơn (DeliveryRoute/Load + OverrideReason).
        ["wf-inbox?type=log-load-short"] = ("Xếp xe chưa đủ hàng", "P6"),
        ["wf-inbox?type=log-plan"] = ("Kế hoạch giao vận", "P6"), // GV-2.3 (D-213 b)
        // HR-ACC-1.6 (D-82 f–h): cấp / đổi nhóm / mở lại tài khoản – người duyệt FIN-IT.
        ["wf-inbox?type=adm-user"] = ("Tài khoản", "P0"),
        // RETAIL-1 (D-135): nhóm Bán lẻ.
        ["sal-retail-order"] = ("Đơn khách lẻ", "RETAIL"),
        ["sal-retail-product"] = ("Sản phẩm bán lẻ", "RETAIL"),
        ["sal-portal-content"] = ("Nội dung trang khách", "RETAIL"), // PORTAL-CONTENT-1 (2026-12-08)
        ["sal-portal-article"] = ("Bài viết trang khách", "RETAIL"), // PORTAL-BV-1 (D-234): tab Bài viết của Nội dung trang khách – mục quyền riêng
        ["wf-inbox?type=sal-portal-article"] = ("Bài viết trang khách", "RETAIL"), // PORTAL-BV-1 (D-234 c)
        // AI-6 (D-133): Trợ lý AI + Tri thức.
        ["ai-agents"] = ("Vận hành trợ lý", "AI"), // AI-21 (D-138 a)
        ["ai-agent-log"] = ("Nhật ký trợ lý", "AI"),
        ["ai-flow"] = ("Luồng liên phòng", "AI"), // AI-11 (D-133)
        ["ai-schedule"] = ("Lịch chạy", "AI"),
        ["knowledge"] = ("Kho tri thức", "AI"),
        ["user-guide"] = ("Hướng dẫn sử dụng", "AI"), // HDSD-1 (anh 2026-11-29): màn riêng, ngang hàng Kho tri thức
        ["knowledge?folder=10"] = ("10 Ban GĐ", "AI"),
        ["knowledge?folder=20"] = ("20 Kinh doanh & Hợp đồng", "AI"),
        ["knowledge?folder=30"] = ("30 Thực đơn & Công thức", "AI"),
        ["knowledge?folder=40"] = ("40 Kho & Truy xuất", "AI"),
        ["knowledge?folder=45"] = ("45 ATTP", "AI"),
        ["knowledge?folder=50"] = ("50 Sản xuất", "AI"),
        ["knowledge?folder=55"] = ("55 Giao vận", "AI"),
        ["knowledge?folder=60"] = ("60 Kế toán", "AI"),
        ["knowledge?folder=70"] = ("70 Nhân sự", "AI"),
        ["knowledge?folder=80"] = ("80 Đào tạo", "AI"),
        ["knowledge?folder=95"] = ("95 Nguồn BOT", "AI"),
        ["knowledge?folder=96"] = ("96 Nhật ký", "AI"),
        ["knowledge?folder=97"] = ("97 Tương tác", "AI"),
        ["knowledge?folder=98"] = ("98 Công việc", "AI"),
        ["knowledge?folder=99"] = ("99 Mẫu", "AI"),
        ["knowledge?folder=bod"] = ("BOD Bảo mật", "AI"),
        ["knowledge?folder=05"] = ("05 Công văn đến / đi", "AI"), // AI-22.1 (D-141)
        ["knowledge?folder=15"] = ("15 Họp & giao ban", "AI"),
        ["knowledge?folder=20-hd"] = ("20 › Hợp đồng khách hàng", "AI"),
        ["knowledge?folder=40-hd"] = ("40 › Hợp đồng nhà cung cấp", "AI"),
        ["knowledge?folder=60-ct"] = ("60 › Chứng từ gốc", "AI"),
        ["knowledge?folder=70-hs"] = ("70 › Hồ sơ cá nhân", "AI"),
        ["knowledge?folder=80-hdsd"] = ("80 › Hướng dẫn sử dụng", "AI"),
    };

    /// <summary>Đổi tên MENU-5 (mục duyệt rõ cấp): link → (tên seed cũ – có thể nhiều biến thể, tên mới). Chỉ đổi khi DB đang mang tên cũ.</summary>
    public static readonly IReadOnlyDictionary<string, (string[] Old, string New)> Menu5Renames = new Dictionary<string, (string[], string)>
    {
        // AI-28.9b (D-215 a, b): Trung tâm Agent → Vận hành trợ lý; Dùng Trợ lý AI → Trợ lý (mục đơn trên Phê duyệt); tên tab theo D-215 g.
        ["ai-agents"] = (["Trung tâm Agent", "Trung tâm agent"], "Vận hành trợ lý"),
        ["ai-bot-tro-ly"] = (["Dùng Trợ lý AI", "Dùng bot Trợ lý", "Bot Trợ lý"], "Trợ lý"),
        ["ai-agent-log"] = (["Nhật ký agent"], "Nhật ký trợ lý"),
        ["ai-cost"] = (["Sử dụng & chi phí", "Chi phí AI"], "Chi phí & hạn mức"),
        ["ai-tasks"] = (["Giao việc", "Việc agent theo dõi"], "Giao xử lý câu hỏi trợ lý"),
        ["wf-inbox?type=crm-order"] = (["Đơn đặt suất", "Đơn đặt suất ăn"], "Đơn đặt suất (sửa sau chốt)"),
        // KHO-5.5 (D-188 b, m): Quản lý Kho 6 → 3 mục – đổi tên khi admin chưa đổi (tên cũ khớp).
        ["scm-today"] = (["Kho hôm nay"], "Việc kho hôm nay"),
        ["scm-wh-status"] = (["Tình trạng kho"], "Tổng quan kho (Trưởng kho)"),
        ["wf-inbox?type=scm-pr-l1"] = (["Đề nghị mua hàng (cấp 1 – Trưởng bộ phận Mua hàng)", "Đề nghị mua hàng (cấp 1 - Trưởng bộ phận Mua hàng)"], "Đề nghị mua – cấp 1"),
        ["wf-inbox?type=scm-pr-l2"] = (["Đề nghị mua hàng (cấp 2 – Giám đốc vận hành)", "Đề nghị mua hàng (cấp 2 - Giám đốc vận hành)"], "Đề nghị mua – cấp 2"),
        ["wf-inbox?type=scm-po-director"] = (["Đơn mua hàng (Giám đốc)"], "Đơn mua hàng ≥ 50 triệu"),
        ["wf-inbox?type=scm-stockcount"] = (["Phiếu kiểm kê"], "Phiếu kiểm kê – cấp 1"),
        ["wf-inbox?type=scm-stockcount-l2"] = (["Phiếu kiểm kê (cấp 2 – Kế toán)", "Phiếu kiểm kê (cấp 2 - Kế toán)"], "Phiếu kiểm kê – cấp 2"),
        // DKT-1.5 (D-169 j): số gợi ý tự tạo + gửi khách ở Đăng ký suất tuần → màn Dự báo chỉ còn xem độ chính xác.
        ["crm-forecast"] = (["Dự báo suất ăn"], "Độ chính xác dự báo"),
    };

    /// <summary>
    /// MENU-5: ẩn (IsActive = 0) – <c>crm-contact</c> (bảng con, nhập ở Khách hàng 360 – quyền API theo màn cha), mục duyệt không loại duyệt nào dùng:
    /// <c>scm-pr</c> cũ (D-52 a) và <c>crm-price-policy</c> (MENU-5.3: không có IApprovalHandler / action Duyệt nào dùng – ghi PROGRESS).
    /// </summary>
    /// <remarks>UI-6.4 (D-83): "#/wf-inbox?type=crm-price-policy" mở lại – nay là quyền duyệt Phụ lục điều chỉnh giá (PriceAdjustmentApprovalHandler).</remarks>
    public static readonly string[] Menu5HiddenLinks = ["#/crm-contact", "#/wf-inbox?type=scm-pr", "#/crm-forecast",
        // PM-1 (D-180 d, f): Kế hoạch mua / Đề nghị mua → màn Mua hàng; duyệt đề nghị 2 cấp, duyệt đơn mua (COO / CEO ≥ 50 tr) → Phê duyệt › Phiếu mua.
        "#/scm-requirement", "#/scm-pr", "#/wf-inbox?type=scm-pr-l1", "#/wf-inbox?type=scm-pr-l2", "#/wf-inbox?type=scm-po", "#/wf-inbox?type=scm-po-director"]; // DBX-1.2 (D-175 a): bỏ màn Độ chính xác dự báo – ẩn + thu quyền mọi vai trò (API Forecast theo màn Đăng ký suất tuần – ScreenMap.ParentByClass)

    /// <summary>Mục đang ẩn trên menu = MENU-5 + UI-6.x (<see cref="Ui6HiddenLinks"/> – D-90 / D-83 / D-91). Ma trận quyền vẫn dùng <see cref="Menu5HiddenLinks"/>: ẩn UI-6 KHÔNG thu quyền (giữ dòng + quyền, chỉ IsActive = 0).</summary>
    public static string[] HiddenNow => [.. Menu5HiddenLinks, .. Ui6HiddenLinks];

    /// <summary>MENU-5.2: mở lại mục duyệt "Kiểm tra hàng nhập" (BIZ-3.7 đã ẩn) – nay là quyền Kết luận QC đầu vào.</summary>
    public static readonly string[] Menu5ShownLinks = ["#/wf-inbox?type=crm-price-policy", "#/scm-transfer", "#/qc-inspection", "#/qc-checklist-result", "#/qc-temperature", "#/qc-cleaning", "#/qc-cleaning-result"]; // QA-1.5 (D-190): Kiểm tra hàng nhập lại ẩn – quyền hậu kiểm (Ui6HiddenLinks) // KHO-2.5: Chuyển kho (MENU-4 đã ẩn) mở lại

    // ------------------------------------------------------------------ tập màn
    private static readonly string[] Kpi = ["dash-exec", "kpi-daily", "kpi-monthly"];
    private static readonly HashSet<string> NonBusinessGroups = [MyWorkGroupLink, ApprovalGroupLink, "#/group/10", "#/group/09", "#/group/14", "#/group/13", "#/group/02c"];

    /// <summary>"Toàn bộ màn nghiệp vụ": mục cấp 2 của nhóm Điều hành → Nhân sự, trừ Hộp phê duyệt cũ (#/wf-inbox – giới hạn riêng) và mục đã ẩn.</summary>
    private static string[] Business() => [.. Menu5Groups.Where(g => !NonBusinessGroups.Contains(g.Link)).SelectMany(g => g.Items)
        .Where(i => i is not ("sal-portal-content" or "sal-portal-article")) // PORTAL-BV-1 (D-234 l): chuyển nhóm KHÔNG đổi quyền – chỉ theo RetailRights
        .Where(i => !KnowledgeItem(i)) // MENU-7 (D-212 c): Kho tri thức nay nằm trong nhóm Danh mục & tài liệu – quyền giữ theo KnowledgeFolderRights (không phải màn nghiệp vụ)
        .Where(i => i != "wf-inbox" && i != "sys-catalog" && !i.StartsWith("ai-", StringComparison.Ordinal) && i != "dash-pl" && i != "week-plan-money" /* KHT (D-228 l): chỉ 4 vai xem tiền */ && !Menu5HiddenLinks.Contains("#/" + i) && !CatalogFromAdmin.Contains(i) && i != "kpi-definition")];

    /// <summary>MENU-7: Kho tri thức, Hướng dẫn sử dụng, mục quyền thư mục kho (trước ở nhóm #/group/13 – không phải màn nghiệp vụ).</summary>
    private static bool KnowledgeItem(string i) => i == "knowledge" || i == "user-guide" || i.StartsWith("knowledge?", StringComparison.Ordinal);

    /// <summary>D-134: mục UI-6.40 chuyển từ Quản trị sang "Danh mục hệ thống" – quyền GIỮ như màn quản trị (FIN-IT toàn quyền; không tính là màn nghiệp vụ). Khớp DB đang chạy.</summary>
    private static readonly string[] CatalogFromAdmin = ["adm-orgunit", "adm-company", "adm-admin-unit", "adm-reference"];

    /// <remarks>MENU-6 (D-201 d): nhóm Quản trị nhận thêm mục của nhóm 09 → danh sách màn quản trị cố định (6 mã cũ) để ma trận quyền KHÔNG đổi.</remarks>
    private static readonly string[] AdminCore = ["adm-user", "adm-usergroup", "adm-permission", "adm-objectmenu", "sys-import", "adm-document"];

    private static string[] AdminScreens() => [.. AdminCore, .. CatalogFromAdmin];

    /// <summary>Màn tích hợp / kỹ thuật (D-71, D-78 (6)) – chỉ FIN-IT.</summary>
    private static readonly string[] IntegrationTechScreens = ["adm-audit", "adm-merge-conflict", "kpi-definition", "kpi-refresh", "int-channel", "int-bot", "int-identity", "int-inbound", "int-outbound", "int-log"];

    private static string[] L(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // ------------------------------------------------------------------ ma trận (MENU-5.1)
    /// <summary>Vai trò → màn (link không '#/') → cờ. Màn không có = không quyền. Các phần của cùng màn cộng dồn (OR).</summary>
    /// <remarks>Tính lười: các trường static nằm ở nhiều file partial – không phụ thuộc thứ tự khởi tạo.</remarks>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, Right>> ScreenMatrix => _screenMatrix ??= BuildMatrix(role2: true);
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, Right>>? _screenMatrix;

    /// <summary>
    /// ROLE-2 (D-202 b, ⑫): ma trận NỀN (trước biến đổi 20 vai) – vai soi quyền Xem của 13 agent (<see cref="AgentScreens"/>) để quyền đọc agent KHÔNG đổi khi nhóm người
    /// gộp / tách; nhóm ngừng (LEGACY) giữ đúng ma trận này.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, Right>> MirrorMatrix => _mirrorMatrix ??= BuildMatrix(role2: false);
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, Right>>? _mirrorMatrix;

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, Right>> BuildMatrix(bool role2)
    {
        var m = StandardRoles.ToDictionary(r => r, _ => new Dictionary<string, Right>());
        void G(string role, Right right, IEnumerable<string> screens)
        {
            foreach (string s in screens)
            {
                m[role][s] = m[role].TryGetValue(s, out var cur) ? cur.Or(right) : right;
            }
        }
        string[] business = Business();
        var ix = PrintR;

        // Ban điều hành – chỉ xem; CS-E21-2: xem Phản ánh khách hàng để Ghi giảm trừ vào đối soát (Kế toán đã có Sửa Đối soát) (D-79 c). Mọi nhóm xem "Việc của tôi".
        G("CEO", ViewR, business);
        G("CEO", ix, [.. Kpi, "crm-billing", "cost-meal"]);
        // RPT-1.1 (D-140 a): Kết quả kinh doanh (số tài chính) – chỉ CEO, COO, FIN-IT, FIN-ACC: Xem + In + Xuất.
        foreach (string role in new[] { "CEO", "COO", "FIN-IT", "FIN-ACC" })
        {
            G(role, ix, ["dash-pl"]);
        }
        // RPT-1.2 (D-140 d): Kế toán nhập sổ AMIS (Nhập) + sửa bảng quy tắc phân loại (Sửa).
        G("FIN-ACC", new Right(true, false, true, false, true, true, true), ["dash-pl"]);
        G("CEO", ViewR, ["adm-company", "adm-orgunit", "adm-employee", "int-outbound", "wf-inbox"]);
        G("CEO-PMO", ViewR, business);
        G("CEO-PMO", ix, Kpi);
        G("CEO-PMO", ViewR, ["adm-orgunit", "wf-inbox"]);
        G("COO", ViewR, business);
        G("COO", ix, Kpi);
        G("COO", ViewR, ["int-outbound", "wf-inbox", "sys-import"]); // sys-import: NAP-1.6 (D-223) người duyệt mở màn để xem dữ liệu rồi duyệt; tải tệp lên vẫn chỉ FIN-IT

        G("OPS-PLAN", OwnR, L("menu-dish-cat menu-dish menu-menu menu-assignment menu-change-request prod-line prod-workstation"));
        G("OPS-PLAN", ViewR, ["menu-recipe"]); // FIX-E2E-1.7 (D-163 i a): công thức do bếp trưởng lập – kế hoạch xem + dùng
        G("OPS-PLAN", EditR, L("prod-plan prod-order cost-standard scm-ingredient"));
        G("OPS-PLAN", ViewR, L("crm-customer crm-location crm-price-policy crm-order crm-order-week prod-batch prod-output prod-waste scm-purchase scm-inv-balance scm-lot"));
        G("OPS-PLAN", ix, L("cost-actual cost-meal"));
        G("OPS-PLAN", ViewR, [.. L("qc-inspection qc-checklist-result qc-temperature qc-cleaning qc-cleaning-result qc-supplier-issue qc-checklist"), .. Kpi]);

        G("OPS-SCM", OwnR, L("scm-supplier scm-supplier-material scm-ingredient scm-ingredient-cat scm-uom scm-uom-conversion"));
        G("OPS-SCM", EditR.Or(ix), ["scm-purchase"]); // PM-1 (D-180): lập phiếu mua, gửi NCC, ghi đã gửi, Excel
        G("OPS-SCM", ViewR.Or(ix), ["scm-po"]); // PM-1 (D-180 f, h): Đơn mua chỉ tra cứu – đơn sinh từ phiếu đã duyệt
        G("OPS-SCM", ViewR, L("scm-gr scm-inv-balance scm-lot scm-inv-txn scm-issue scm-warehouse qc-supplier-issue qc-inspection prod-plan menu-recipe menu-menu"));
        G("OPS-SCM", ViewR, ["menu-dish"]); // CT-1.3 (D-181 a): xem công thức ở chi tiết món tab Công thức (màn Công thức chế biến bỏ khỏi menu) – OPS-SCM-HEAD kế thừa
        G("OPS-SCM", ViewR.Or(ix), ["scm-inv-balance"]); // SCB-1.4b (D-162 j): Mua hàng xuất Excel Dưới tồn tối thiểu để lên đề nghị mua bổ sung

        G("OPS-WH", OwnR, L("scm-warehouse scm-zone scm-location scm-inv-policy"));
        G("OPS-WH", EditR.Or(ix), L("scm-gr scm-issue scm-reservation scm-inv-txn scm-stockcount"));
        G("OPS-WH", ViewR.Or(ix), ["scm-lot"]); // PKG-FEE (anh chốt 2026-11-28): nhân viên kho Xem + Xuất màn Lô hàng & hạn dùng – giữ / thả lô vẫn là QA
        // ACC-5 (D-131 i): Nhân viên kho lập + ghi sổ phiếu trả NCC (Thêm + Sửa, In + Xuất); Mua hàng xác nhận NCC (Xem + Sửa).
        G("OPS-WH", EditR.Or(ix), ["scm-supplier-return"]);
        // ACC-6 (D-131 j): Định mức bao bì – Kế hoạch sửa + gửi duyệt (như công thức); Bếp, Kho, Mua hàng, Giao vận xem; Kế toán Xem (IX).
        G("OPS-PLAN", EditR, ["log-packaging-norm"]);
        G("OPS-WH", ViewR, ["log-packaging-norm"]);
        G("OPS-SCM", ViewR, ["log-packaging-norm"]);
        G("OPS-SCM", new Right(true, false, true, false, false, false, false), ["scm-supplier-return"]);
        // SCB-1.4 (D-161 c): Sơ chế hôm nay – nhân viên kho + bếp cân sau / nhập kho (Thêm + Sửa); Mua hàng, QA xem.
        G("OPS-WH", ViewR, ["scm-prep"]); // KHO-3.2 (D-182 d): Kho chỉ xem Sơ chế hôm nay – nhập kho + in tem ở Kho hôm nay (trước: Sửa + In)
        G("OPS-SCM", ViewR, ["scm-prep"]);
        // SCB-1.5 (D-161 i): Hao hụt & NCC – Mua hàng / Trưởng Mua hàng / Kế toán / CEO xem + Excel (đàm phán NCC); kho, bếp, QA, kế hoạch xem.
        G("OPS-SCM", ix.Or(new Right(true, true, false, false, false, false, false)), ["dash-waste"]); // SCB-4.2: + Thêm = đề xuất chuẩn hao hụt (lãnh đạo duyệt)
        G("OPS-WH", ViewR, ["dash-waste"]);
        G("OPS-KIT", ViewR, ["dash-waste"]);
        G("QA", ViewR, ["dash-waste"]);
        G("OPS-PLAN", ViewR, ["dash-waste"]);
        G("FIN-ACC", ix, ["dash-waste"]);
        G("CEO", ix, ["dash-waste"]);
        G("OPS-WH", ViewR, L("scm-po scm-supplier scm-ingredient scm-inv-balance scm-consumption-var prod-plan prod-order"));
        // KHO-2.1 (D-164 b, d): OPS-KSTORE – Nhân viên kho bảo quản (kho tại bếp): tồn + lô xem / xuất, kiểm kê kho bảo quản (Thêm + Sửa), Hao hụt xem.
        // Màn "Kho bảo quản hôm nay" (nhận dư, cấp cho mẻ, hạn giữ, đề xuất hủy) thêm ở SCB-2.2; Chuyển kho ở KHO-2.5. Không nằm trong quyền Trưởng mua hàng & kho cộng dồn.
        G("OPS-KSTORE", ViewR.Or(ix), L("scm-inv-balance scm-lot scm-inv-txn"));
        G("OPS-KSTORE", EditR.Or(ix), ["scm-stockcount"]);
        G("OPS-KSTORE", ViewR, L("scm-ingredient prod-plan prod-order prod-batch dash-waste"));
        // KHO-2.2 (D-164 c): Kho hôm nay – Nhân viên kho (trang đầu; thao tác kiểm quyền theo từng màn nghiệp vụ); Trưởng mua hàng & kho nhận qua vòng gộp dưới.
        // KHO-3.2 (D-182 d): Kho hôm nay là nơi giao sơ chế / nhập kho sau sơ chế / in tem → Nhân viên kho Xem + Sửa + In.
        G("OPS-WH", EditR.Or(new Right(true, false, false, false, true, false, false)), ["scm-today"]);
        // KHO-3.2 (D-182 f): Hủy hàng – Nhân viên kho + Nhân viên kho bảo quản đề xuất / xác nhận; duyệt vẫn ở Phê duyệt (COO). Tình trạng kho – Trưởng mua hàng & kho (COO xem qua toàn bộ màn nghiệp vụ).
        G("OPS-WH", EditR, ["scm-disposal"]);
        G("OPS-KSTORE", EditR, ["scm-disposal"]);
        G("OPS-SCM-HEAD", ViewR, ["scm-wh-status"]);
        // KHO-2.3 (D-164 k): Chờ in tem dùng chung 2 vai trò – Xem + In.
        G("OPS-WH", new Right(true, false, false, false, true, false, false), ["scm-label"]);
        G("OPS-KSTORE", new Right(true, false, false, false, true, false, false), ["scm-label"]);
        // SCB-2.2 (D-164 d): Kho bảo quản hôm nay – Nhân viên kho bảo quản Xem + Sửa (nhận dư, cấp cho mẻ); bếp xem (hàng dư đang giữ); Trưởng mua hàng & kho xem.
        G("OPS-KSTORE", EditR, ["scm-kstore"]);
        G("OPS-KIT", ViewR, ["scm-kstore"]);
        // KHO-2.5 (D-164 f, l): Chuyển kho – nhân viên của kho đi soạn + Xuất chuyển, nhân viên kho đến Nhận chuyển (Thêm + Sửa); Trưởng mua hàng & kho nhận qua vòng gộp OPS-WH.
        G("OPS-WH", EditR.Or(ix), ["scm-transfer"]);
        G("OPS-KSTORE", EditR, ["scm-transfer"]);
        // XK-1 (D-195 h): Nhân viên kho bảo quản lập / ghi sổ phiếu xuất (Bổ sung cho bếp từ kho bảo quản, Khác) – Thêm + Sửa + In phiếu xuất.
        G("OPS-KSTORE", EditR.Or(ix), ["scm-issue"]);

        foreach (string src in new[] { "OPS-SCM", "OPS-WH" })
        {
            foreach (var kv in m[src])
            {
                G("OPS-SCM-HEAD", kv.Value, [kv.Key]);
            }
        }
        G("OPS-SCM-HEAD", ViewR, Kpi);
        G("OPS-SCM-HEAD", ViewR, ["scm-kstore"]); // SCB-2.2: xem Kho bảo quản hôm nay (không cộng quyền Sửa của OPS-KSTORE)

        G("OPS-KIT", ViewR, ["log-packaging-norm"]); // ACC-6
        G("OPS-KIT", EditR.Or(new Right(true, false, false, false, true, false, false)), ["scm-prep"]); // SCB-1.4: bếp cân sau sơ chế (KHO-3: FULL – nhập kho do Kho ở Kho hôm nay, máy chủ chặn)
        G("OPS-KIT", EditR, L("prod-batch prod-waste log-packing-order log-packing-result qc-checklist-result qc-temperature qc-cleaning qc-cleaning-result log-return-inspection"));
        G("OPS-KIT", EditR, ["prod-kitchen-today"]); // SCB-2.3: Bếp hôm nay – bếp cân nhận hàng, khai dư cuối mẻ
        G("OPS-KIT", EditR, ["menu-recipe"]); // FIX-E2E-1.7 (D-163 i a): bếp trưởng lập / sửa công thức, gửi duyệt – COO duyệt
        G("OPS-KIT", ViewR, L("prod-plan prod-order prod-output prod-line prod-workstation menu-dish menu-menu scm-issue scm-inv-balance qc-checklist hr-shift hr-shift-assign hr-attendance hr-leave hr-swap"));

        G("OPS-LOG", OwnR, ["log-vehicle"]);
        // PKG-FEE: Loại hộp / khay – Giao vận quản lý danh mục; Kế toán sửa phí; điểm phát / bếp / KD xem.
        G("OPS-LOG", EditR, ["log-packaging-type"]);
        G("OPS-POS", ViewR, ["log-packaging-type"]);
        G("OPS-KIT", ViewR, ["log-packaging-type"]);
        G("OPS-LOG", ViewR, ["log-packaging-norm"]); // ACC-6
        G("OPS-LOG", EditR, L("log-delivery-order log-route log-loading log-execution log-pod log-container-return"));
        G("OPS-LOG", EditR, ["log-plan"]); // GV-2 (D-213 b): lập, gửi duyệt, công bố kế hoạch giao vận
        // UI-6.16 / UI-6.44 (D-125 a): mục Điểm giao ẩn → OPS-LOG được Xem ở màn cha Khách hàng (không mất lối vào điểm giao).
        G("OPS-LOG", ViewR, L("log-packing-order log-packing-result log-gps log-packaging-ledger crm-customer crm-location crm-order prod-plan"));
        G("OPS-LOG", EditR, L("qc-temperature qc-checklist-result")); // QA-1.5 (D-190 b): giao hàng ghi ATTP khu mình (Ghi ATTP hôm nay)
        G("OPS-WH", EditR, L("qc-temperature qc-checklist-result")); // QA-1.5 (D-190 b): kho ghi ATTP khu mình

        G("OPS-POS", EditR, L("crm-reconciliation log-pod log-container-return log-complaint"));
        // GH-2.3 (D-198 f): OPS-DRV – Tài xế: chỉ Chuyến của tôi (Xem + Sửa: xuất bến, đến điểm, bàn giao, giao thất bại – máy chủ chặn chuyến không phải của mình);
        // Việc của tôi + Hướng dẫn qua vòng mọi nhóm chuẩn. Không quyền điều phối (Giao hàng hôm nay).
        G("OPS-DRV", EditR, ["log-my-trip"]);
        // GH-2.3 (D-198 o): Kế toán "Ghi thất thoát" ở tab Khay hộp (mockup 6.6) = Thêm sổ bao bì.
        // MENU-6.4 (D-201, anh duyệt 18/12/2026): bỏ Xem Sổ giao hàng của OPS-KIT – tab Chia suất đã sang Sổ sản xuất (quyền Chia suất & đóng gói); mockup gom-menu không có mục này cho Bếp.
        G("FIN-ACC", new Right(true, true, false, false, false, false, false), ["log-packaging-ledger"]);
        G("OPS-POS", ViewR, L("crm-customer crm-location crm-order crm-order-week menu-menu log-execution log-packaging-ledger"));

        G("OPS-MNT", EditR, L("prod-line prod-workstation"));
        G("OPS-MNT", EditR, ["qc-temperature"]); // FIX-E2E-1.7 (D-163 i b): bảo trì ghi nhiệt độ thiết bị, xem khu chưa đo; báo hỏng thiết bị = trạng thái vị trí / thiết bị (prod-workstation)
        G("OPS-MNT", ViewR, ["prod-batch"]);

        string[] salesView = L("crm-reconciliation menu-dish menu-menu menu-assignment log-complaint log-delivery-order log-execution log-pod log-packaging-ledger log-packaging-type");
        // DKT-1.5 (D-169 j): bỏ Dự báo khỏi NV kinh doanh – số gợi ý tự tạo, KD làm ở Đăng ký suất tuần (tab Khách hàng 360 vẫn đọc dự báo bằng quyền Khách hàng – PermissionFilter.ReadAlsoScreens).
        G("SAL-SALES", EditR, L("crm-customer crm-location crm-price-policy crm-contract crm-order crm-order-week menu-change-request"));
        // KD-1.8 (D-165 n): menu NV kinh doanh ~10 mục – Việc của tôi · Đơn hàng theo ngày · Đăng ký suất tuần · Khách hàng · Phản ánh · Hợp đồng · Dự báo · Đối soát ·
        // Bảng kê · Thực đơn tuần · Hướng dẫn (+ Kho tri thức chung mọi nhóm). Bỏ Món ăn, Giao hàng, Khay hộp, Loại hộp, Bán lẻ (tab Khách hàng 360 đọc bằng quyền Khách hàng – PermissionFilter.ReadAlsoScreens).
        G("SAL-SALES", ViewR, L("crm-reconciliation menu-menu menu-assignment"));
        G("SAL-SALES", ViewR, ["log-plan"]); // GV-2 (D-213 b): Kinh doanh xem xe nào chở điểm nào
        // D-165 j: KD ghi phản ánh từ bảng nhanh của khách (Xem + Thêm; xử lý / đóng vẫn là CSKH / QA).
        G("SAL-SALES", new Right(true, true, false, false, false, false, false), ["log-complaint"]);
        // KD-Q-EXPORT (anh chốt 2026-12-09): KD tải phiếu Đăng ký suất tuần gửi khách.
        G("SAL-SALES", new Right(true, false, false, false, false, true, false), ["crm-order-week"]);
        G("SAL-SALES", ix, ["crm-billing"]);

        foreach (string role in new[] { "SAL-CON", "SAL-HEAD" })
        {
            G(role, OwnR.Or(ix), L("crm-customer crm-location crm-price-policy crm-contract crm-order crm-order-week"));
            G(role, EditR, ["menu-change-request"]);
            G(role, ViewR, ["crm-reconciliation"]); // FIX-E2E-1.7 (GAP-MAP-02 anh chốt 07/12): đối soát – điểm phát + kế toán sửa, KD xem
            G(role, ViewR, salesView);
            G(role, ix, ["crm-billing"]);
        }
        // SAL-HEAD = SAL-CON + tạo đơn bù (MENU-5.2: Thêm Phản ánh + Thêm Đơn đặt suất) + xem giá vốn, giá thành chuẩn, chỉ số.
        G("SAL-HEAD", EditR, ["log-complaint"]);
        G("SAL-HEAD", ViewR, ["log-plan"]); // GV-2 (D-213 b)
        G("SAL-HEAD", ViewR, [.. L("cost-meal cost-standard"), .. Kpi]); // DBX-1.2 (D-175 a): bỏ Độ chính xác dự báo (DKT-1.5) – số lệch xem ở hồ sơ khách / Bảng điều hành

        G("SAL-CS", EditR, L("log-complaint menu-change-request"));
        G("SAL-CS", ViewR, L("crm-customer crm-location crm-order menu-menu menu-dish log-execution log-pod crm-reconciliation"));

        G("FIN-ACC", ix, [.. L("crm-customer crm-contract crm-price-policy crm-order crm-reconciliation crm-billing scm-po scm-gr scm-issue scm-transfer scm-inv-balance scm-inv-txn scm-lot scm-stockcount scm-consumption-var cost-standard cost-actual cost-meal prod-waste log-packaging-ledger log-pod hr-attendance scm-supplier-return log-packaging-norm"), "kpi-daily", "kpi-monthly"]);
        G("FIN-ACC", ViewR, ["dash-exec"]); // VCT-1 (D-194 gói 5): Kế toán xem Bảng điều hành, không Xuất – trang đầu = Việc của tôi (Xuất Bảng điều hành = Ban điều hành)
        G("FIN-ACC", new Right(true, false, true, false, false, true, false), ["log-packaging-type"]); // PKG-FEE: Kế toán sửa phí thất thoát / cái (không thêm / xóa loại)
        G("FIN-ACC", ViewR, L("scm-supplier scm-supplier-material"));
        G("FIN-ACC", ViewR, L("prod-plan prod-order prod-batch prod-output log-complaint")); // KTS-1 (D-194 gói 7, ACC-E23-1): Kế toán xem giá thành thực tế theo kế hoạch / lệnh SX (tab Chênh lệch & giá thành) – chỉ xem UF2-Y (ACC2-E23-1): + Mẻ nấu / Sản lượng (giá thành từng mẻ, chỉ xem) → Sổ sản xuất tự cấp (SX-1.4)
        // UI-6.8 (D-86, anh duyệt 2026-11-24): Kế toán chốt đối soát còn lại (dòng khớp tự chốt 24 giờ) → Thêm + Sửa màn Đối soát.
        G("FIN-ACC", EditR, L("crm-reconciliation"));

        // ACC-1 (D-131 b): FIN-ACC Q (IX) cả 5 mục Kế toán; SAL-HEAD Q (IX) Bảng kê; CEO / COO Xem (IX); FIN-IT Xem Khớp mã (qua "toàn bộ màn nghiệp vụ").
        string[] acc = L("acc-voucher crm-billing acc-amis-code acc-amis-recon acc-period");
        G("FIN-ACC", OwnR.Or(ix), acc);
        G("SAL-HEAD", OwnR.Or(ix), ["crm-billing"]);
        G("CEO", ix, acc);
        G("COO", ix, acc);

        G("FIN-HR", OwnR, L("hr-shift adm-position"));
        G("FIN-HR", EditR.Or(ix), L("adm-employee hr-shift-assign hr-attendance hr-leave hr-swap"));
        G("FIN-HR", ViewR, L("adm-orgunit int-identity"));

        // FIN-IT: Q (IX) toàn bộ Quản trị + Job tự động + nhật ký truy cập; màn tích hợp / kỹ thuật giữ quyền D-71 / D-78 (6); xem mọi màn nghiệp vụ.
        G("FIN-IT", OwnR.Or(ix), [.. AdminScreens(), "adm-job", "adm-access-log"]);
        G("FIN-IT", TechAdminR, IntegrationTechScreens);
        G("FIN-IT", ViewR, [.. business, "wf-inbox"]);

        G("QA", OwnR, L("qc-checklist qc-supplier-issue"));
        G("QA", EditR.Or(ix), L("qc-inspection qc-checklist-result qc-temperature qc-cleaning qc-cleaning-result log-return-inspection log-complaint"));
        G("QA", EditR.Or(ix), ["qc-review"]); // QA-1.2 (D-190): Hậu kiểm QA – Đạt / Không đạt / tạm giữ khẩn cấp
        G("QA", ViewR, [.. L("scm-supplier scm-ingredient scm-gr scm-prep scm-lot scm-inv-balance prod-batch prod-output prod-plan menu-dish menu-recipe menu-menu log-delivery-order log-execution"), .. Kpi]);
        G("QA", ViewR, ["scm-supplier-return"]); // KHO-4 (D-185, mockup bản 6): QA xem tab Trả NCC của Chứng từ kho (hàng Không đạt trả NCC) – chỉ Xem

        // RETAIL-1 (D-135, PROPOSED – BA/PO CONFIRM): quyền Bán lẻ đúng như DB/seed/ObjectMenu_retail_seed.sql (cờ A Ad E D P X I).
        foreach (var (role, link, flags) in RetailRights.Concat(MenuSetRights).Concat(WeekPlanRights))
        {
            G(role, new Right(flags[0] == '1', flags[1] == '1', flags[2] == '1', flags[3] == '1', flags[4] == '1', flags[5] == '1', flags[6] == '1'), [link]);
        }
        // AI-6 (D-133) → AI-28.9b (D-215 h): Vận hành trợ lý (Tổng quan, Lịch chạy, Nhật ký, Chi phí & hạn mức) chỉ FIN-IT quản lý; CEO / COO thôi các tab quản lý.
        // Luồng liên phòng (ai-flow) giữ Xem cho CEO / COO: là điều kiện "giao việc toàn công ty" (HOME-1, D-200 g) và là luồng nghiệp vụ, không phải tab quản lý.
        G("FIN-IT", EditR, ["ai-agents", "ai-schedule"]); // AI-11: bật / tắt việc theo lịch = Sửa Lịch chạy
        G("FIN-IT", ViewR, ["ai-agent-log", "ai-flow", "ai-cost"]);
        foreach (string role in new[] { "CEO", "COO" })
        {
            G(role, ViewR, ["ai-flow"]);
        }
        // AI-25.7 (D-151 a): đổi ngân sách AI (mở lại chat AI khi hết ngân sách) = Sửa mục ai-cost – CEO + FIN-IT. AI-28.9b (D-215 h): CEO giữ ai-cost (mở qua link, không lên menu), COO thôi.
        foreach (string role in new[] { "CEO", "FIN-IT" })
        {
            G(role, EditR, ["ai-cost"]);
        }
        // AI-28.8 (D-215 h): Báo cáo sử dụng trợ lý – mặc định CHỈ CEO (CEO cấp thêm trên ma trận quyền).
        G("CEO", ViewR, ["ai-bao-cao-ngay"]);
        // AI-29 (D-216 b): Trợ lý phân tích tệp – mặc định CEO, COO (CEO cấp thêm trên ma trận quyền). Chỉ đọc → chỉ Xem.
        foreach (string role in new[] { "CEO", "COO" })
        {
            G(role, ViewR, ["ai-phan-tich-tep"]);
        }
        // AI-25.4 (D-143): người nhận bản tin mặc định (Xem mục bản tin) – Ban GĐ: sáng + chiều; kho: Nhân viên kho + TP Vận hành; bếp: Trưởng bếp / trưởng ca; KD: Kinh doanh.
        foreach (string role in new[] { "CEO", "CEO-PMO", "COO" })
        {
            G(role, ViewR, ["ai-ban-tin-sang", "ai-ban-tin-chieu"]);
        }
        G("OPS-WH", ViewR, ["ai-ban-tin-kho"]);
        G("OPS-PLAN", ViewR, ["ai-ban-tin-kho"]);
        G("OPS-KIT", ViewR, ["ai-ban-tin-bep"]);
        G("SAL-SALES", ViewR, ["ai-ban-tin-kd"]);
        G("SAL-HEAD", ViewR, ["ai-ban-tin-kd"]);
        // AI-23.1 (D-142, D-133 i): Dùng bot Trợ lý – mặc định Ban GĐ + trưởng bộ phận.
        foreach (string role in new[] { "CEO", "CEO-PMO", "COO", "FIN-IT", "SAL-HEAD", "OPS-SCM-HEAD", "OPS-PLAN", "OPS-KIT", "OPS-LOG", "QA", "FIN-ACC", "FIN-HR" })
        {
            G(role, ViewR, ["ai-bot-tro-ly"]);
        }
        // AI-12 (D-133): Việc agent theo dõi (thư mục 98) – Ban GĐ + người xác nhận lệnh agent xem và đánh dấu Xong / giao lại (thấy việc theo quyền thư mục kho).
        foreach (string role in new[] { "CEO", "COO", "FIN-IT", "OPS-WH", "OPS-KIT", "QA", "OPS-SCM", "OPS-SCM-HEAD", "SAL-HEAD", "OPS-LOG", "FIN-HR" })
        {
            G(role, EditR, ["ai-tasks"]);
        }
        // AI-6: Kho tri thức – mọi nhóm nội bộ xem màn + 80 Đào tạo + 99 Mẫu; thư mục theo bộ phận (§7.4), chủ thư mục Sửa; Ban GĐ xem mọi thư mục (kể cả BOD).
        static string K(string folder) => "knowledge?folder=" + folder;
        foreach (string role in StandardRoles)
        {
            G(role, ViewR, ["knowledge", "user-guide", K("80"), K("99"), K("70"), K("80-hdsd")]); // AI-22.1: HDSD + Đào tạo + Nội quy – mọi nhóm nội bộ; HDSD-1: màn Hướng dẫn sử dụng
        }
        foreach (string role in new[] { "CEO", "CEO-PMO", "COO" })
        {
            G(role, ViewR, [.. new[] { "10", "20", "30", "40", "45", "50", "55", "60", "70", "95", "96", "97", "98", "bod", "05", "15", "20-hd", "40-hd", "60-ct" }.Select(K)]); // AI-22.1: không gồm 70-hs (chỉ CEO – dòng riêng)
        }
        foreach (var (folder, viewers, owners) in KnowledgeFolderRights)
        {
            foreach (string role in viewers)
            {
                G(role, ViewR, [K(folder)]);
            }
            foreach (string role in owners)
            {
                G(role, EditR, [K(folder)]);
            }
        }
        // AI-22.2 (D-141, §7.9 luật 1): vùng tài liệu gốc – người xem được tải file gốc (In + Xuất), người sửa được chuyển Lưu trữ (Xóa).
        foreach (string role in m.Keys.ToList())
        {
            foreach (string area in new[] { "05", "15", "20-hd", "40-hd", "60-ct", "70-hs" })
            {
                if (m[role].TryGetValue(K(area), out var cur) && cur.A)
                {
                    G(role, cur.E ? new Right(true, false, false, true, true, true, false) : PrintR, [K(area)]);
                }
            }
        }
        foreach (string role in StandardRoles)
        {
            G(role, ViewR, ["hr-my", "home", "wf-task"]); // HOME-1 (D-200 a, g): mọi nhóm Xem Trang chủ + việc của mình ở Giao việc
        }
        // HOME-1 (D-200 g – anh duyệt phương án A 18/12): Thêm "Giao việc" = điều kiện cần; phạm vi do máy chủ tính theo trưởng đơn vị (OrganizationUnit.ManagerId) + đơn vị con;
        // toàn công ty = Thêm wf-task + Xem ai-flow. ROLE-2 (D-202 o): CEO, CEO-PMO, COO + 7 trưởng (ma trận nền giữ danh sách HOME-1 cũ – chỉ vai soi agent).
        if (role2)
        {
            ApplyRole2(m, G);
        }
        foreach (string role in role2 ? WorkTaskAssigners : WorkTaskAssignersBase)
        {
            G(role, new Right(true, true, false, false, false, false, false), ["wf-task"]);
        }

        // Quyền duyệt – D-79 (d). "Tất cả yêu cầu duyệt": CEO / CEO-PMO / COO chỉ Xem (không làm người có nó duyệt được mọi loại).
        foreach (var (screen, roles) in Approvers5)
        {
            foreach (string role in roles)
            {
                G(role, ApproveR, ["wf-inbox?type=" + screen]);
            }
        }
        foreach (string role in new[] { "CEO", "CEO-PMO", "COO" })
        {
            G(role, ViewR, ["wf-inbox?type=wf-inbox"]);
        }
        // UI-6.29 (D-110): Kho 12 → 5 mục – màn cha nhận hợp quyền các mục gộp (vd OPS-WH Tồn kho = Định mức Q + Sổ kho / Lô S(IX)); mục ẩn giữ dòng quyền.
        foreach (var (child, parent) in KhoMerged)
        {
            foreach (var role in m.Values.Where(r => r.ContainsKey(child)).ToList())
            {
                role[parent] = role.TryGetValue(parent, out var cur) ? cur.Or(role[child]) : role[child];
            }
        }
        // KHO-5.5 (D-188 b, d): Việc kho hôm nay hiện khi có Xem ≥ 1 trong 3 mã việc kho (Sơ chế · Kho bảo quản · Tổng quan kho) – cộng quyền Xem, giữ quyền riêng.
        foreach (var role in m.Values)
        {
            if (KhoWorkTabs.Any(k => role.TryGetValue(k, out var r) && r.A))
            {
                var view = new Right(true, false, false, false, false, false, false);
                role["scm-today"] = role.TryGetValue("scm-today", out var cur) ? cur.Or(view) : view;
            }
        }
        // KHO-4.3 (D-185 e): Chứng từ kho hiện khi có Xem ≥ 1 trong 6 mã chứng từ kho – chỉ Xem / In / Xuất (thao tác theo quyền từng loại).
        foreach (var role in m.Values)
        {
            var kids = KhoDocTabs.Where(role.ContainsKey).Select(k => role[k]).Where(r => r.A).ToList();
            if (kids.Count > 0)
            {
                role["scm-docs"] = new Right(true, false, false, false, kids.Any(r => r.P), kids.Any(r => r.X), false);
            }
        }
        // SX-1.4 (D-191): Sổ sản xuất cho mọi vai đang xem Mẻ nấu / Sản lượng / Hao hụt – Xem + In + Xuất; Ghi hao hụt trên sổ = Thêm prod-waste (giữ mã ẩn).
        foreach (var role in m.Values)
        {
            var kids = new[] { "prod-batch", "prod-output", "prod-waste" }.Where(role.ContainsKey).Select(k => role[k]).Where(r => r.A).ToList();
            if (kids.Count > 0)
            {
                role["prod-book"] = new Right(true, false, false, false, true, true, false);
            }
        }
        // SX-1.4 (mockup san-xuat mục C): Bếp hôm nay › Theo giờ cho Bếp trưởng / Kế hoạch / COO – Kế hoạch trước xem tiến độ mẻ ở Mẻ nấu (nay ẩn) → Xem Bếp hôm nay.
        if (m.TryGetValue("OPS-PLAN", out var planRole) && !(planRole.TryGetValue("prod-kitchen-today", out var kt) && kt.A))
        {
            planRole["prod-kitchen-today"] = new Right(true, false, false, false, false, false, false);
        }
        // QA-1.5 (D-190): Ghi ATTP hôm nay = hợp quyền 3 màn ghi (kiểm tra ca · nhiệt độ · vệ sinh khay); Sổ ATTP = Xem + In + Xuất cho vai xem bất kỳ màn ATTP;
        // Hậu kiểm QA = Xem cho vai đang xem Kiểm tra hàng nhập (COO, Kế hoạch…) – Sửa chỉ QA (gán riêng).
        foreach (var role in m.Values)
        {
            var rec = new[] { "qc-checklist-result", "qc-temperature", "qc-cleaning" }.Where(role.ContainsKey).Select(k => role[k]).Where(r => r.A).ToList();
            if (rec.Count > 0)
            {
                role["qc-record"] = new Right(true, rec.Any(r => r.Ad), rec.Any(r => r.E), false, false, false, false);
            }
            var book = new[] { "qc-inspection", "qc-checklist-result", "qc-temperature", "qc-cleaning", "qc-cleaning-result" }.Where(role.ContainsKey).Select(k => role[k]).Where(r => r.A).ToList();
            if (book.Count > 0)
            {
                role["qc-book"] = new Right(true, false, false, false, true, true, false);
            }
            if (!role.ContainsKey("qc-review") && role.TryGetValue("qc-inspection", out var qi) && qi.A)
            {
                role["qc-review"] = ViewR;
            }
        }
        // MENU-6 (D-201 b): mục "Danh mục" (#/sys-catalog) = Xem cho vai có Xem ≥ 1 danh mục (thẻ trên trang vẫn lọc theo quyền từng mã – GetCatalogSummary).
        foreach (var role in m.Values)
        {
            if (CatalogCards.Any(k => role.TryGetValue(k, out var r) && r.A))
            {
                role["sys-catalog"] = ViewR;
            }
        }
        // GH-1.3 (D-194 gói 3): Chuyến của tôi cho vai Sửa được chuyến giao (điều phối / tài xế thuộc OPS-LOG) – Xem + Sửa (Đã đến / Bàn giao / Giao thất bại).
        foreach (var role in m.Values)
        {
            if (role.TryGetValue("log-route", out var lr) && lr.A && lr.E)
            {
                role["log-my-trip"] = new Right(true, false, true, false, false, false, false);
            }
        }
        if (role2)
        {
            ApplyMenu7(m);
        }
        return m.ToDictionary(kv => kv.Key, kv => (IReadOnlyDictionary<string, Right>)kv.Value);
    }

    /// <summary>
    /// ROLE-2 (D-202 c, d, e, i – mockup vai-thuc-te bản 2, bảng A ④ ⑪): biến đổi ma trận nền thành 20 vai. Chạy SAU vòng chung (Trang chủ, Kho tri thức),
    /// TRƯỚC Giao việc / Phê duyệt / các mục dẫn xuất (Chứng từ kho, Sổ sản xuất, Ghi ATTP, Danh mục…) để mục dẫn xuất tính lại theo quyền mới.
    /// Nhóm ngừng (LEGACY) không đổi. Ngoài các ô ghi ở đây + D-202 h / o (duyệt, Giao việc), không nhóm nào mất ô quyền.
    /// </summary>
    private static void ApplyRole2(Dictionary<string, Dictionary<string, Right>> m, Action<string, Right, IEnumerable<string>> g)
    {
        var b = m.ToDictionary(kv => kv.Key, kv => new Dictionary<string, Right>(kv.Value));
        void Union(string role, params string[] sources)
        {
            foreach (string src in sources)
            {
                foreach (var kv in b[src])
                {
                    g(role, kv.Value, [kv.Key]);
                }
            }
        }
        void Keep(string role, Right keep, params string[] screens)
        {
            foreach (string s in screens)
            {
                if (m[role].TryGetValue(s, out var cur))
                {
                    var r = cur.Mask(keep);
                    if (r.Any)
                    {
                        m[role][s] = r;
                    }
                    else
                    {
                        m[role].Remove(s);
                    }
                }
            }
        }
        var viewOnly = PrintR; // "chỉ xem" = giữ Xem + In + Xuất, bỏ Thêm / Sửa / Xóa / Nhập
        // NV kinh doanh (D-202 c, ④): SAL-SALES ∪ SAL-CON ∪ SAL-CS ∪ OPS-SCM (mua hàng) ∪ OPS-PLAN (kế hoạch) + Sửa Đối soát (của OPS-POS);
        // Món ăn, Định mức bao bì chỉ xem; không Dây chuyền (sang Bếp trưởng). Bếp hôm nay xem (OPS-PLAN nhận ở bước dẫn xuất SX-1.4 – cấp thẳng).
        Union("SAL-SALES", "SAL-CON", "SAL-CS", "OPS-SCM", "OPS-PLAN");
        g("SAL-SALES", EditR, ["crm-reconciliation"]);
        g("SAL-SALES", ViewR, ["prod-kitchen-today"]);
        Keep("SAL-SALES", viewOnly, "menu-dish", "menu-dish-cat", "log-packaging-norm");
        Keep("SAL-SALES", Right.None, "prod-line", "prod-workstation");
        Keep("SAL-SALES", Right.None, "sal-portal-content"); // PORTAL-BV-1 (BV1-1): NV kinh doanh chỉ làm Bài viết, không thấy 5 tab nội dung (chính sách, công ty…)
        // TP kinh doanh = SAL-HEAD ∪ NV kinh doanh (nhóm đủ như hiện nay – D-202 d).
        foreach (var kv in m["SAL-SALES"].ToList())
        {
            g("SAL-HEAD", kv.Value, [kv.Key]);
        }
        // Bếp trưởng (kiểu cộng thêm): Món ăn / Nhóm món / Dây chuyền + trạm (Q – như Kế hoạch cũ), Định mức bao bì (S), bảo trì = toàn bộ OPS-MNT.
        g("OPS-KIT-HEAD", OwnR, L("menu-dish menu-dish-cat prod-line prod-workstation"));
        g("OPS-KIT-HEAD", EditR, ["log-packaging-norm"]);
        // TDM-6 (D-224 i, AC 12): Thực đơn tuần – Kinh doanh (qua OPS-PLAN), Bếp trưởng, COO, CEO lập / sửa / gửi / đổi món; vai khác chỉ xem.
        g("OPS-KIT-HEAD", EditR, ["menu-menu"]);
        g("COO", EditR, ["menu-menu"]);
        g("CEO", EditR, ["menu-menu"]);
        // MKT-4 (D-227 AC 13): Đơn hàng theo ngày (cả chế độ Tuần – số suất kèm món) – Bếp trưởng, Quản lý kho (mua hàng) chỉ xem; Kinh doanh sửa; COO xem (business).
        g("OPS-KIT-HEAD", ViewR, ["crm-order"]);
        g("OPS-SCM-HEAD", ViewR, ["crm-order"]);
        Union("OPS-KIT-HEAD", "OPS-MNT");
        // Kế toán trưởng (cộng thêm): Chốt sổ tháng › Khóa kỳ (Q + In + Xuất); NV kế toán chỉ xem Khóa kỳ (D-202 i).
        g("FIN-ACC-HEAD", OwnR.Or(PrintR), ["acc-period"]);
        Keep("FIN-ACC", viewOnly, "acc-period");
        // Nhân viên kho ∪ Nhân viên kho bảo quản.
        Union("OPS-WH", "OPS-KSTORE");
        // Quản lý kho: + kho bảo quản; bỏ "mua hàng" – Kế hoạch & phiếu mua, NCC (+ bảng giá NCC) chỉ xem (D-202 e); Nguyên liệu giữ Sửa (định mức tồn).
        Union("OPS-SCM-HEAD", "OPS-KSTORE");
        Keep("OPS-SCM-HEAD", viewOnly, "scm-purchase", "scm-supplier", "scm-supplier-material");
        // Quản lý giao vận ∪ Điểm phát trừ Sửa đối soát (đối soát sang NV kinh doanh).
        Union("OPS-LOG", "OPS-POS");
        Keep("OPS-LOG", viewOnly, "crm-reconciliation");
        // NV giao vận (OPS-DRV), Quản lý / NV bảo vệ (SEC-HEAD / SEC): chỉ phần chung (Trang chủ, Kho tri thức) + Chuyến của tôi (OPS-DRV) – đã có ở vòng chung / GH-2.
    }

    /// <summary>
    /// MENU-7 (D-212 g – anh duyệt 2026-12-22 11:32): 3 ô quyền đổi theo menu 12 nhóm (chạy cuối, chỉ 20 vai – ma trận nền vai soi agent giữ nguyên):
    /// ① Chuyến của tôi chỉ OPS-DRV + OPS-LOG (FIN-IT xem như mọi màn nghiệp vụ) – bỏ Xem của CEO, CEO-PMO, COO; ② Kênh tin nhắn chỉ FIN-IT – bỏ Xem của CEO, COO
    /// (CEO / COO không nhận cảnh báo "tin gửi lỗi" – AlertCode.OutboundFailed theo quyền int-outbound); ③ Món ăn: NV / TP kinh doanh Thêm + Sửa món (tên, loại, ảnh, giá…),
    /// công thức vẫn theo quyền menu-recipe (RecipeController – KD chỉ Xem; Bếp trưởng lập, COO duyệt – D-181).
    /// ④ (f) Xin nghỉ / đổi ca của chính mình: KHÔNG đổi ma trận – LeaveRequest/Create, ShiftSwapRequest/Create, GetMine… là API tự phục vụ (SkipPermission, máy chủ chặn
    /// làm cho người khác khi không có quyền Thêm màn) – PROPOSED – BA/PO CONFIRM (cấp Xem hr-leave cho mọi vai sẽ cho thấy đơn của mọi người – xem DECISIONS D-212 f).
    /// </summary>
    private static void ApplyMenu7(Dictionary<string, Dictionary<string, Right>> m)
    {
        foreach (string role in new[] { "CEO", "CEO-PMO", "COO" })
        {
            m[role].Remove("log-my-trip");
        }
        foreach (string role in new[] { "CEO", "COO" })
        {
            m[role].Remove("int-outbound");
        }
        foreach (string role in new[] { "SAL-SALES", "SAL-HEAD" })
        {
            m[role]["menu-dish"] = m[role].TryGetValue("menu-dish", out var cur) ? cur.Or(EditR) : EditR;
        }
    }

    /// <summary>MENU-6 (D-201 b): mã danh mục là thẻ trên trang "Danh mục" (khớp CatalogSummaryService.Items) – giữ dòng + quyền, không lên thanh bên.</summary>
    public static readonly string[] CatalogCards = ["adm-orgunit", "adm-position", "hr-shift", "scm-uom", "scm-warehouse", "prod-line", "log-vehicle", "log-packaging-type", "log-packaging-norm", "adm-reference", "adm-admin-unit", "kpi-definition"]; // MENU-7 (D-212 h): bỏ thẻ Mã AMIS – chỉ là tab của Chốt sổ tháng (D-204)

    /// <summary>MENU-6 (D-201 c, d): mã = tab của một màn chủ trên thanh bên (khớp MenuTabs.ParentOf) – giữ dòng + quyền, không lên thanh bên.</summary>
    public static readonly (string Tab, string Host)[] Menu6Tabs =
    [
        ("acc-amis-recon", "Chốt sổ tháng"), ("acc-amis-code", "Chốt sổ tháng"), // MENU-7 (D-212 h)
        ("adm-access-log", "Nhật ký hệ thống"), ("int-log", "Nhật ký hệ thống"), ("kpi-refresh", "Nhật ký hệ thống"),
        ("int-inbound", "Kênh tin nhắn"), ("int-channel", "Kênh tin nhắn"), ("int-bot", "Kênh tin nhắn"), ("int-identity", "Kênh tin nhắn"),
    ];

    /// <summary>UI-6.29 (D-110): mục Kho ẩn → màn cha (khớp ScreenMap.HiddenScreenParent, DB/scripts/UI629_kho_menu.sql).</summary>
    public static readonly (string Child, string Parent)[] KhoMerged =
    [
        ("scm-zone", "scm-warehouse"), ("scm-location", "scm-warehouse"), ("scm-lot", "scm-inv-balance"), ("scm-inv-txn", "scm-inv-balance"),
        ("scm-inv-policy", "scm-inv-balance"), ("scm-consumption-var", "scm-inv-balance"), ("scm-reservation", "scm-issue"),
        // UI-6.32 (D-113): Kiểm tra vệ sinh, Kiểm tra khay hộp thu hồi → Vệ sinh khay hộp.
        ("qc-cleaning-result", "qc-cleaning"), ("log-return-inspection", "qc-cleaning"),
        // UI-6.34 (D-115): Kết quả đóng gói → Chia suất & đóng gói; Đơn giao hàng, Xếp hàng lên xe → Điều phối giao hàng.
        ("log-packing-result", "log-packing-order"), ("log-delivery-order", "log-route"), ("log-loading", "log-route"),
        // UI-6.35 (D-116): Vị trí xe, Xác nhận đã giao → Theo dõi giao hàng; Thu hồi khay hộp → Khay hộp theo khách.
        ("log-gps", "log-execution"), ("log-pod", "log-execution"), ("log-container-return", "log-packaging-ledger"),
        // UI-6.39 (D-120): Đơn đổi ca → Nghỉ & đổi ca (quyền xem / thêm / sửa; quyền Duyệt mục duyệt giữ riêng theo loại).
        ("hr-swap", "hr-leave"),
        // UI-6.43 (D-124): Phân quyền → Nhóm quyền (sửa quyền = Sửa nhóm quyền).
        ("adm-permission", "adm-usergroup"),
    ];

    /// <summary>D-79 (d): mục duyệt → nhóm duyệt (AllowAccess + AllowEdit). <c>crm-price-policy</c> giữ CEO cho khi có loại duyệt (mục đang ẩn).</summary>
    public static readonly (string Screen, string[] Roles)[] Approvers5 =
    [
        ("crm-contract", ["CEO"]), ("crm-price-policy", ["CEO"]),
        ("scm-pm", ["CEO"]), // MH-1.9 (D-217 k): chỉ CEO duyệt phiếu mua (bỏ COO – PM-1 D-180 d cũ COO + CEO); ủy quyền làm sau bằng phân quyền
        ("crm-order", ["SAL-HEAD", "COO"]),
        // ROLE-2 (D-202 h – anh duyệt 18/12): công thức cấp 1 → Bếp trưởng; kiểm kê cấp 2 → Kế toán trưởng; nghỉ / đổi ca → TP nhân sự + COO.
        ("menu-recipe", ["COO"]), ("menu-recipe-l1", ["OPS-KIT-HEAD"]), ("week-plan-menu-l1", ["COO"]), ("week-plan-menu-l2", ["CEO"]), ("week-plan-l1", ["COO"]), ("week-plan-l2", ["CEO"]) /* KHT (D-228 c, f) */, ("menu-menu", ["COO", "CEO"]) /* TDM-6 (D-224 i): CEO duyệt dự phòng – máy chủ chỉ cho sau 15:00 thứ Sáu */, ("menu-change-request", ["COO"]), ("prod-plan", ["COO"]), ("scm-adjustment", ["COO"]),
        ("scm-stockcount", ["OPS-SCM-HEAD", "COO"]), ("scm-stockcount-l2", ["FIN-ACC-HEAD"]),
        ("hr-leave", ["FIN-HR-HEAD", "COO"]), ("hr-swap", ["FIN-HR-HEAD", "COO"]),
        ("qc-inspection", ["QA"]), ("prod-batch", ["QA"]), ("scm-lot", ["QA"]),
        ("qc-hold", ["COO", "CEO"]), // QA-1.2 (D-190): quyết tạm giữ khẩn cấp (COO quyết ≤ Qc:HoldDecideHours, quá hạn nhắc COO + CEO)
        ("adm-user", ["FIN-IT"]), // HR-ACC-1.6 (D-82 f)
        ("crm-recon-reopen", ["COO"]), // ACC-3 (D-131 g): mở lại đối soát đã chốt
        ("acc-period-unlock", ["COO"]), // ACC-4 (D-131 h): mở khóa kỳ kế toán
        ("sys-import", ["COO"]), // NAP-1.6 (D-223): duyệt nạp dữ liệu gốc đợt 3, 4
        ("scm-disposal", ["COO"]), // KHO-2.4b (D-164 g): duyệt đề xuất hủy hàng – mặc định COO
        ("dash-waste-std", ["COO", "CEO"]), // SCB-4.2 (D-161 j): lãnh đạo duyệt chuẩn hao hụt
        // AI-9 / AI-16 / AI-19 (D-133): người xác nhận lệnh agent – mỗi lệnh còn kiểm quyền thao tác trên màn đích. ROLE-2 (D-202 h): theo vai mới – kế hoạch, mua hàng,
        // CSKH, hợp đồng → NV kinh doanh; điểm phát → Quản lý giao vận (đã có); nhóm ngừng bỏ.
        ("ai-agent-cmd", ["OPS-WH", "OPS-KIT", "QA", "OPS-SCM-HEAD", "SAL-HEAD", "OPS-LOG", "FIN-HR", "COO", "SAL-SALES"]),
        // AI-12 (D-133): chủ thư mục kho duyệt SOP – còn kiểm quyền Sửa thư mục. ROLE-2 (D-202 h): trưởng bộ phận + QA (bỏ NV kho, NV bếp; NV kế toán / Nhân sự → trưởng – mockup bản 2).
        ("kb-sop", ["CEO", "COO", "OPS-KIT-HEAD", "QA", "OPS-SCM-HEAD", "SAL-HEAD", "OPS-LOG", "FIN-ACC-HEAD", "FIN-HR-HEAD"]),
        ("log-load-short", ["COO", "OPS-SCM-HEAD", "OPS-LOG"]), // UI-6.49 (6) (D-127 e); ROLE-2 (D-202 h): + Quản lý giao vận
        ("log-plan", ["COO"]), // GV-2.3 (D-213 b): COO duyệt kế hoạch giao vận tuần
        ("sal-portal-article", ["SAL-HEAD", "COO"]), // PORTAL-BV-1 (D-234 c): một người duyệt là xong; Ẩn / Hiện bài cũng theo mục này
    ];

    /// <summary>Mọi mục cấp 2 mà ma trận quản (link '#/…'), theo thứ tự menu – trừ mục quyền vào bot.</summary>
    public static IEnumerable<string> MatrixLinks() => Menu5Groups.SelectMany(g => g.Items).Select(i => "#/" + i).Where(l => !MatrixSkipLinks.Contains(l));

    public static Right RightOf(string role, string link)
        => ScreenMatrix.TryGetValue(role, out var screens) && screens.TryGetValue(link.StartsWith("#/", StringComparison.Ordinal) ? link[2..] : link, out var r) ? r : Right.None;

    // ------------------------------------------------------------------ SQL dùng chung
    /// <summary>Dòng @R (nhóm, mục, cờ) cho mọi nhóm chuẩn × mục ma trận. <paramref name="nonZeroOnly"/> = chỉ dòng có quyền.</summary>
    private static List<string> MatrixRows(bool nonZeroOnly)
    {
        var rows = new List<string>();
        foreach (string role in StandardRoles)
        {
            foreach (string link in MatrixLinks())
            {
                var r = RightOf(role, link);
                if (nonZeroOnly && !r.Any)
                {
                    continue;
                }
                string b(bool v) => v ? "1" : "0";
                rows.Add($"({Sql(role)}, {Sql(link)}, {b(r.A)}, {b(r.Ad)}, {b(r.E)}, {b(r.D)}, {b(r.P)}, {b(r.X)}, {b(r.I)})");
            }
        }
        return rows;
    }

    private static void AppendValues(StringBuilder sb, string table, List<string> rows)
    {
        foreach (var chunk in rows.Chunk(500))
        {
            sb.AppendLine($"INSERT INTO {table} VALUES");
            sb.AppendLine("    " + string.Join(",\n    ", chunk) + ";");
        }
    }

    /// <summary>Nhóm cha cũ (seed trước MENU-5) của 1 mục: theo nhóm catalog.js, mục duyệt → Phê duyệt, đăng ký suất tuần → Kinh doanh, bot → nhóm 09.</summary>
    private static string? OldParentOf(string item, List<Screen> screens, List<string> menuOrder)
    {
        if (item.StartsWith("wf-inbox?type=", StringComparison.Ordinal))
        {
            return ApprovalGroupLink;
        }
        if (item is "bot-van-hanh" or "bot-dieu-hanh")
        {
            return "#/group/09";
        }
        var s = screens.FirstOrDefault(x => x.Id == item);
        return s == null ? null : $"#/group/{menuOrder.IndexOf(s.Group) + 1:00}";
    }

    /// <summary>Dải thứ tự seed cũ của nhóm: '#/group/NN' → NN01–NN99; Phê duyệt → 9901–9999.</summary>
    private static (int Min, int Max) OldRange(string? groupLink)
    {
        if (groupLink == ApprovalGroupLink)
        {
            return (9901, 9999);
        }
        if (groupLink != null && int.TryParse(groupLink["#/group/".Length..], out int g))
        {
            return (g * 100 + 1, g * 100 + 99);
        }
        return (0, -1);
    }

    /// <summary>Thứ tự nhóm cũ (seed trước MENU-5): '#/group/NN' → NN*100; Phê duyệt → 9900; nhóm mới → không có.</summary>
    private static int OldGroupOrder(string link) => link == ApprovalGroupLink ? 9900 : link == MyWorkGroupLink ? -1 : int.TryParse(link["#/group/".Length..], out int g) ? g * 100 : -1;

    /// <summary>
    /// Bảng kế hoạch MENU-5 (@P): mỗi dòng = 1 mục menu – cấp, nhóm cha cũ + dải thứ tự cũ, tên cũ (|…|), nhóm cha mới, thứ tự mới, tên mới, ShortName, ẩn / mở.
    /// Quy tắc không ghi đè admin: chỉ chuyển nhóm / thứ tự khi mục còn ở nhóm cha cũ với thứ tự trong dải seed cũ; chỉ đổi tên khi tên đang là tên seed cũ.
    /// </summary>
    private static void AppendPlan(StringBuilder sb, List<Screen> screens, List<string> menuOrder)
    {
        sb.AppendLine("DECLARE @P TABLE (Link NVARCHAR(400) PRIMARY KEY, Lvl INT, OldParent NVARCHAR(400) NULL, OldMin INT, OldMax INT, OldNames NVARCHAR(1000),");
        sb.AppendLine("                  NewParent NVARCHAR(400) NULL, NewOrder INT, NewName NVARCHAR(500), ShortName NVARCHAR(100), SetActive INT NULL);");
        var rows = new List<string>();
        string Null(string? v) => v == null ? "NULL" : Sql(v);
        string Active(string link) => HiddenNow.Contains(link) ? "0" : Menu5ShownLinks.Contains(link) ? "1" : "NULL";
        foreach (var g in Menu5Groups)
        {
            int old = OldGroupOrder(g.Link);
            rows.Add($"({Sql(g.Link)}, 1, NULL, {old}, {old}, {Sql(string.Join("|", g.OldNames))}, NULL, {g.Order}, {Sql(g.Name)}, {Sql(g.ShortName)}, NULL)");
            int i = 0;
            foreach (string item in g.Items)
            {
                i++;
                string link = "#/" + item;
                int order = g.Link == ApprovalGroupLink ? 9900 + i : g.Order + i;
                string? oldParent = Menu5NewItems.ContainsKey(item) ? null : OldParentOf(item, screens, menuOrder);
                var (min, max) = OldRange(oldParent);
                string name = Menu5NewItems.TryGetValue(item, out var nw) ? nw.Name : Menu5Renames.TryGetValue(item, out var rn) ? rn.New : string.Empty;
                string oldNames = Menu5Renames.TryGetValue(item, out var rn2) ? string.Join("|", rn2.Old) : string.Empty;
                string shortName = Menu5NewItems.TryGetValue(item, out var nw2) ? nw2.Phase : string.Empty;
                rows.Add($"({Sql(link)}, 2, {Null(oldParent)}, {min}, {max}, {Sql(oldNames)}, {Sql(g.Link)}, {order}, {Sql(name)}, {Sql(shortName)}, {Active(link)})");
            }
        }
        AppendValues(sb, "@P", rows);
    }

    /// <summary>Thêm nhóm / mục mới chưa có (theo MetaLink) – dùng chung seed + script.</summary>
    private const string Menu5InsertSql = """
        INSERT INTO [dbo].[ObjectMenu] (Id, Name, ShortName, MetaLink, ParentId, LevelShow, OrderShow, IsActive, IsDefault, CreatedDate, CreatedBy, IsDeleted)
        SELECT NEWID(), p.NewName, p.ShortName, p.Link, NULL, 1, p.NewOrder, 1, 0, @Now, @By, 0
        FROM @P p WHERE p.Lvl = 1 AND NOT EXISTS (SELECT 1 FROM [dbo].[ObjectMenu] m WHERE m.MetaLink = p.Link AND m.IsDeleted = 0);
        INSERT INTO [dbo].[ObjectMenu] (Id, Name, ShortName, MetaLink, ParentId, LevelShow, OrderShow, IsActive, IsDefault, CreatedDate, CreatedBy, IsDeleted)
        SELECT NEWID(), p.NewName, p.ShortName, p.Link, np.Id, 2, p.NewOrder, 1, 0, @Now, @By, 0
        FROM @P p JOIN [dbo].[ObjectMenu] np ON np.MetaLink = p.NewParent AND np.IsDeleted = 0
        WHERE p.Lvl = 2 AND p.OldParent IS NULL AND p.NewName <> N'' AND NOT EXISTS (SELECT 1 FROM [dbo].[ObjectMenu] m WHERE m.MetaLink = p.Link AND m.IsDeleted = 0);
        """;

    /// <summary>Tính thay đổi (@C) cho mục đã có: chuyển nhóm / thứ tự, đổi tên, ẩn / mở – theo quy tắc không ghi đè admin.</summary>
    private const string Menu5DiffSql = """
        DECLARE @C TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Link NVARCHAR(400), OldParentId UNIQUEIDENTIFIER NULL, NewParentId UNIQUEIDENTIFIER NULL, OldOrder INT NULL, NewOrder INT NULL,
                          OldName NVARCHAR(500), NewName NVARCHAR(500), OldActive BIT, NewActive BIT, Moved BIT, Kept BIT);
        INSERT INTO @C
        SELECT m.Id, p.Link, m.ParentId,
               CASE WHEN mv.Ok = 1 THEN np.Id ELSE m.ParentId END,
               m.OrderShow,
               CASE WHEN mv.Ok = 1 THEN p.NewOrder ELSE m.OrderShow END,
               m.Name,
               CASE WHEN p.OldNames <> N'' AND CHARINDEX(N'|' + ISNULL(m.Name, N'') + N'|', N'|' + p.OldNames + N'|') > 0 THEN p.NewName ELSE m.Name END,
               m.IsActive,
               CASE WHEN p.SetActive IS NULL THEN m.IsActive ELSE CAST(p.SetActive AS BIT) END,
               mv.Ok,
               CASE WHEN mv.Ok = 0 AND mv.Target = 0 THEN 1 ELSE 0 END
        FROM @P p
        JOIN [dbo].[ObjectMenu] m ON m.MetaLink = p.Link AND m.IsDeleted = 0 /*SEED_ONLY_NEW*/
        LEFT JOIN [dbo].[ObjectMenu] np ON np.MetaLink = p.NewParent AND np.IsDeleted = 0
        LEFT JOIN [dbo].[ObjectMenu] op ON op.MetaLink = p.OldParent AND op.IsDeleted = 0
        CROSS APPLY (SELECT
            -- đã đúng vị trí mới
            CASE WHEN ISNULL(m.OrderShow, -1) = p.NewOrder AND (p.Lvl = 1 OR m.ParentId = np.Id) THEN 1 ELSE 0 END AS Target,
            -- được chuyển: nhóm cấp 1 còn thứ tự seed cũ; mục cấp 2 còn ở nhóm cha cũ (hoặc đã ở nhóm mới) với thứ tự trong dải seed cũ
            CASE WHEN ISNULL(m.OrderShow, -1) = p.NewOrder AND (p.Lvl = 1 OR m.ParentId = np.Id) THEN 0
                 WHEN p.Lvl = 1 AND m.OrderShow BETWEEN p.OldMin AND p.OldMax THEN 1
                 WHEN p.Lvl = 2 AND np.Id IS NOT NULL AND (m.ParentId = op.Id OR m.ParentId = np.Id) AND m.OrderShow BETWEEN p.OldMin AND p.OldMax THEN 1
                 ELSE 0 END AS Ok) mv;
        """;

    private const string Menu5ApplySql = """
        UPDATE m SET m.ParentId = c.NewParentId, m.OrderShow = c.NewOrder, m.Name = c.NewName, m.IsActive = c.NewActive, m.ModifiedDate = @Now, m.ModifiedBy = @By
        FROM [dbo].[ObjectMenu] m JOIN @C c ON c.Id = m.Id
        WHERE c.Moved = 1 OR ISNULL(c.OldName, N'') <> ISNULL(c.NewName, N'') OR c.OldActive <> c.NewActive;
        """;

    /// <summary>Khối MENU-5 gắn cuối <c>ObjectMenu_seed.sql</c> (DB mới: dựng bố cục cũ rồi chuyển sang bố cục MENU-5; DB đã có: idempotent, không ghi đè admin).</summary>
    public static string Menu5SeedBlock(List<Screen> screens, List<string> menuOrder)
    {
        var sb = new StringBuilder();
        sb.AppendLine("-- MENU-5 (D-79): 14 nhóm theo vai trò. Seed CHỈ THÊM nhóm / mục mới (đặt thẳng vào chỗ mới); chuyển nhóm / thứ tự / đổi tên / ẩn – mở CHỈ áp cho dòng do chính lần chạy");
        sb.AppendLine("-- này tạo (DB mới). DB đang chạy: sắp lại bằng DB/scripts/D79_menu_regroup.sql (DryRun, AuditChange). Nguồn: tools/AppDelicare.CodeGen/Seeds.Menu5.cs.");
        sb.AppendLine("DECLARE @By UNIQUEIDENTIFIER = @SeedBy;");
        AppendPlan(sb, screens, menuOrder);
        sb.AppendLine(Menu5InsertSql);
        sb.AppendLine(Menu5DiffSql.Replace("/*SEED_ONLY_NEW*/", "AND m.CreatedDate = @Now AND m.CreatedBy = @SeedBy"));
        sb.AppendLine(Menu5ApplySql);
        return sb.ToString();
    }

    private const string ScriptHeaderCommon = """
        SET NOCOUNT ON;
        SET XACT_ABORT ON;

        DECLARE @DryRun BIT = $(DryRun);
        DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
        IF @By IS NULL
            THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
        DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME()); -- giờ Việt Nam như ứng dụng

        """;

    /// <summary>DB/scripts/D79_menu_regroup.sql – chạy thử / chạy thật trên DB đang chạy (sau deploy API + seed).</summary>
    public static string Menu5RegroupScript(List<Screen> screens, List<string> menuOrder)
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            /*
              <auto-generated> tools/AppDelicare.CodeGen (MENU-5.4, D-79 e – anh chốt 2026-11-23) – nguồn Seeds.Menu5.cs (Menu5Groups). Không sửa tay.
              Script DỮ LIỆU một lần cho DB đang chạy: sắp lại menu thành 14 nhóm theo vai trò. Không tạo / sửa bảng, cột; không DELETE; giữ Id / MetaLink / quyền.
                - Thêm nhóm: Việc của tôi (#/group/00), Kho (#/group/04b), Giá thành (#/group/05b); thêm mục: Việc của tôi (#/hr-my), Job tự động (#/adm-job),
                  Nhập dữ liệu gốc (#/sys-import), Phê duyệt › Mẻ nấu (#/wf-inbox?type=prod-batch), Phê duyệt › Giữ / thả lô (#/wf-inbox?type=scm-lot).
                - Chuyển nhóm / thứ tự: CHỈ khi mục còn ở nhóm cha cũ với thứ tự trong dải seed cũ (nhóm NN: NN01–NN99, Phê duyệt: 9901–9999) – mục admin đã tự
                  chuyển / đặt thứ tự ngoài dải được GIỮ NGUYÊN và in ra danh sách "Giữ nguyên".
                - Đổi tên: nhóm Mua hàng & Kho → Mua hàng, Sản xuất & Giá thành → Sản xuất, Tích hợp & Chỉ số → Nhật ký & Tích hợp; mục duyệt rõ cấp – chỉ khi tên đang là tên seed cũ.
                - Ẩn (IsActive = 0): Người liên hệ (#/crm-contact – nhập ở Khách hàng 360), Phê duyệt › Đề nghị mua hàng cũ (scm-pr), Phê duyệt › Chính sách giá
                  (không loại duyệt nào dùng). Mở lại: Phê duyệt › Kiểm tra hàng nhập (quyền Kết luận QC đầu vào – MENU-5.2).
              Ghi AuditChange (người sửa = tài khoản "system"). Số dòng UserRole không đổi (quyền: D79_permission_matrix.sql). Chạy lại lần 2 không đổi gì.

              Bắt buộc truyền -v DryRun=1 (chạy thử, in đối chiếu) hoặc -v DryRun=0 (chạy thật).
              THỨ TỰ (chỉ sau khi backup): deploy API MENU-5 → seed (ObjectMenu_seed.sql, UserRole_seed.sql) → script này → D79_permission_matrix.sql.
                sqlcmd -S <server> -d <db> -E -f 65001 -v DryRun=1 -i DB/scripts/D79_menu_regroup.sql -W -s "|"
                sqlcmd -S <server> -d <db> -E -f 65001 -v DryRun=0 -i DB/scripts/D79_menu_regroup.sql -W -s "|"
              Người dùng đang đăng nhập tải lại trang để thấy menu mới.
            */
            """);
        sb.Append(ScriptHeaderCommon);
        sb.AppendLine("BEGIN TRANSACTION;");
        sb.AppendLine("DECLARE @RolesBefore INT = (SELECT COUNT(*) FROM dbo.UserRole);");
        sb.AppendLine("DECLARE @MenusBefore INT = (SELECT COUNT(*) FROM dbo.ObjectMenu WHERE IsDeleted = 0);");
        AppendPlan(sb, screens, menuOrder);
        sb.AppendLine(Menu5InsertSql);
        sb.AppendLine("DECLARE @Added INT = (SELECT COUNT(*) FROM dbo.ObjectMenu WHERE IsDeleted = 0) - @MenusBefore;");
        sb.AppendLine(Menu5DiffSql);
        sb.AppendLine("""
            SELECT p.Link AS [Mục mới], p.NewName AS [Tên], p.NewParent AS [Nhóm]
            FROM @P p WHERE EXISTS (SELECT 1 FROM dbo.ObjectMenu m WHERE m.MetaLink = p.Link AND m.IsDeleted = 0 AND m.CreatedDate = @Now AND m.CreatedBy = @By)
            ORDER BY p.NewParent, p.NewOrder;
            SELECT c.Link AS [Mục], ISNULL(op.MetaLink, N'') AS [Nhóm cũ], ISNULL(np.MetaLink, N'') AS [Nhóm mới], c.OldOrder AS [Thứ tự cũ], c.NewOrder AS [Thứ tự mới],
                   CASE WHEN ISNULL(c.OldName, N'') <> ISNULL(c.NewName, N'') THEN c.OldName + N' → ' + c.NewName ELSE N'' END AS [Đổi tên],
                   CASE WHEN c.OldActive <> c.NewActive THEN CASE WHEN c.NewActive = 1 THEN N'MỞ LẠI' ELSE N'ẨN' END ELSE N'' END AS [Ẩn / mở]
            FROM @C c LEFT JOIN dbo.ObjectMenu op ON op.Id = c.OldParentId LEFT JOIN dbo.ObjectMenu np ON np.Id = c.NewParentId
            WHERE c.Moved = 1 OR ISNULL(c.OldName, N'') <> ISNULL(c.NewName, N'') OR c.OldActive <> c.NewActive
            ORDER BY ISNULL(c.NewOrder, 0);
            SELECT c.Link AS [Giữ nguyên (admin đã chuyển / đặt thứ tự)], op.MetaLink AS [Nhóm hiện tại], c.OldOrder AS [Thứ tự hiện tại], c.OldName AS [Tên]
            FROM @C c LEFT JOIN dbo.ObjectMenu op ON op.Id = c.OldParentId WHERE c.Kept = 1 ORDER BY c.Link;
            SELECT @Added AS [Thêm mục], (SELECT COUNT(*) FROM @C WHERE Moved = 1) AS [Chuyển nhóm / thứ tự],
                   (SELECT COUNT(*) FROM @C WHERE ISNULL(OldName, N'') <> ISNULL(NewName, N'')) AS [Đổi tên],
                   (SELECT COUNT(*) FROM @C WHERE OldActive <> NewActive) AS [Ẩn / mở], (SELECT COUNT(*) FROM @C WHERE Kept = 1) AS [Giữ nguyên];

            IF @DryRun = 1
            BEGIN
                ROLLBACK TRANSACTION;
                PRINT N'Chạy thử (DryRun=1): không ghi gì. Chạy thật: -v DryRun=0 (sau khi backup, sau khi deploy API MENU-5).';
                RETURN;
            END
            """);
        sb.AppendLine(Menu5ApplySql);
        sb.AppendLine("""
            INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
            SELECT NEWID(), c.Id, N'Modified', N'ObjectMenu',
                   N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | MENU-5 sắp lại menu theo vai trò (D-79 e) <br />' + CHAR(13) + CHAR(10)
                   + CASE WHEN c.Moved = 1 THEN N'- ParentId: ''' + ISNULL(CAST(c.OldParentId AS NVARCHAR(36)), N'') + N''' → ''' + ISNULL(CAST(c.NewParentId AS NVARCHAR(36)), N'') + N''' <br />' + CHAR(13) + CHAR(10)
                        + N'- OrderShow: ''' + ISNULL(CAST(c.OldOrder AS NVARCHAR(20)), N'') + N''' → ''' + ISNULL(CAST(c.NewOrder AS NVARCHAR(20)), N'') + N''' <br />' + CHAR(13) + CHAR(10) ELSE N'' END
                   + CASE WHEN ISNULL(c.OldName, N'') <> ISNULL(c.NewName, N'') THEN N'- Name: ''' + ISNULL(c.OldName, N'') + N''' → ''' + c.NewName + N''' <br />' + CHAR(13) + CHAR(10) ELSE N'' END
                   + CASE WHEN c.OldActive <> c.NewActive THEN N'- IsActive: ''' + CASE WHEN c.OldActive = 1 THEN N'True' ELSE N'False' END + N''' → ''' + CASE WHEN c.NewActive = 1 THEN N'True' ELSE N'False' END + N''' <br />' ELSE N'' END,
                   @Now, @By, 0
            FROM @C c
            WHERE c.Moved = 1 OR ISNULL(c.OldName, N'') <> ISNULL(c.NewName, N'') OR c.OldActive <> c.NewActive;
            INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
            SELECT NEWID(), m.Id, N'Added', N'ObjectMenu', N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | MENU-5 thêm mục ' + m.MetaLink + N' (' + m.Name + N') <br />', @Now, @By, 0
            FROM dbo.ObjectMenu m WHERE m.IsDeleted = 0 AND m.CreatedDate = @Now AND m.CreatedBy = @By AND m.MetaLink IN (SELECT Link FROM @P);

            DECLARE @RolesAfter INT = (SELECT COUNT(*) FROM dbo.UserRole);
            IF @RolesAfter <> @RolesBefore
                THROW 50102, N'Số dòng UserRole thay đổi – hủy (quyền đặt ở D79_permission_matrix.sql).', 1;
            COMMIT TRANSACTION;
            PRINT N'Đã áp dụng. Chạy lại lần 2 sẽ không đổi gì. Tiếp theo: D79_permission_matrix.sql (DryRun trước).';
            """);
        return sb.ToString();
    }

    /// <summary>DB/scripts/D79_permission_matrix.sql – đặt cờ quyền đúng ma trận MENU-5.1 cho 20 nhóm chuẩn trên mọi mục cấp 2 đang bật.</summary>
    public static string PermissionMatrixScript()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            /*
              <auto-generated> tools/AppDelicare.CodeGen (MENU-5.1, D-79 – anh chốt 2026-11-23) – nguồn Seeds.Menu5.cs (ScreenMatrix + Approvers5). Không sửa tay.
              Script DỮ LIỆU một lần cho DB đang chạy: đặt cờ UserRole (Truy cập / Thêm / Sửa / Xóa / In / Xuất / Nhập) ĐÚNG ma trận theo từng màn cho 20 nhóm chuẩn
              (16 nhóm cũ + SAL-HEAD, OPS-SCM-HEAD, OPS-WH – thêm UserGroup nếu chưa có) trên MỌI mục menu cấp 2 đang bật (ObjectMenu.IsActive = 1),
              kể cả mục Phê duyệt (quyền Duyệt = Truy cập + Sửa – D-79 d). Mục không có trong ma trận = không quyền.
              KHÔNG đụng: nhóm ngoài 20 nhóm chuẩn, User.IsAdmin, mục quyền vào bot (#/bot-van-hanh, #/bot-dieu-hanh – D-62), mục đang ẩn (trừ 6 mục ẩn GIỮ quyền – IPermissionService.HiddenKeepRights, ROLE-2), nhóm menu cấp 1.
              In: từng nhóm – số ô quyền được CẤP (0 → 1) / bị THU (1 → 0) + tổng; danh sách từng dòng (trước → sau, thứ tự cờ XemThemSuaXoaInXuatNhap).
              Ghi AuditChange (người sửa = tài khoản "system"). Chạy lại lần 2 không đổi gì.

              Bắt buộc truyền -v DryRun=1 (chạy thử) hoặc -v DryRun=0 (chạy thật).
              THỨ TỰ (chỉ sau khi backup): deploy API MENU-5 → seed → D79_menu_regroup.sql → script này.
                sqlcmd -S <server> -d <db> -E -f 65001 -v DryRun=1 -i DB/scripts/D79_permission_matrix.sql -W -s "|" -o d79-preview.txt
                sqlcmd -S <server> -d <db> -E -f 65001 -v DryRun=0 -i DB/scripts/D79_permission_matrix.sql -W -s "|" -o d79-applied.txt
              Người dùng đang đăng nhập tải lại trang (quyền máy chủ cache tối đa 5 phút – Permissions:CacheMinutes).
            */
            """);
        sb.Append(ScriptHeaderCommon);
        sb.AppendLine("BEGIN TRANSACTION;");
        sb.AppendLine("DECLARE @Roles TABLE (Name NVARCHAR(100) PRIMARY KEY, Ord INT);");
        sb.AppendLine("INSERT INTO @Roles VALUES " + string.Join(", ", StandardRoles.Select((r, i) => $"({Sql(r)}, {i + 1})")) + ";");
        sb.AppendLine("DECLARE @Skip TABLE (MetaLink NVARCHAR(400) PRIMARY KEY);");
        sb.AppendLine("INSERT INTO @Skip VALUES " + string.Join(", ", MatrixSkipLinks.Select(l => $"({Sql(l)})")) + ";");
        sb.AppendLine("-- D-79 (b): nhóm quyền mới (UserGroup.Name = mã) – thêm nếu chưa có.");
        sb.AppendLine("""
            -- D-134: nhóm nhận diện theo UserGroup.Code (UI-6.43 đổi Name sang tiếng Việt); DB cũ chưa có Code thì theo Name.
            INSERT INTO dbo.UserGroup (Id, Name, Code, IsDefault, CreatedDate, CreatedBy, IsDeleted)
            SELECT NEWID(), r.Name, r.Name, 0, @Now, @By, 0 FROM @Roles r WHERE NOT EXISTS (SELECT 1 FROM dbo.UserGroup g WHERE ISNULL(NULLIF(g.Code, N''), g.Name) = r.Name AND ISNULL(g.IsDeleted, 0) = 0);
            DECLARE @NewGroups INT = @@ROWCOUNT;
            """);
        sb.AppendLine("-- Quyền đích (chỉ dòng có quyền) – không có dòng ở đây = không quyền.");
        sb.AppendLine("DECLARE @Allow TABLE (GroupName NVARCHAR(100), MetaLink NVARCHAR(300), A BIT, Ad BIT, E BIT, D BIT, P BIT, X BIT, I BIT, PRIMARY KEY (GroupName, MetaLink));");
        AppendValues(sb, "@Allow", MatrixRows(nonZeroOnly: true));
        sb.AppendLine("""

            DECLARE @T TABLE (UserGroupId UNIQUEIDENTIFIER, GroupName NVARCHAR(100), Ord INT, ObjectMenuId UNIQUEIDENTIFIER, MetaLink NVARCHAR(400), MenuName NVARCHAR(500),
                              A BIT, Ad BIT, E BIT, D BIT, P BIT, X BIT, I BIT, UserRoleId UNIQUEIDENTIFIER NULL,
                              OA BIT, OAd BIT, OE BIT, OD BIT, OP BIT, OX BIT, OI BIT);
            INSERT INTO @T
            SELECT g.Id, r.Name, r.Ord, m.Id, m.MetaLink, m.Name,
                   ISNULL(a.A, 0), ISNULL(a.Ad, 0), ISNULL(a.E, 0), ISNULL(a.D, 0), ISNULL(a.P, 0), ISNULL(a.X, 0), ISNULL(a.I, 0),
                   ur.Id, ISNULL(ur.AllowAccess, 0), ISNULL(ur.AllowAdd, 0), ISNULL(ur.AllowEdit, 0), ISNULL(ur.AllowDelete, 0), ISNULL(ur.AllowPrint, 0), ISNULL(ur.AllowExport, 0), ISNULL(ur.AllowImport, 0)
            FROM dbo.UserGroup g
            JOIN @Roles r ON r.Name = ISNULL(NULLIF(g.Code, N''), g.Name)
            CROSS JOIN dbo.ObjectMenu m
            LEFT JOIN @Allow a ON a.GroupName = r.Name AND a.MetaLink = m.MetaLink
            OUTER APPLY (SELECT TOP 1 x.* FROM dbo.UserRole x WHERE x.UserGroupId = g.Id AND x.ObjectMenuId = m.Id AND ISNULL(x.IsDeleted, 0) = 0 ORDER BY x.CreatedDate) ur
            -- ROLE-2: + mục ẩn GIỮ quyền (khớp IPermissionService.HiddenKeepRights – PermissionService vẫn tính) để nhóm đổi ma trận được hội tụ cả các ô này.
            WHERE ISNULL(g.IsDeleted, 0) = 0 AND ISNULL(m.IsDeleted, 0) = 0 AND (m.IsActive = 1 OR m.MetaLink IN (N'#/prod-batch', N'#/prod-waste', N'#/wf-inbox?type=qc-inspection', N'#/wf-inbox?type=prod-batch', N'#/wf-inbox?type=scm-lot', N'#/wf-inbox?type=qc-hold', N'#/week-plan-money')) AND m.LevelShow = 2 AND m.MetaLink LIKE N'#/%'
              AND NOT EXISTS (SELECT 1 FROM @Skip s WHERE s.MetaLink = m.MetaLink);

            -- Ô cấp / thu: đếm theo từng cờ (7 cờ / dòng).
            DECLARE @Diff TABLE (UserGroupId UNIQUEIDENTIFIER, ObjectMenuId UNIQUEIDENTIFIER, Granted INT, Revoked INT, PRIMARY KEY (UserGroupId, ObjectMenuId));
            INSERT INTO @Diff
            SELECT UserGroupId, ObjectMenuId,
                   (CASE WHEN A = 1 AND OA = 0 THEN 1 ELSE 0 END) + (CASE WHEN Ad = 1 AND OAd = 0 THEN 1 ELSE 0 END) + (CASE WHEN E = 1 AND OE = 0 THEN 1 ELSE 0 END)
                   + (CASE WHEN D = 1 AND OD = 0 THEN 1 ELSE 0 END) + (CASE WHEN P = 1 AND OP = 0 THEN 1 ELSE 0 END) + (CASE WHEN X = 1 AND OX = 0 THEN 1 ELSE 0 END) + (CASE WHEN I = 1 AND OI = 0 THEN 1 ELSE 0 END),
                   (CASE WHEN A = 0 AND OA = 1 THEN 1 ELSE 0 END) + (CASE WHEN Ad = 0 AND OAd = 1 THEN 1 ELSE 0 END) + (CASE WHEN E = 0 AND OE = 1 THEN 1 ELSE 0 END)
                   + (CASE WHEN D = 0 AND OD = 1 THEN 1 ELSE 0 END) + (CASE WHEN P = 0 AND OP = 1 THEN 1 ELSE 0 END) + (CASE WHEN X = 0 AND OX = 1 THEN 1 ELSE 0 END) + (CASE WHEN I = 0 AND OI = 1 THEN 1 ELSE 0 END)
            FROM @T
            WHERE OA <> A OR OAd <> Ad OR OE <> E OR OD <> D OR OP <> P OR OX <> X OR OI <> I;

            SELECT t.GroupName AS [Nhóm], COUNT(d.ObjectMenuId) AS [Dòng đổi], ISNULL(SUM(d.Granted), 0) AS [Ô được cấp], ISNULL(SUM(d.Revoked), 0) AS [Ô bị thu],
                   SUM(CASE WHEN t.A = 1 THEN 1 ELSE 0 END) AS [Mục được vào sau khi chạy]
            FROM @T t LEFT JOIN @Diff d ON d.UserGroupId = t.UserGroupId AND d.ObjectMenuId = t.ObjectMenuId
            GROUP BY t.GroupName, t.Ord ORDER BY t.Ord;
            SELECT COUNT(*) AS [Tổng dòng đổi], ISNULL(SUM(Granted), 0) AS [Tổng ô được cấp], ISNULL(SUM(Revoked), 0) AS [Tổng ô bị thu], @NewGroups AS [Nhóm mới thêm] FROM @Diff;
            SELECT t.GroupName AS [Nhóm], t.MetaLink AS [Mục], t.MenuName AS [Tên],
                   CASE WHEN t.UserRoleId IS NULL THEN N'THÊM DÒNG' WHEN t.A = 0 THEN N'THU HẾT' WHEN d.Revoked > 0 AND d.Granted > 0 THEN N'ĐỔI' WHEN d.Revoked > 0 THEN N'THU BỚT' ELSE N'CẤP THÊM' END AS [Thao tác],
                   CONCAT(CAST(t.OA AS INT), CAST(t.OAd AS INT), CAST(t.OE AS INT), CAST(t.OD AS INT), CAST(t.OP AS INT), CAST(t.OX AS INT), CAST(t.OI AS INT)) AS [Trước_XemThemSuaXoaInXuatNhap],
                   CONCAT(CAST(t.A AS INT), CAST(t.Ad AS INT), CAST(t.E AS INT), CAST(t.D AS INT), CAST(t.P AS INT), CAST(t.X AS INT), CAST(t.I AS INT)) AS [Sau]
            FROM @T t JOIN @Diff d ON d.UserGroupId = t.UserGroupId AND d.ObjectMenuId = t.ObjectMenuId
            ORDER BY t.Ord, t.MetaLink;

            IF @DryRun = 1
            BEGIN
                ROLLBACK TRANSACTION;
                PRINT N'Chạy thử (DryRun=1): không ghi gì. Chạy thật: -v DryRun=0 (sau khi backup, sau D79_menu_regroup.sql).';
                RETURN;
            END

            UPDATE ur SET AllowAccess = t.A, AllowAdd = t.Ad, AllowEdit = t.E, AllowDelete = t.D, AllowPrint = t.P, AllowExport = t.X, AllowImport = t.I,
                ModifiedDate = @Now, ModifiedBy = @By
            FROM dbo.UserRole ur
            JOIN @T t ON t.UserRoleId = ur.Id
            JOIN @Diff d ON d.UserGroupId = t.UserGroupId AND d.ObjectMenuId = t.ObjectMenuId;
            PRINT CONCAT(N'Cập nhật: ', @@ROWCOUNT, N' dòng.');

            INSERT INTO dbo.UserRole (Id, UserGroupId, ObjectMenuId, AllowAccess, AllowAdd, AllowEdit, AllowDelete, AllowPrint, AllowExport, AllowImport, CreatedDate, CreatedBy, IsDeleted)
            SELECT NEWID(), t.UserGroupId, t.ObjectMenuId, t.A, t.Ad, t.E, t.D, t.P, t.X, t.I, @Now, @By, 0
            FROM @T t JOIN @Diff d ON d.UserGroupId = t.UserGroupId AND d.ObjectMenuId = t.ObjectMenuId
            WHERE t.UserRoleId IS NULL;
            PRINT CONCAT(N'Thêm dòng: ', @@ROWCOUNT, N' dòng.');

            INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
            SELECT NEWID(), ISNULL(t.UserRoleId, (SELECT TOP 1 x.Id FROM dbo.UserRole x WHERE x.UserGroupId = t.UserGroupId AND x.ObjectMenuId = t.ObjectMenuId AND x.IsDeleted = 0)),
                   CASE WHEN t.UserRoleId IS NULL THEN N'Added' ELSE N'Modified' END, N'UserRole',
                   N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | MENU-5 ma trận quyền theo từng màn (D-79) – ' + t.GroupName + N' × ' + t.MetaLink + N' <br />' + CHAR(13) + CHAR(10)
                   + N'- XemThemSuaXoaInXuatNhap: ''' + CONCAT(CAST(t.OA AS INT), CAST(t.OAd AS INT), CAST(t.OE AS INT), CAST(t.OD AS INT), CAST(t.OP AS INT), CAST(t.OX AS INT), CAST(t.OI AS INT))
                   + N''' → ''' + CONCAT(CAST(t.A AS INT), CAST(t.Ad AS INT), CAST(t.E AS INT), CAST(t.D AS INT), CAST(t.P AS INT), CAST(t.X AS INT), CAST(t.I AS INT)) + N''' <br />',
                   @Now, @By, 0
            FROM @T t JOIN @Diff d ON d.UserGroupId = t.UserGroupId AND d.ObjectMenuId = t.ObjectMenuId;

            COMMIT TRANSACTION;
            PRINT N'Đã áp dụng. Chạy lại lần 2 sẽ không đổi gì. Admin chuyển người sang SAL-HEAD / OPS-SCM-HEAD / OPS-WH trên màn Tài khoản.';
            """);
        return sb.ToString();
    }

    /// <summary>UserRole_seed.sql (MENU-5): 20 nhóm + dòng quyền theo ma trận từng màn – CHỈ THÊM dòng chưa có, không ghi đè quyền admin đã chỉnh (CLAUDE.md 4.3).</summary>
    public static string UserRoleSeed5()
    {
        var sb = new StringBuilder(SeedHeader);
        sb.AppendLine("BEGIN TRAN;");
        sb.AppendLine("-- MENU-5 (D-79): ma trận quyền THEO TỪNG MÀN – nguồn tools/AppDelicare.CodeGen/Seeds.Menu5.cs (ScreenMatrix + Approvers5), thay ma trận theo nhóm màn ORG_STRUCTURE §2.");
        sb.AppendLine("-- UserGroup: Name = mã vai trò (bảng UserGroup không có cột Code). 20 nhóm chuẩn (16 cũ + SAL-HEAD, OPS-SCM-HEAD, OPS-WH, OPS-KSTORE).");
        sb.AppendLine("-- CLAUDE.md 4.3: chỉ THÊM dòng chưa có (nhóm × menu), KHÔNG ghi đè quyền admin đã chỉnh. DB đang chạy đặt lại theo ma trận: DB/scripts/D79_permission_matrix.sql.");
        sb.AppendLine("-- Ký hiệu: Q = Thêm + Sửa + Xóa + Nhập · S = Thêm + Sửa · X = Xem · IX = In + Xuất · Duyệt = Xem + Sửa trên mục #/wf-inbox?type=<màn> (D-31).");
        foreach (string role in StandardRoles)
        {
            sb.AppendLine($"IF NOT EXISTS (SELECT 1 FROM [dbo].[UserGroup] WHERE ISNULL(NULLIF(Code, N''), Name) = {Sql(role)} AND IsDeleted = 0)"); // D-134: theo Code (UI-6.43)
            sb.AppendLine($"    INSERT INTO [dbo].[UserGroup] (Id, Name, Code, IsDefault, CreatedDate, CreatedBy, IsDeleted) VALUES (NEWID(), {Sql(role)}, {Sql(role)}, 0, @Now, @SeedBy, 0);");
        }
        sb.AppendLine();
        sb.AppendLine("DECLARE @R TABLE (GroupName NVARCHAR(100), MetaLink NVARCHAR(400), A BIT, Ad BIT, E BIT, D BIT, P BIT, X BIT, I BIT);");
        AppendValues(sb, "@R", MatrixRows(nonZeroOnly: false));
        sb.AppendLine("""

            INSERT INTO [dbo].[UserRole] (Id, UserGroupId, ObjectMenuId, AllowAccess, AllowAdd, AllowEdit, AllowDelete, AllowPrint, AllowExport, AllowImport, CreatedDate, CreatedBy, IsDeleted)
            SELECT NEWID(), g.Id, m.Id, r.A, r.Ad, r.E, r.D, r.P, r.X, r.I, @Now, @SeedBy, 0
            FROM @R r
            JOIN [dbo].[UserGroup] g ON ISNULL(NULLIF(g.Code, N''), g.Name) = r.GroupName AND g.IsDeleted = 0
            JOIN [dbo].[ObjectMenu] m ON m.MetaLink = r.MetaLink AND m.IsDeleted = 0
            WHERE NOT EXISTS (SELECT 1 FROM [dbo].[UserRole] ur WHERE ur.UserGroupId = g.Id AND ur.ObjectMenuId = m.Id AND ur.IsDeleted = 0);
            COMMIT;
            """);
        return sb.ToString();
    }

    // ------------------------------------------------------------------ tài liệu sinh (MENU-5.6)
    /// <summary>Tên hiển thị của mục menu (giống seed: tên MENU-2 / MENU-5, mục mới, mục duyệt).</summary>
    private static string ItemName(string item, List<Screen> screens)
    {
        if (Menu5NewItems.TryGetValue(item, out var nw))
        {
            return nw.Name;
        }
        if (Menu5Renames.TryGetValue(item, out var rn))
        {
            return rn.New;
        }
        if (item is "bot-van-hanh" or "bot-dieu-hanh")
        {
            return item == "bot-van-hanh" ? "Bot Telegram – Vận hành" : "Bot Telegram – Điều hành";
        }
        string id = item.StartsWith("wf-inbox?type=", StringComparison.Ordinal) ? item["wf-inbox?type=".Length..] : item;
        string baseName = screens.FirstOrDefault(s => s.Id == id)?.Name ?? ExtraApprovals.FirstOrDefault(x => x.Id == id)?.Name ?? id;
        return MenuName("#/" + item, baseName);
    }

    /// <summary>Ký hiệu quyền như ROADMAP MENU-5.1: Q / S / X, (IX), Duyệt; "—" = không có.</summary>
    private static string RightLabel(string item, Right r)
    {
        if (!r.A)
        {
            return "—";
        }
        if (item.StartsWith("wf-inbox?type=", StringComparison.Ordinal) && item != "wf-inbox?type=wf-inbox")
        {
            return r.E ? "Duyệt" : "X";
        }
        string b = r.D && r.I ? "Q" : r.Ad && r.E ? "S" : r.E ? "Sửa" : r.Ad ? "X + Thêm" : "X"; // KD-1.8: SAL-SALES Xem + Thêm phản ánh
        return r.P && r.X ? b + " (IX)" : r.X ? b + " (Xuất)" : r.P ? b + " (In)" : b;
    }

    /// <summary>PM-2 (D-183 e): mục quyền là TAB của màn khác – giữ dòng quyền + IsActive = 1 (quyền máy chủ, người nhận tin), không lên thanh bên.
    /// Khớp <c>AppDelicare.Model.Helper.MenuTabs.ParentOf</c> + FE <c>CHILD</c> / <c>TAB_OF</c>. Nhóm Mua hàng: 5 → 4 mục trên menu.</summary>
    /// <summary>KHO-4.3 (D-185 d, e): 6 mã chứng từ kho = tab của Chứng từ kho (khớp MenuTabs.ParentOf, FE TAB_OF).</summary>
    public static readonly string[] KhoDocTabs = ["scm-gr", "scm-issue", "scm-transfer", "scm-stockcount", "scm-supplier-return", "scm-disposal"];
    /// <summary>KHO-5.5 (D-188 b): 3 mã màn việc kho cũ = mục quyền (tab / nút) của Việc kho hôm nay – ẩn khỏi menu, giữ dòng quyền (khớp MenuTabs.ParentOf, FE TAB_OF / CHILD).</summary>
    public static readonly string[] KhoWorkTabs = ["scm-kstore", "scm-prep", "scm-wh-status"];
    /// <summary>QA-1.5 (D-190 – mockup qa-hau-kiem mục C): 4 mã ghi ATTP = tab của Ghi ATTP hôm nay; Kiểm tra hàng nhập = tab của Sổ ATTP – giữ dòng quyền (IsActive = 1, D79 quản), không lên thanh bên.</summary>
    public static readonly string[] QcRecordTabs = ["qc-checklist-result", "qc-temperature", "qc-cleaning", "qc-cleaning-result"];
    public static readonly Dictionary<string, string> TabItems = new Dictionary<string, string> { ["sal-portal-article"] = "Nội dung trang khách" /* PORTAL-BV-1 (D-234) */, ["scm-po"] = "Mua hàng" /* MH-1.9 (D-217 c): Đơn mua hàng không lên menu – xem ở Mua hàng; giữ dòng + quyền, IsActive = 1 */, ["scm-supplier-material"] = "Nhà cung cấp", ["qc-inspection"] = "Sổ ATTP", ["log-packaging-ledger"] = "Sổ giao hàng" /* GH-2.3 (D-198 b) */ }
        .Concat(QcRecordTabs.Select(k => new KeyValuePair<string, string>(k, "Ghi ATTP hôm nay")))
        .Concat(KhoDocTabs.Select(k => new KeyValuePair<string, string>(k, "Chứng từ kho")))
        .Concat(KhoWorkTabs.Select(k => new KeyValuePair<string, string>(k, "Việc kho hôm nay")))
        .Concat(Menu6Tabs.Select(t => new KeyValuePair<string, string>(t.Tab, t.Host))).ToDictionary(kv => kv.Key, kv => kv.Value);

    /// <summary>Bảng markdown: Menu › Mục | screen-id | quyền từng vai trò. <paramref name="hideViewOnly"/> = bỏ dòng mọi vai trò chỉ Xem.</summary>
    public static string RoleTableMd(string[] roles, List<Screen> screens, bool hideViewOnly = false)
    {
        var sb = new StringBuilder();
        sb.AppendLine("| Menu › Mục | screen-id | " + string.Join(" | ", roles) + " |");
        sb.AppendLine("|---|---|" + string.Concat(roles.Select(_ => "---|")));
        foreach (var g in Menu5Groups)
        {
            foreach (string item in g.Items.Where(i => !HiddenNow.Contains("#/" + i) && !MatrixSkipLinks.Contains("#/" + i)))
            {
                var rights = roles.Select(r => RightOf(r, item)).ToList();
                if (!rights.Any(r => r.A) || (hideViewOnly && rights.All(r => RightLabel(item, r) is "X" or "—")))
                {
                    continue;
                }
                sb.AppendLine($"| {g.Name} › {ItemName(item, screens)}{(TabItems.TryGetValue(item, out var tabOf) ? $" (tab của {tabOf}, không lên menu)" : "")} | `{item}` | " + string.Join(" | ", roles.Select((r, i) => RightLabel(item, rights[i]))) + " |");
            }
        }
        return sb.ToString();
    }

    /// <summary>docs/claude/MENU5_MATRIX.md – toàn bộ ma trận 20 nhóm (bản đọc của Seeds.Menu5.cs, thay bảng theo nhóm màn của ORG_STRUCTURE §2).</summary>
    public static string MatrixDoc(List<Screen> screens)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!-- auto-generated: tools/AppDelicare.CodeGen (--layers security) từ Seeds.Menu5.cs – không sửa tay. -->");
        sb.AppendLine("# MENU-5 – Ma trận quyền theo từng màn (D-79)");
        sb.AppendLine();
        sb.AppendLine("Nguồn duy nhất: `tools/AppDelicare.CodeGen/Seeds.Menu5.cs` (ScreenMatrix + Approvers5) → `DB/seed/UserRole_seed.sql` (chỉ thêm dòng thiếu) và `DB/scripts/D79_permission_matrix.sql` (DB đang chạy). Thay bảng theo nhóm màn của ORG_STRUCTURE §2 (GAP-PERM-02).");
        sb.AppendLine();
        sb.AppendLine("**Ký hiệu:** Q = Xem + Thêm + Sửa + Xóa + Nhập · S = Xem + Thêm + Sửa · X = Xem · (IX) = có In + Xuất · Duyệt = Xem + Sửa trên mục \"Phê duyệt › …\" · — = không có. Mục \"Việc của tôi\" mọi nhóm Xem. Mục quyền vào bot (`#/bot-van-hanh`, `#/bot-dieu-hanh` – D-62) không thuộc ma trận này.");
        sb.AppendLine();
        sb.Append(RoleTableMd(StandardRoles, screens));
        sb.AppendLine();
        sb.AppendLine("## Số mục được vào / số ô quyền");
        sb.AppendLine();
        sb.AppendLine("```");
        sb.AppendLine(Menu5Summary());
        sb.AppendLine("```");
        return sb.ToString();
    }

    /// <summary>HDSD → vai trò của bảng "Màn hình được dùng" (mục 2). <c>true</c> = chỉ dòng có quyền hơn Xem (vai trò xem mọi màn nghiệp vụ).</summary>
    public static readonly (string File, string[] Roles, bool Compact)[] GuideRoles =
    [
        ("01_QUAN_TRI.md", ["FIN-IT"], true),
        ("02_KINH_DOANH.md", ["SAL-SALES", "SAL-CON", "SAL-HEAD", "SAL-CS"], false),
        ("03_KE_HOACH.md", ["OPS-PLAN"], false),
        ("04_MUA_HANG.md", ["OPS-SCM", "OPS-SCM-HEAD"], false),
        ("05_KHO.md", ["OPS-WH", "OPS-KSTORE", "OPS-SCM-HEAD"], false),
        ("06_QC_ATTP.md", ["QA"], false),
        ("07_BEP_SAN_XUAT.md", ["OPS-KIT", "OPS-MNT"], false),
        ("08_DONG_GOI.md", ["OPS-KIT", "OPS-LOG"], false),
        ("09_GIAO_VAN.md", ["OPS-LOG", "OPS-DRV"], false), // GH-2.4: + Tài xế
        ("10_DIEM_PHAT.md", ["OPS-POS"], false),
        ("11_NHAN_SU.md", ["FIN-HR"], false),
        ("13_BAN_DIEU_HANH.md", ["CEO", "CEO-PMO", "COO", "FIN-ACC"], true),
    ];

    public const string GuideBegin = "<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->";
    public const string GuideEnd = "<!-- MENU5:END -->";

    /// <summary>
    /// Thay bảng của mục "## 2. Màn hình được dùng" bằng khối sinh (giữa 2 dấu mốc). Lần đầu: bảng markdown đầu tiên của mục 2 được thay bằng khối.
    /// Trả null nếu không tìm thấy mục 2.
    /// </summary>
    public static string? PatchGuide(string text, string[] roles, bool compact, List<Screen> screens)
    {
        string nl = text.Contains("\r\n") ? "\r\n" : "\n";
        string block = GuideBegin + "\n"
            + (compact ? $"Xem mọi màn nghiệp vụ; bảng dưới chỉ liệt kê mục có quyền hơn **Xem** (đủ ma trận: `docs/claude/MENU5_MATRIX.md`).\n\n" : "Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).\n\n")
            + RoleTableMd(roles, screens, compact) + GuideEnd;
        block = block.Replace("\r\n", "\n").Replace("\n", nl);
        int b = text.IndexOf(GuideBegin, StringComparison.Ordinal);
        if (b >= 0)
        {
            int e = text.IndexOf(GuideEnd, b, StringComparison.Ordinal);
            return e < 0 ? null : text[..b] + block + text[(e + GuideEnd.Length)..];
        }
        var lines = text.Split(nl).ToList();
        int h = lines.FindIndex(l => l.StartsWith("## 2.", StringComparison.Ordinal));
        if (h < 0)
        {
            return null;
        }
        int start = lines.FindIndex(h + 1, l => l.StartsWith('|') || l.StartsWith("## ", StringComparison.Ordinal));
        if (start < 0 || !lines[start].StartsWith('|'))
        {
            return null;
        }
        int end = start;
        while (end < lines.Count && lines[end].StartsWith('|'))
        {
            end++;
        }
        lines.RemoveRange(start, end - start);
        lines.Insert(start, block);
        return string.Join(nl, lines);
    }

    // ------------------------------------------------------------------ menu dự phòng FE (FIX-1.4 / MENU-5.7, D-92; D-93)
    /// <summary>
    /// Nhóm menu sidebar theo đúng thứ tự hiển thị (dùng chung cho menu dự phòng <c>catalog.js</c> và test so khớp):
    /// bỏ nhóm "Phê duyệt" (D-93 c – chỉ là quyền duyệt), bỏ mục quyền vào bot (D-62) và Hộp phê duyệt cũ khỏi Nhân sự,
    /// MENU-7 (D-212 a, b): nhóm "Phê duyệt" = một mục đơn <c>wf-inbox</c> (màn tổng D-81) đứng ĐẦU; nhóm Trang chủ (#/group/00) không lên thanh bên
    /// (Trang chủ = trang mặc định, về bằng logo / ⌂; Giao việc = nút trên Trang chủ – dòng + quyền giữ).
    /// </summary>
    public static IReadOnlyList<(string Link, string Name, string[] Items)> SidebarGroups() =>
    [
        (ApprovalGroupLink, "Phê duyệt", ["wf-inbox"]),
        .. Menu5Groups.Where(g => g.Link != ApprovalGroupLink && g.Link != MyWorkGroupLink).Select(g =>
        {
            var items = g.Items.Where(i => i != "wf-inbox" && !i.StartsWith("knowledge?", StringComparison.Ordinal) && !MatrixSkipLinks.Contains("#/" + i) && !HiddenNow.Contains("#/" + i)).ToList();
            return (g.Link, g.Name, items.ToArray());
        }),
    ];

    /// <summary>
    /// Sinh lại dòng dữ liệu <c>window.DC_CATALOG</c> của FE (<c>app-delicare-client/src/assets/delicare/js/data/catalog.js</c>):
    /// <c>grp</c> + <c>fn</c> (tên mục như seed) của mọi màn có trong <see cref="SidebarGroups"/>, <c>menuOrder</c> = tên nhóm theo thứ tự,
    /// <c>menuGroups</c> = [{ name, link, items }] (thứ tự mục trong nhóm). Màn không thuộc nhóm nào (vd "Database Architecture") giữ <c>grp</c> cũ
    /// nhưng không có trong <c>menuOrder</c> → không lên sidebar dự phòng.
    /// </summary>
    public static string FrontCatalog(string js, List<Screen> screens)
    {
        int nl = js.IndexOf('\n');
        string head = nl >= 0 ? js[..(nl + 1)] : string.Empty;
        string body = nl >= 0 ? js[(nl + 1)..] : js;
        int start = body.IndexOf('{');
        int end = body.LastIndexOf('}');
        var root = System.Text.Json.Nodes.JsonNode.Parse(body[start..(end + 1)])!.AsObject();
        var groups = SidebarGroups();
        var where = new Dictionary<string, string>();
        foreach (var g in groups)
        {
            foreach (string i in g.Items)
            {
                where[i] = g.Name;
            }
        }
        foreach (var f in root["funcs"]!.AsArray())
        {
            string id = f!["id"]!.GetValue<string>();
            if (where.TryGetValue(id, out string? grp))
            {
                f["grp"] = grp;
                f["fn"] = id == "wf-inbox" ? "Phê duyệt" : ItemName(id, screens);
            }
        }
        root["menuOrder"] = new System.Text.Json.Nodes.JsonArray([.. groups.Select(g => (System.Text.Json.Nodes.JsonNode?)g.Name)]);
        root["menuGroups"] = new System.Text.Json.Nodes.JsonArray([.. groups.Select(g => (System.Text.Json.Nodes.JsonNode?)new System.Text.Json.Nodes.JsonObject
        {
            ["name"] = g.Name,
            ["link"] = g.Link,
            ["items"] = new System.Text.Json.Nodes.JsonArray([.. g.Items.Select(i => (System.Text.Json.Nodes.JsonNode?)i)]),
        })]);
        var opts = new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        string eol = head.EndsWith("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return head + "window.DC_CATALOG=" + root.ToJsonString(opts) + ";" + eol;
    }

    /// <summary>Tóm tắt in ra console: số mục được vào / số ô quyền theo nhóm; người duyệt từng mục.</summary>
    public static string Menu5Summary()
    {
        var sb = new StringBuilder();
        foreach (string role in StandardRoles)
        {
            var rights = MatrixLinks().Select(l => RightOf(role, l)).ToList();
            sb.AppendLine($"  {role,-13} vào {rights.Count(r => r.A),3} mục · ô quyền {rights.Sum(r => r.Bits.Count(c => c == '1')),4}");
        }
        sb.Append("  Duyệt: " + string.Join("; ", Approvers5.Select(a => $"{a.Screen} = {string.Join(", ", a.Roles)}")));
        return sb.ToString();
    }
}

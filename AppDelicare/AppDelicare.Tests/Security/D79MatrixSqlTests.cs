using System.Text.RegularExpressions;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Security
{
    /// <summary>
    /// MENU-5.6 (D-79): trên DB dev, trong 1 transaction rồi ROLLBACK (không để lại dữ liệu): seed → D79_menu_regroup.sql → D79_permission_matrix.sql (chạy thật) →
    /// quyền của 20 nhóm chuẩn (KHO-2.1: + OPS-KSTORE) trên mọi mục cấp 2 đang bật KHỚP ma trận sinh từ Seeds.Menu5.cs; chạy lại 2 script không đổi gì; kiểm tay các ô đại diện của bảng 5.1.
    /// Không có DB dev thì Skip.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class D79MatrixSqlTests(ApiFactory factory)
    {
        private static string RepoPath(params string[] parts)
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
            {
                dir = Path.GetDirectoryName(dir);
            }
            return Path.Combine([dir!, .. parts]);
        }

        private static async Task RunAsync(SqlConnection cn, SqlTransaction tx, string sql)
        {
            await using var cmd = new SqlCommand(sql, cn, tx) { CommandTimeout = 300 };
            await cmd.ExecuteNonQueryAsync();
        }

        private static string Script(string file) => File.ReadAllText(RepoPath("DB", "scripts", file)).Replace("$(DryRun)", "0");

        [SkippableFact]
        public async Task Scripts_apply_the_screen_matrix_for_20_roles_and_rerun_changes_nothing()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            string connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("MainConnectionString")!;
            await using var cn = new SqlConnection(connectionString);
            await cn.OpenAsync();
            await using var tx = (SqlTransaction)await cn.BeginTransactionAsync();
            try
            {
                foreach (string seed in new[] { "ObjectMenu_seed.sql", "UserRole_seed.sql" })
                {
                    await RunAsync(cn, tx, await File.ReadAllTextAsync(RepoPath("DB", "seed", seed)));
                }
                await RunAsync(cn, tx, Script("D79_menu_regroup.sql"));
                await RunAsync(cn, tx, Script("D79_permission_matrix.sql"));

                async Task<int> CountAsync(string sql)
                {
                    await using var cmd = new SqlCommand(sql, cn, tx);
                    return Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }
                const string auditSql = "SELECT COUNT(*) FROM AuditChange WHERE EntityName IN ('UserRole', 'ObjectMenu')";
                int audits = await CountAsync(auditSql);
                await RunAsync(cn, tx, Script("D79_menu_regroup.sql"));
                await RunAsync(cn, tx, Script("D79_permission_matrix.sql"));
                (await CountAsync(auditSql)).Should().Be(audits, "chạy lại 2 script không đổi gì");

                // Ma trận đích = các dòng @Allow trong script sinh (nguồn Seeds.Menu5.cs).
                var expected = Regex.Matches(File.ReadAllText(RepoPath("DB", "scripts", "D79_permission_matrix.sql")),
                        @"\(N'([A-Z-]+)', N'(#/[^']+)', ([01]), ([01]), ([01]), ([01]), ([01]), ([01]), ([01])\)")
                    .ToDictionary(m => (m.Groups[1].Value, m.Groups[2].Value), m => string.Concat(Enumerable.Range(3, 7).Select(i => m.Groups[i].Value)));
                expected.Should().NotBeEmpty();
                var roles = expected.Keys.Select(k => k.Item1).Distinct().ToList();
                roles.Should().HaveCount(26, "KHO-2.1 (D-164 a): + OPS-KSTORE; GH-2.3 (D-198 f): + OPS-DRV; ROLE-2 (D-202): + OPS-KIT-HEAD, FIN-ACC-HEAD, FIN-HR-HEAD, SEC-HEAD, SEC (7 nhóm ngừng giữ ma trận nền)");

                var actual = new Dictionary<(string, string), string>();
                await using (var cmd = new SqlCommand("""
                    SELECT ISNULL(NULLIF(g.Code, ''), g.Name), m.MetaLink,
                           CONCAT(MAX(CAST(r.AllowAccess AS INT)), MAX(CAST(r.AllowAdd AS INT)), MAX(CAST(r.AllowEdit AS INT)), MAX(CAST(r.AllowDelete AS INT)),
                                  MAX(CAST(r.AllowPrint AS INT)), MAX(CAST(r.AllowExport AS INT)), MAX(CAST(r.AllowImport AS INT)))
                    FROM UserRole r JOIN UserGroup g ON g.Id = r.UserGroupId AND g.IsDeleted = 0
                    JOIN ObjectMenu m ON m.Id = r.ObjectMenuId AND m.IsDeleted = 0 AND m.IsActive = 1 AND m.LevelShow = 2
                    WHERE r.IsDeleted = 0 AND m.MetaLink NOT IN ('#/bot-van-hanh', '#/bot-dieu-hanh')
                    GROUP BY ISNULL(NULLIF(g.Code, ''), g.Name), m.MetaLink
                    """, cn, tx))
                await using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        if (roles.Contains(reader.GetString(0)))
                        {
                            actual[(reader.GetString(0), reader.GetString(1))] = reader.GetString(2);
                        }
                    }
                }
                var wrong = actual.Where(kv => kv.Value != expected.GetValueOrDefault(kv.Key, "0000000")).Select(kv => $"{kv.Key.Item1} × {kv.Key.Item2}: {kv.Value} (đích {expected.GetValueOrDefault(kv.Key, "0000000")})").ToList();
                wrong.Should().BeEmpty("quyền 20 nhóm sau khi chạy script phải khớp ma trận MENU-5.1");
                expected.Where(kv => kv.Value[0] == '1').Select(kv => kv.Key).Where(k => !actual.ContainsKey(k))
                    .Where(k => k.Item2 is not ("#/hr-my" /* HOME-1 (D-200 a): Việc của tôi ẩn – gộp vào Trang chủ */ or "#/crm-price-policy" or "#/menu-assignment" or "#/menu-change-request" or "#/crm-location" or "#/scm-ingredient-cat" or "#/menu-dish-cat" or "#/prod-order" or "#/prod-output" or "#/prod-workstation" or "#/prod-batch" or "#/prod-waste" /* SX-1.4 (D-191) */ or "#/scm-uom-conversion" or "#/scm-label" or "#/cost-standard" or "#/cost-actual" or "#/kpi-monthly" or "#/scm-zone" or "#/scm-location" or "#/scm-lot" or "#/scm-inv-txn" or "#/scm-inv-policy" or "#/scm-reservation" or "#/scm-consumption-var" or "#/qc-cleaning-result" or "#/log-return-inspection" or "#/log-packing-result" or "#/log-delivery-order" or "#/log-loading" or "#/log-gps" or "#/log-pod" or "#/log-container-return" or "#/hr-swap" or "#/wf-inbox?type=hr-swap" or "#/wf-inbox?type=qc-hold" or "#/wf-inbox?type=prod-batch" or "#/wf-inbox?type=scm-lot" or "#/wf-inbox?type=qc-inspection" /* QA-1.5 (D-190): mục duyệt QA ẩn, giữ quyền (HiddenKeepRights) */ or "#/sal-retail-order" or "#/sal-retail-product" or "#/sal-portal-content" /* GOLIVE-1.1: Bán lẻ tạm tắt, giữ quyền */ or "#/adm-company" or "#/adm-permission" or "#/week-plan-money" /* KHT-6 (D-228 l): quyền xem doanh thu / lãi lỗ – mục ẩn, giữ quyền */)).Should().BeEmpty("mọi mục được cấp trong ma trận (đang bật) đều có dòng quyền – #/menu-assignment (UI-6.12, D-90), #/crm-price-policy (UI-6.4, D-83), #/menu-change-request (UI-6.13, D-91), #/crm-location (UI-6.16, D-97) ẩn nhưng giữ quyền");

                // Kiểm tay các ô đại diện của bảng ROADMAP MENU-5.1 (độc lập với bộ sinh). Cờ: Xem Thêm Sửa Xóa In Xuất Nhập.
                string F(string role, string link) => actual.GetValueOrDefault((role, link), "0000000");
                F("OPS-POS", "#/crm-contract").Should().Be("0000000", "POS không vào hợp đồng");
                F("OPS-POS", "#/crm-reconciliation").Should().Be("1110000");
                F("SAL-CS", "#/log-route").Should().Be("0000000", "CSKH không sửa chuyến");
                F("SAL-CS", "#/crm-order").Should().Be("1000000", "CSKH chỉ xem đơn → không tạo đơn bù");
                F("SAL-CS", "#/log-complaint").Should().Be("1110000");
                F("QA", "#/scm-po").Should().Be("0000000", "QA không lập PO");
                // QA-1.5 (D-190): 3 mục duyệt QA (prod-batch / scm-lot / qc-inspection) + qc-hold là quyền ẩn (Ui6HiddenLinks) – D79 bỏ qua mục ẩn,
                // dòng quyền đến từ UserRole_seed (Menu5PermissionTests kiểm ma trận) và PermissionService vẫn tính (IPermissionService.HiddenKeepRights).
                expected.GetValueOrDefault(("OPS-KIT", "#/prod-batch"), "0000000").Should().Be("1110000", "SX-1.4 (D-191): Mẻ ẩn menu nhưng giữ quyền Bắt đầu / Xong mẻ");
                F("OPS-KIT", "#/prod-book").Should().Be("1000110", "SX-1.4: Sổ sản xuất Xem + In + Xuất");
                F("OPS-KIT", "#/wf-inbox?type=prod-batch").Should().Be("0000000", "bếp không Đạt mẻ tay");
                F("OPS-KIT", "#/wf-inbox?type=qc-inspection").Should().Be("0000000", "bếp không kết luận QC");
                F("OPS-KIT", "#/cost-meal").Should().Be("0000000", "giá vốn không lộ cho bếp");
                F("OPS-WH", "#/scm-inv-balance").Should().Be("1111111", "UI-6.29 (D-110): Tồn kho nhận hợp quyền Lô / Sổ kho S(IX) + Định mức tồn Q");
                F("OPS-WH", "#/wf-inbox?type=scm-lot").Should().Be("0000000", "kho không thả lô");
                F("OPS-WH", "#/scm-po").Should().Be("1000000", "nhân viên kho chỉ xem đơn mua");
                F("OPS-KSTORE", "#/scm-inv-balance").Should().Be("1000110", "KHO-2.1: kho bảo quản xem tồn + lô + sổ kho");
                F("OPS-KSTORE", "#/scm-stockcount").Should().Be("1110110", "KHO-2.1: kho bảo quản kiểm kê kho mình");
                F("OPS-KSTORE", "#/scm-po").Should().Be("0000000", "kho bảo quản không xem đơn mua");
                F("OPS-DRV", "#/log-my-trip").Should().Be("1110000", "GH-2.3 (D-198 f): tài xế – Chuyến của tôi");
                F("OPS-DRV", "#/log-route").Should().Be("0000000", "tài xế không có quyền điều phối");
                F("OPS-DRV", "#/home").Should().Be("1000000", "HOME-1: Trang chủ");
                F("OPS-KIT", "#/log-execution").Should().Be("0000000", "MENU-6.4: Chia suất ở Sổ sản xuất – bếp không xem Sổ giao hàng");
                F("OPS-LOG", "#/log-route").Should().StartWith("1", "điều phối giữ quyền Giao hàng hôm nay");
                F("OPS-SCM", "#/scm-gr").Should().Be("1000000", "người mua không ghi sổ nhập");
                F("OPS-SCM", "#/wf-inbox?type=scm-pm").Should().Be("0000000", "PM-1 (D-180 d): người lập phiếu mua không duyệt");
                F("OPS-SCM-HEAD", "#/wf-inbox?type=scm-pr-l1").Should().Be("0000000", "PM-1: mục duyệt đề nghị mua cũ ẩn + thu quyền");
                F("COO", "#/wf-inbox?type=scm-pm").Should().Be("0000000", "MH-1.9 (D-217 k): chỉ CEO duyệt phiếu mua");
                F("CEO", "#/wf-inbox?type=scm-pm").Should().Be("1010000");
                F("OPS-SCM-HEAD", "#/scm-gr").Should().Be("1110110");
                F("SAL-CON", "#/crm-contract").Should().Be("1111111");
                F("SAL-CON", "#/wf-inbox?type=crm-order").Should().Be("0000000", "SAL-CON không còn duyệt sửa đơn sau chốt");
                F("SAL-HEAD", "#/wf-inbox?type=crm-order").Should().Be("1010000");
                F("SAL-HEAD", "#/crm-order").Should().Be("1111111");
                F("COO", "#/wf-inbox?type=crm-order").Should().Be("1010000");
                F("CEO", "#/wf-inbox?type=crm-contract").Should().Be("1010000");
                F("CEO", "#/wf-inbox?type=menu-recipe").Should().Be("0000000", "CEO không duyệt việc vận hành");
                F("CEO", "#/crm-billing").Should().Be("1000110");
                F("CEO", "#/wf-inbox?type=wf-inbox").Should().Be("1000000", "Tất cả yêu cầu duyệt: chỉ xem");
                F("FIN-ACC", "#/wf-inbox").Should().Be("0000000", "Hộp phê duyệt chung chỉ CEO / CEO-PMO / COO / FIN-IT");
                F("FIN-IT", "#/wf-inbox").Should().Be("1000000");
                F("FIN-ACC", "#/cost-meal").Should().Be("1000110");
                F("FIN-HR", "#/adm-position").Should().Be("1111001", "FIN-HR quản Chức vụ");
                F("FIN-HR", "#/wf-inbox?type=hr-leave").Should().Be("0000000", "ROLE-2 (D-202 h): duyệt nghỉ sang TP nhân sự");
                F("FIN-HR-HEAD", "#/wf-inbox?type=hr-leave").Should().Be("1010000");
                F("FIN-IT", "#/adm-job").Should().Be("1111111");
                F("FIN-IT", "#/int-bot").Should().Be("1110110", "giữ quyền D-71");
                F("OPS-LOG", "#/crm-price-policy").Should().Be("0000000", "giá bán không lộ cho giao vận");
                foreach (string role in roles)
                {
                    F(role, "#/home").Should().Be("1000000", role + " vào Trang chủ (HOME-1)");
                }

                // Menu: 14 nhóm theo thứ tự, Việc của tôi đầu, Phê duyệt thứ 2, Kho / Giá thành có mục. // GOLIVE-1.1: nhóm Bán lẻ (#/group/02c) tạm tắt
                await using var order = new SqlCommand("""
                    SELECT STRING_AGG(MetaLink, ',') WITHIN GROUP (ORDER BY OrderShow) FROM ObjectMenu
                    WHERE IsDeleted = 0 AND IsActive = 1 AND LevelShow = 1 AND (MetaLink LIKE '#/group/%')
                    """, cn, tx);
                (await order.ExecuteScalarAsync() as string).Should().Be("#/group/00,#/group/approve,#/group/01,#/group/02,#/group/03,#/group/04b,#/group/05,#/group/06,#/group/07,#/group/02b,#/group/08,#/group/12,#/group/10"); // MENU-7 (D-212 b): Kế toán (02b) sau Giao vận; Mua hàng (04), Tri thức (13) ẩn; 00 giữ dòng Trang chủ / Giao việc (không lên thanh bên). // MENU-6 (D-201 e): nhóm Nhật ký & Tích hợp (09) tắt – mục vào Quản trị hệ thống (tab Nhật ký hệ thống / Tin nhắn & bot); AI-21 (D-138 a): nhóm Trợ lý AI (14) tắt – mục chuyển vào Điều hành; RETAIL-1 (D-135): Bán lẻ (02c) sau Kế toán – vào nguồn CodeGen ở DEPLOY-SYNC-1; AI-6 (D-133): Tri thức (13) trên Quản trị, Trợ lý AI (14) cuối; ACC-1 (D-131 b): Kế toán sau Kinh doanh; UI-6.40 (D-121): Danh mục hệ thống trên Quản trị; UI-6.27 (D-108): nhóm Giá thành (#/group/05b) ẩn
                // KHO-4.3 (D-185 e): Kho 11 → 6 mục hiện (Kho hôm nay · Kho bảo quản hôm nay · Sơ chế hôm nay · Tồn kho · Chứng từ kho · Tình trạng kho);
                // 6 mã chứng từ kho = tab của Chứng từ kho (MenuTabs) – vẫn IsActive = 1 để giữ quyền, FE không đưa lên thanh bên.
                const string khoTabs = "'#/scm-gr','#/scm-issue','#/scm-transfer','#/scm-stockcount','#/scm-supplier-return','#/scm-disposal'";
                (await CountAsync("SELECT COUNT(*) FROM ObjectMenu c JOIN ObjectMenu p ON p.Id = c.ParentId WHERE p.MetaLink = '#/group/04b' AND c.IsActive = 1 AND c.IsDeleted = 0 AND c.MetaLink NOT IN (" + khoTabs + ")")).Should().Be(6, "KHO-4.3 (D-185 e): Kho 11 → 6 mục");
                (await CountAsync("SELECT COUNT(*) FROM ObjectMenu WHERE MetaLink IN (" + khoTabs + ") AND IsActive = 1 AND IsDeleted = 0")).Should().Be(6, "6 mã chứng từ kho giữ quyền");
                // KHO-5.5 (D-188 b): 3 mã việc kho cũ thành tab của Việc kho hôm nay (giữ IsActive = 1, không lên thanh bên) → menu thấy được: Việc kho hôm nay · Tình trạng kho · Chứng từ kho.
                const string workTabs = "'#/scm-kstore','#/scm-prep','#/scm-wh-status'";
                (await CountAsync("SELECT COUNT(*) FROM ObjectMenu c JOIN ObjectMenu p ON p.Id = c.ParentId WHERE p.MetaLink = '#/group/04b' AND c.IsActive = 1 AND c.IsDeleted = 0 AND c.MetaLink NOT IN (" + khoTabs + "," + workTabs + ")")).Should().Be(3, "KHO-5.5 (D-188 b): Quản lý Kho 6 → 3 mục");
                (await CountAsync("SELECT COUNT(*) FROM ObjectMenu WHERE MetaLink IN (" + workTabs + ") AND IsActive = 1 AND IsDeleted = 0")).Should().Be(3, "3 mã việc kho giữ quyền");
                // Chứng từ kho = hợp quyền Xem 6 mã, chỉ Xem / In / Xuất (QA: Xem Nhận hàng → thấy Chứng từ kho, không Thêm / Sửa).
                (await CountAsync("SELECT COUNT(*) FROM UserRole r JOIN UserGroup g ON g.Id = r.UserGroupId AND g.IsDeleted = 0 JOIN ObjectMenu m ON m.Id = r.ObjectMenuId AND m.IsDeleted = 0 WHERE r.IsDeleted = 0 AND g.Code = 'QA' AND m.MetaLink = '#/scm-docs' AND r.AllowAccess = 1 AND r.AllowAdd = 0 AND r.AllowEdit = 0")).Should().Be(1);
                (await CountAsync("SELECT COUNT(*) FROM ObjectMenu c JOIN ObjectMenu p ON p.Id = c.ParentId WHERE p.MetaLink = '#/group/04b' AND c.IsActive = 1 AND c.IsDeleted = 0")).Should().Be(12, "KHO-3.2 (D-182): − Chờ in tem, + Hủy hàng, + Tình trạng kho; UI-6.29 (D-110): Kho 12 → 5 mục; UI-6.40 (D-121): Kho & vị trí sang Danh mục hệ thống; ACC-5 (D-131 i): + Trả hàng NCC; SCB-1.4 (D-161 c): + Sơ chế hôm nay; KHO-2.2 (D-164 c): + Kho hôm nay; KHO-2.3 (D-164 d): + Chờ in tem; SCB-2.2 (D-164 d): + Kho bảo quản hôm nay; KHO-2.5 (D-164 l): + Chuyển kho");
                (await CountAsync("SELECT COUNT(*) FROM ObjectMenu WHERE MetaLink IN ('#/crm-contact', '#/wf-inbox?type=scm-pr', '#/crm-price-policy', '#/menu-assignment') AND IsActive = 1 AND IsDeleted = 0")).Should().Be(0);
                (await CountAsync("SELECT COUNT(*) FROM ObjectMenu WHERE MetaLink = '#/wf-inbox?type=crm-price-policy' AND IsActive = 1 AND IsDeleted = 0")).Should().Be(1, "UI-6.4: quyền duyệt phụ lục điều chỉnh giá");
            }
            finally
            {
                await tx.RollbackAsync();
            }
        }
    }
}

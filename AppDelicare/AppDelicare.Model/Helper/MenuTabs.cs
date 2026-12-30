namespace AppDelicare.Model.Helper
{
    /// <summary>
    /// MENU-TAB (anh 2026-11-28): mục quyền (ObjectMenu) là <b>tab của một màn</b>, không phải menu – giữ dòng quyền riêng (vd tab Sử dụng &amp; chi phí chỉ CEO / COO / FIN-IT)
    /// nhưng không tính là "màn hình" (số màn của nhóm / người dùng) và tìm kiếm toàn cục hiện "Màn cha › Tab". Khớp FE <c>Store.tabOf</c> (core/store.js).
    /// </summary>
    public static class MenuTabs
    {
        /// <summary>MetaLink của tab → (MetaLink màn cha, tên màn cha).</summary>
        public static readonly IReadOnlyDictionary<string, (string Parent, string ParentName)> ParentOf = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            // AI-21 (D-138 b): tab của Trung tâm Agent.
            ["#/ai-tasks"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-flow"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-agent-log"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-schedule"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-cost"] = ("#/ai-agents", "Vận hành trợ lý"),
            // AI-25.4 (D-143): mục quyền nhận bản tin – nằm dưới Trung tâm Agent ở màn phân quyền (không mở quyền vào Trung tâm Agent).
            ["#/ai-ban-tin-sang"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-ban-tin-chieu"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-ban-tin-kho"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-ban-tin-bep"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-ban-tin-kd"] = ("#/ai-agents", "Vận hành trợ lý"),
            ["#/ai-bao-cao-ngay"] = ("#/ai-agents", "Vận hành trợ lý"), // AI-28.8
            // UI-6.52 (D-139 a) / RPT-1: tab của Bảng điều hành.
            ["#/kpi-daily"] = ("#/dash-exec", "Bảng điều hành"),
            ["#/kpi-monthly"] = ("#/dash-exec", "Bảng điều hành"),
            ["#/cost-meal"] = ("#/dash-exec", "Bảng điều hành"),
            ["#/dash-pl"] = ("#/dash-exec", "Bảng điều hành"),
            // PM-2 (D-183 c, e): bỏ màn Bảng giá NCC – giá NCC làm ở trang Nhà cung cấp / Nguyên liệu; mã quyền giữ (IsActive = 1 để quyền máy chủ
            // + người nhận tin job báo giá tháng còn hiệu lực), không lên thanh bên, không tính là màn.
            ["#/scm-supplier-material"] = ("#/scm-supplier", "Nhà cung cấp"),
            // KHO-4.3 (D-185 d, e): 6 loại chứng từ kho = tab của Chứng từ kho – giữ dòng quyền (IsActive = 1), không lên thanh bên.
            ["#/scm-gr"] = ("#/scm-docs", "Chứng từ kho"),
            ["#/scm-issue"] = ("#/scm-docs", "Chứng từ kho"),
            ["#/scm-transfer"] = ("#/scm-docs", "Chứng từ kho"),
            ["#/scm-stockcount"] = ("#/scm-docs", "Chứng từ kho"),
            ["#/scm-supplier-return"] = ("#/scm-docs", "Chứng từ kho"),
            ["#/scm-disposal"] = ("#/scm-docs", "Chứng từ kho"),
            // KHO-5.5 (D-188 b): 3 màn việc kho cũ = tab của Việc kho hôm nay – giữ dòng quyền (IsActive = 1), không lên thanh bên.
            ["#/scm-kstore"] = ("#/scm-today", "Việc kho hôm nay"),
            ["#/scm-prep"] = ("#/scm-today", "Việc kho hôm nay"),
            ["#/scm-wh-status"] = ("#/scm-today", "Việc kho hôm nay"),
            // QA-1.5 (D-190): 4 màn ghi ATTP cũ = tab của Ghi ATTP hôm nay; Kiểm tra hàng nhập = tab của Sổ ATTP – giữ dòng quyền (IsActive = 1), không lên thanh bên.
            ["#/qc-checklist-result"] = ("#/qc-record", "Ghi ATTP hôm nay"),
            ["#/qc-temperature"] = ("#/qc-record", "Ghi ATTP hôm nay"),
            ["#/qc-cleaning"] = ("#/qc-record", "Ghi ATTP hôm nay"),
            ["#/qc-cleaning-result"] = ("#/qc-record", "Ghi ATTP hôm nay"),
            ["#/qc-inspection"] = ("#/qc-book", "Sổ ATTP"),
            // GH-2.3 (D-198 b): Khay hộp theo khách = tab Khay hộp của Sổ giao hàng – giữ dòng quyền (IsActive = 1), không lên thanh bên.
            ["#/log-packaging-ledger"] = ("#/log-execution", "Sổ giao hàng"),
            // MENU-6 (D-201 c, d): Đối chiếu AMIS = tab của Chốt sổ tháng; Truy cập / Tích hợp / Tính chỉ số = tab của Nhật ký hệ thống;
            // Tin đến / Kênh / Bot / Liên kết chat = tab của Kênh tin nhắn (BOT-OFF-4, D-208 k) – giữ dòng quyền (IsActive = 1), không lên thanh bên (khớp Seeds.Menu6Tabs).
            ["#/acc-amis-recon"] = ("#/acc-period", "Chốt sổ tháng"),
            ["#/acc-amis-code"] = ("#/acc-period", "Chốt sổ tháng"), // MENU-7 (D-212 h): Mã AMIS chỉ còn là tab của Chốt sổ tháng (bỏ thẻ Danh mục)
            ["#/adm-access-log"] = ("#/adm-audit", "Nhật ký hệ thống"),
            ["#/int-log"] = ("#/adm-audit", "Nhật ký hệ thống"),
            ["#/kpi-refresh"] = ("#/adm-audit", "Nhật ký hệ thống"),
            ["#/int-inbound"] = ("#/int-outbound", "Kênh tin nhắn"),
            ["#/int-channel"] = ("#/int-outbound", "Kênh tin nhắn"),
            ["#/int-bot"] = ("#/int-outbound", "Kênh tin nhắn"),
            ["#/int-identity"] = ("#/int-outbound", "Kênh tin nhắn"),
            // MH-1.6 (D-217 c): bỏ mục Đơn mua hàng – đơn mua xem ở Mua hàng (chi tiết phiếu); giữ dòng quyền (vai chỉ có Xem đơn mua vào Mua hàng chế độ chỉ xem đơn).
            ["#/scm-po"] = ("#/scm-purchase", "Mua hàng"),
            // PORTAL-BV-1 (D-234): Bài viết = tab của Nội dung trang khách – mã quyền riêng (vai chỉ có Bài viết vào màn chỉ thấy tab này).
            ["#/sal-portal-article"] = ("#/sal-portal-content", "Nội dung trang khách"),
        };

        public static bool IsTab(string? metaLink) => metaLink != null && ParentOf.ContainsKey(metaLink.Split('?')[0]);
    }
}

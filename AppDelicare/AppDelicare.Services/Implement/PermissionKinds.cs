using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ADM-GRP-1 (D-206): kiểu nhóm quyền suy ra từ mã + khối (không cột) và "mức" dùng để so ma trận chuẩn (PermissionStandard – CodeGen).
    /// Kiểu: ADMIN (Quản trị – FIN-IT) · AGENT (nhóm riêng của agent AGENT_*) · MIRROR (nhóm cũ ROLE-2 giữ làm vai soi agent) ·
    /// HEAD (nhóm cộng thêm của trưởng – dùng kèm nhóm gốc) · FULL (nhóm đủ trong ma trận chuẩn) · MANUAL (admin tạo tay – ngoài ma trận).
    /// PROPOSED – BA/PO CONFIRM: nhóm AGENT_* là kiểu riêng "Nhóm của agent" (mockup chưa có) – chỉ xem, không Ngừng / Xóa.
    /// </summary>
    public static class PermissionKinds
    {
        public const string Admin = "ADMIN", Agent = "AGENT", Mirror = "MIRROR", Head = "HEAD", Full = "FULL", Manual = "MANUAL";
        public const string LegacyBlock = "LEGACY", AgentPrefix = "AGENT_", ApprovalPrefix = "#/wf-inbox?type=";

        public static readonly Dictionary<string, string> Labels = new()
        {
            [Full] = "Nhóm đủ", [Head] = "Cộng thêm", [Mirror] = "Vai soi agent", [Manual] = "Admin cấp tay", [Admin] = "Quản trị", [Agent] = "Nhóm của agent",
        };

        private static readonly HashSet<string> Std = new(PermissionStandard.StandardRoles, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Legacy = new(PermissionStandard.LegacyRoles, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Links = new(PermissionStandard.Links, StringComparer.OrdinalIgnoreCase);

        public static string Of(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return Manual;
            if (string.Equals(code, PermissionStandard.AdminRole, StringComparison.OrdinalIgnoreCase)) return Admin;
            if (code.StartsWith(AgentPrefix, StringComparison.OrdinalIgnoreCase)) return Agent;
            if (Legacy.Contains(code)) return Mirror;
            if (PermissionStandard.HeadBase.ContainsKey(code)) return Head;
            return Std.Contains(code) ? Full : Manual;
        }

        /// <summary>Nhóm có ma trận chuẩn (CodeGen cấp / thu) → có "lệch chuẩn", "Đặt lại theo chuẩn"; không được Xóa hẳn.</summary>
        public static bool HasStandard(string? code) => code != null && Std.Contains(code);

        public static bool IsManaged(string? metaLink) => metaLink != null && Links.Contains(metaLink);

        /// <summary>Mục "Phê duyệt › loại" (D-31). "Tất cả yêu cầu duyệt" (type=wf-inbox) chỉ là màn xem hộp duyệt, không phải loại duyệt.</summary>
        public static bool IsApproval(string? metaLink) => metaLink != null && metaLink.StartsWith(ApprovalPrefix, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(metaLink, ApprovalPrefix + "wf-inbox", StringComparison.OrdinalIgnoreCase);

        public static string? BaseOf(string? code) => code != null && PermissionStandard.HeadBase.TryGetValue(code, out var b) ? b : null;

        /// <summary>Các agent đọc dữ liệu theo quyền Xem của nhóm này (AI-2 Mirror).</summary>
        public static List<string> AgentsOf(string? code)
            => code == null ? [] : [.. PermissionStandard.AgentMirrors.Where(a => string.Equals(a.Mirror, code, StringComparison.OrdinalIgnoreCase)).Select(a => string.Concat(a.Code, " – ", a.Name))];

        /// <summary>7 cờ → chuỗi bit A·Ad·E·D·P·X·I (giống ma trận D79).</summary>
        public static string Bits(UserRole? r)
            => r == null || !r.AllowAccess ? "0000000"
               : string.Concat(B(r.AllowAccess), B(r.AllowAdd), B(r.AllowEdit), B(r.AllowDelete), B(r.AllowPrint), B(r.AllowExport), B(r.AllowImport));

        private static char B(bool v) => v ? '1' : '0';

        /// <summary>Bit chuẩn của nhóm × mục; null khi nhóm không có ma trận chuẩn.</summary>
        public static string? StdBits(string? code, string? metaLink)
        {
            if (!HasStandard(code) || metaLink == null) return null;
            return PermissionStandard.Matrix.TryGetValue(code!, out var m) && m.TryGetValue(metaLink, out var b) ? b : "0000000";
        }

        /// <summary>
        /// Mức hiển thị (5 nút) của một tổ hợp cờ – gần nhất, kể cả tổ hợp tùy chỉnh trong ma trận (vd. 1110000, 1111001):
        /// không Truy cập → Không; có Xóa / Nhập file → Toàn quyền; có Thêm / Sửa → Xem &amp; sửa; có In / Xuất → Xem, in &amp; xuất; còn lại Xem.
        /// Mục duyệt (D-31): Truy cập + Sửa → Được duyệt.
        /// </summary>
        public static string ClassOf(string bits, bool approval)
        {
            if (bits.Length < 7 || bits[0] != '1') return UserRoleLevels.None;
            if (approval) return bits[2] == '1' ? UserRoleLevels.Approve : UserRoleLevels.View;
            if (bits[3] == '1' || bits[6] == '1') return UserRoleLevels.Full;
            if (bits[1] == '1' || bits[2] == '1') return UserRoleLevels.Edit;
            if (bits[4] == '1' || bits[5] == '1') return UserRoleLevels.ViewPrint;
            return UserRoleLevels.View;
        }

        public static string ClassOf(UserRole? r, string? metaLink) => ClassOf(Bits(r), IsApproval(metaLink));
    }
}

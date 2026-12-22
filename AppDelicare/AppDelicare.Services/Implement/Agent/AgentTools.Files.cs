using System.Text.Json;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>
    /// AI-29.3 (D-216 c, j): công cụ tệp cho lõi trợ lý – quyền Xem mục "Trợ lý phân tích tệp" (gateway kiểm mỗi lần gọi); tệp chỉ mở được bằng NGƯỜI HỎI (chủ tệp).
    /// Tham số đều có kiểm – KHÔNG nhận code / SQL / công thức tự do; mọi phép cộng, so sánh, khớp do máy chủ làm. Kết quả đã che dữ liệu cá nhân, cắt dòng (Agent:Files:MaxRowsToModel).
    /// Số hệ thống trong kịch bản đối soát / lãi kiểm thêm quyền màn nguồn của người hỏi (Đối soát suất ăn, Giá vốn &amp; lãi gộp).
    /// </summary>
    public static partial class AgentToolRegistry
    {
        private const string FileDesc = "Mã tệp người dùng đã đính (ma_tep trong ngữ cảnh câu hỏi)";

        /// <summary>Schema có ma_tep bắt buộc.</summary>
        private static string FileSchema(params (string Name, string Type, string Desc)[] props)
            => JsonSerializer.Serialize(new { type = "object", properties = props.ToDictionary(p => p.Name, p => (object)new { type = p.Type, description = p.Desc }), required = new[] { "ma_tep" } });

        private static Guid Asker(AgentToolContext ctx) => ctx.AskingUserId is { } u && u != Guid.Empty ? u : throw new AgentToolException("Công cụ tệp chỉ dùng khi có người hỏi (người tải tệp)");

        private static IAssistantFileService Files(AgentToolContext ctx) => Svc<IAssistantFileService>(ctx);

        private static async Task<object?> Scenario(AgentToolContext ctx, JsonElement a, string scenario)
        {
            var r = await Files(ctx).AnalyzeFor(Asker(ctx), new AssistantFileAnalyzeRequest
            {
                FileId = Str(a, "ma_tep"), Scenario = scenario, Month = Str(a, "thang"), PrevMonth = Str(a, "thang_so_sanh"),
                Map = Str(a, "ghep_khach") is { } m ? m.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && x[0].Length > 0 && x[1].Length > 0)
                    .GroupBy(x => x[0]).ToDictionary(g => g.Key, g => g.First()[1]) : null,
            });
            if (r.ResponseCode != 200 || r.Data == null) throw new AgentToolException(r.ResponseMessage ?? "Không chạy được");
            var d = r.Data;
            return new
            {
                ghi_chu = AssistantFileService.DataNote + " Số do máy chủ tính; mức Chắc chắn do máy chủ gán – không tự nâng mức, không kết luận lỗi của cá nhân.",
                tieu_de = d.Title, mo_dau = d.Lead, luu_y = d.Notes, nguon = d.Source,
                dong = d.Rows.Select(x => new { noi_dung = x.Issue, o = x.Cell, dang_ghi = x.Current, de_xuat = x.Proposed, so_tien = x.Amount, can_cu = x.Basis, muc = x.Level }),
                tong = d.Total?.Amount, chua_giai_thich = d.Unexplained, can_hoi_ghep_khach = d.Asks, co_ban_danh_dau = d.Marked,
            };
        }

        private static IEnumerable<AgentToolDef> FileTools() =>
        [
            new AgentToolDef
            {
                Name = "tep_mo_ta", ScreenId = AssistantFileService.ScreenId, Agents = ["VIVI"],
                Description = "Mô tả tệp Excel / CSV người dùng đính: sheet, dòng tiêu đề, cột (kiểu, vai trò: khách, ngày, số suất, đơn giá, thành tiền…), cột bị che, 5 dòng đầu. Gọi trước khi đọc tệp.",
                InputSchemaJson = FileSchema(("ma_tep", "string", FileDesc)),
                RunAsync = (ctx, a) => Files(ctx).DescribeFor(Asker(ctx), Str(a, "ma_tep")),
            },
            new AgentToolDef
            {
                Name = "tep_lay_dong", ScreenId = AssistantFileService.ScreenId, Agents = ["VIVI"],
                Description = "Lấy các dòng của 1 sheet theo điều kiện trên 1 cột (co = chứa chữ · bang · lon_hon · nho_hon · trong = ô trống). Trả tối đa 40 dòng, kèm số dòng còn lại.",
                InputSchemaJson = FileSchema(("ma_tep", "string", FileDesc), ("sheet", "string", "Tên sheet (trống = sheet chính)"), ("cot", "string", "Chữ cột (A, B…) hoặc tiêu đề cột"),
                    ("phep_so", "string", "co | bang | lon_hon | nho_hon | trong"), ("gia_tri", "string", "Giá trị so sánh (số kiểu 1.234,5 được)")),
                RunAsync = (ctx, a) => Files(ctx).RowsFor(Asker(ctx), Str(a, "ma_tep"), Str(a, "sheet"), Str(a, "cot"), Str(a, "phep_so"), Str(a, "gia_tri"), 0),
            },
            new AgentToolDef
            {
                Name = "tep_tong_nhom", ScreenId = AssistantFileService.ScreenId, Agents = ["VIVI"],
                Description = "Tổng 1 cột số theo nhóm của 1 cột khác (vd thành tiền theo khách) – máy chủ cộng, bỏ dòng tổng của tệp, đếm ô số lưu dạng chữ.",
                InputSchemaJson = FileSchema(("ma_tep", "string", FileDesc), ("sheet", "string", "Tên sheet (trống = sheet chính)"), ("cot_nhom", "string", "Cột nhóm (chữ cột hoặc tiêu đề)"), ("cot_cong", "string", "Cột số cần cộng")),
                RunAsync = (ctx, a) => Files(ctx).GroupFor(Asker(ctx), Str(a, "ma_tep"), Str(a, "sheet"), Str(a, "cot_nhom"), Str(a, "cot_cong")),
            },
            new AgentToolDef
            {
                Name = "tep_kiem_loi", ScreenId = AssistantFileService.ScreenId, Agents = ["VIVI"],
                Description = "Kịch bản 1 – kiểm lỗi trong tệp: công thức lỗi, tổng bỏ sót dòng, công thức khác cùng cột, số gõ đè công thức, số lưu dạng chữ, dòng trùng, tổng không khớp, thành tiền ≠ suất × đơn giá, ngày sai tháng, đơn giá khác đơn hàng. Tạo bản Excel đã đánh dấu.",
                InputSchemaJson = FileSchema(("ma_tep", "string", FileDesc)),
                RunAsync = (ctx, a) => Scenario(ctx, a, AssistantFileService.Loi),
            },
            new AgentToolDef
            {
                Name = "tep_doi_soat_doanh_thu", ScreenId = AssistantFileService.ScreenId, Agents = ["VIVI"],
                Description = "Kịch bản 2 – đối soát doanh thu tệp với Đối soát suất ăn của hệ thống (khách × ngày): tách thiếu / thừa dòng, số suất, đơn giá, đối soát chưa chốt, đơn bù, lỗi cộng; tổng nguyên nhân + chưa giải thích = số lệch. Tên khách gần giống → hỏi người dùng, truyền ghep_khach.",
                InputSchemaJson = FileSchema(("ma_tep", "string", FileDesc), ("thang", "string", "Tháng yyyy-MM (trống = tháng của tệp)"), ("ghep_khach", "string", "Người dùng xác nhận ghép: tên trong tệp=mã khách; cách nhau dấu ;")),
                RunAsync = (ctx, a) => Scenario(ctx, a, AssistantFileService.DoiSoat),
            },
            new AgentToolDef
            {
                Name = "phan_tich_lai_giam", ScreenId = AssistantFileService.ScreenId, Agents = ["VIVI"],
                Description = "Kịch bản 3 – nguyên nhân lãi tăng / giảm giữa 2 tháng (không cần tệp): số suất, giá bán, đơn bù, giá nguyên liệu & định mức, hao hụt, chưa giải thích. Theo ngày chỉ là 'Lãi sau nguyên liệu' (chưa có nhân công, chi phí chung).",
                InputSchemaJson = Schema(("thang", "string", "Tháng yyyy-MM (trống = tháng này)"), ("thang_so_sanh", "string", "Tháng so sánh (trống = tháng trước)"), ("ma_tep", "string", "Tùy chọn – " + FileDesc)),
                RunAsync = (ctx, a) => Scenario(ctx, a, AssistantFileService.Lai),
            },
        ];
    }
}

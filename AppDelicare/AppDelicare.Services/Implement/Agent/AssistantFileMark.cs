using ClosedXML.Excel;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>
    /// AI-29.7 (D-216 h): bản SAO Excel đã đánh dấu – tô ô (đỏ = Chắc chắn, cam = Nghi vấn, xám = Cần hỏi thêm), ghi chú vào ô, thêm sheet "Kết quả kiểm".
    /// Mở từ bản sao trong bộ nhớ → tệp gốc không đổi (test so mã băm); ClosedXML giữ định dạng và công thức gốc. Tệp .csv → dựng sổ mới từ dữ liệu đã đọc.
    /// </summary>
    public static class AssistantFileMark
    {
        public const string ResultSheet = "Kết quả kiểm";

        public static byte[] Build(byte[] original, string ext, XlBook book, List<(string Sheet, List<(int R, int C)> Cells, string Level, string Comment)> marks, List<string> summary)
        {
            using var wb = ext == ".xlsx" ? new XLWorkbook(new MemoryStream([.. original], false)) : FromBook(book);
            foreach (var (sheet, cells, level, comment) in marks)
            {
                if (!wb.TryGetWorksheet(sheet, out var ws)) continue;
                foreach (var (r, c) in cells.Distinct().Take(500))
                {
                    var cell = ws.Cell(r, c);
                    cell.Style.Fill.BackgroundColor = level == FileLevel.Sure ? XLColor.FromHtml("#F8D0CC") : level == FileLevel.Doubt ? XLColor.FromHtml("#FCE3C2") : XLColor.FromHtml("#E6E8E3");
                    string text = comment.Length > 900 ? comment[..899] + "…" : comment;
                    if (cell.HasComment) cell.GetComment().AddNewLine().AddText(text);
                    else cell.CreateComment().AddText(text);
                }
            }
            string name = ResultSheet;
            for (int i = 2; wb.Worksheets.Contains(name); i++) name = $"{ResultSheet} {i}";
            var rs = wb.Worksheets.Add(name);
            int row = 1;
            rs.Cell(row++, 1).Value = "Kết quả kiểm của Trợ lý DELI-CARE – bản sao, tệp gốc không đổi";
            rs.Cell(1, 1).Style.Font.Bold = true;
            foreach (var s in summary) rs.Cell(row++, 1).Value = s;
            row++;
            string[] head = ["Sheet", "Ô", "Mức", "Nội dung (đang ghi · đề xuất · căn cứ)"];
            for (int c = 0; c < head.Length; c++)
            {
                rs.Cell(row, c + 1).Value = head[c];
                rs.Cell(row, c + 1).Style.Font.Bold = true;
                rs.Cell(row, c + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
            }
            row++;
            foreach (var (sheet, cells, level, comment) in marks)
            {
                rs.Cell(row, 1).Value = sheet;
                rs.Cell(row, 2).Value = cells.Count == 0 ? string.Empty : cells.Count == 1 ? Addr(cells[0]) : $"{Addr(cells[0])} … ({cells.Count} ô)";
                rs.Cell(row, 3).Value = level;
                rs.Cell(row, 4).Value = comment;
                row++;
            }
            rs.Column(1).Width = 18;
            rs.Column(2).Width = 16;
            rs.Column(3).Width = 14;
            rs.Column(4).Width = 110;
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static string Addr((int R, int C) x) => AssistantExcel.Letter(x.C) + x.R;

        private static XLWorkbook FromBook(XlBook book)
        {
            var wb = new XLWorkbook();
            foreach (var s in book.Sheets)
            {
                var ws = wb.Worksheets.Add(s.Name.Length == 0 ? "Sheet1" : s.Name[..Math.Min(31, s.Name.Length)]);
                foreach (var x in s.Cells.Values)
                {
                    var c = ws.Cell(x.R, x.C);
                    if (x.Num != null) c.Value = x.Num.Value;
                    else if (x.Date != null) c.Value = x.Date.Value;
                    else c.Value = x.Text ?? x.V?.ToString() ?? string.Empty;
                }
            }
            return wb;
        }
    }
}

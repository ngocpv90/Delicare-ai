using AppDelicare.Services.Implement;
using ClosedXML.Excel;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1: dựng tệp nhập theo bố cục bộ mẫu (tiêu đề dòng 4, ví dụ dòng 5, dữ liệu từ dòng 6). Giá trị theo thứ tự cột trong MasterImportSchema. Dữ liệu [DEMO] tự tạo.</summary>
    internal sealed class MasterImportBook
    {
        public static readonly DateTime GoLive = new(2026, 12, 28);
        private readonly Dictionary<string, List<object?[]>> _rows = [];
        private readonly List<Action<XLWorkbook>> _edits = [];
        public DateTime? Start { get; init; } = GoLive;

        public MasterImportBook Add(string table, params object?[] values)
        {
            if (!_rows.TryGetValue(table, out var list)) _rows[table] = list = [];
            list.Add(values);
            return this;
        }

        /// <summary>Sửa dòng thứ <paramref name="index"/> (từ 0) của bảng.</summary>
        public MasterImportBook Set(string table, int index, string column, object? value)
        {
            int c = Array.FindIndex(MasterImportSchema.ByCode[table].Columns, x => x.Name == column);
            var row = _rows[table][index];
            if (row.Length <= c) _rows[table][index] = row = [.. row, .. new object?[c + 1 - row.Length]];
            row[c] = value;
            return this;
        }

        public MasterImportBook Remove(string table) { _rows.Remove(table); return this; }
        public MasterImportBook Edit(Action<XLWorkbook> edit) { _edits.Add(edit); return this; }

        public byte[] Bytes()
        {
            using var wb = new XLWorkbook();
            var guide = wb.AddWorksheet("HUONG_DAN");
            if (Start is { } s) guide.Cell("C5").Value = s;
            foreach (var table in MasterImportSchema.Tables)
            {
                var ws = wb.AddWorksheet(table.Sheet);
                int check = table.Columns.Length + 1;
                for (int c = 0; c < table.Columns.Length; c++)
                {
                    ws.Cell(4, c + 1).Value = table.Columns[c].Name + (table.Columns[c].Required ? " *" : "");
                    ws.Cell(5, c + 1).Value = "vd";
                }
                ws.Cell(4, check).Value = "Kiểm tra";
                ws.Cell(5, check).Value = "Dòng ví dụ – không nạp";
                var rows = _rows.GetValueOrDefault(table.Code) ?? [];
                for (int r = 0; r < rows.Count; r++)
                {
                    for (int c = 0; c < rows[r].Length; c++)
                    {
                        if (rows[r][c] is { } v) ws.Cell(r + 6, c + 1).Value = Cell(v);
                    }
                }
            }
            foreach (var e in _edits) e(wb);
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static XLCellValue Cell(object v) => v switch
        {
            string s => s, int i => i, decimal d => d, double d => d, DateTime d => d, TimeSpan t => t, _ => throw new ArgumentException(v.GetType().Name),
        };

        // ---- Bộ dữ liệu nhỏ đủ 4 đợt ----

        /// <summary>Đợt 1 đủ bảng bắt buộc.</summary>
        public MasterImportBook Wave1() => this
            .Add("01", "DLC", "[DEMO] Công ty", "Công ty").Add("01", "BEP", "[DEMO] Bếp", "Phòng / bộ phận", "DLC").Add("01", "KHO", "[DEMO] Kho", "Phòng / bộ phận", "DLC")
            .Add("02", "TP", "[DEMO] Trưởng phòng").Add("02", "NV", "[DEMO] Nhân viên")
            .Add("05", "KG", "kg", "kg", 3).Add("05", "CHAI", "chai", "chai", 0).Add("05", "LO", "Lọ", "Lọ", 0)
            .Add("10", "[DEMO] Rau củ").Add("10", "[DEMO] Gia vị")
            .Add("11", "NCC001", "[DEMO] NCC Một", "Rau củ", "0100000001", "0900000001").Add("11", "NCC002", "[DEMO] NCC Hai", "Hàng khô", "0100000002", "0900000002");

        /// <summary>Đợt 2 đủ bảng bắt buộc.</summary>
        public MasterImportBook Wave2() => this
            .Add("03", "NV001", "[DEMO] Người Một", "BEP", "TP", "0910000001", null, "Nam", new DateTime(1990, 1, 2), new DateTime(2024, 5, 1), null, "Có", "Bếp trưởng")
            .Add("03", "NV002", "[DEMO] Người Hai", "KHO", "NV", "0910000002", null, "Nữ", null, null, null, "Không", "Nhân viên kho")
            .Add("04", "XE01", "51C-00001", "Tải nhẹ", 1000, "NV002")
            .Add("06", "THUNG24", "thùng", 24, "CHAI")
            .Add("07", "KHO01", "[DEMO] Kho tổng", "Nguyên liệu", "KHO", "[DEMO] Địa chỉ kho")
            .Add("08", "KHO01", "LANH1", "[DEMO] Khu lạnh", 0, 5)
            .Add("09", "DC01", "[DEMO] Dây chuyền 1", 300, 60, "BEP")
            .Add("12", "MLOP5.4B", "[DEMO] Khoai tây", "[DEMO] Rau củ", "KG", "Mát", "Có", 15, "Có", 7, 10, 5)
            .Add("12", "GV-01", "[DEMO] Nước mắm", "[DEMO] Gia vị", "CHAI", "Khô", "Không", null, "Không")
            .Add("12", "GV-02", "[DEMO] Sa tế", "[DEMO] Gia vị", "LO", "Khô", "Không", null, "Không")
            .Add("14", "[DEMO] Món chính", "DC01");

        /// <summary>Đợt 3 đủ bảng bắt buộc.</summary>
        public MasterImportBook Wave3() => this
            .Add("13", "NCC001", "MLOP5.4B", 20000, "KG", GoLive.AddDays(-3), null, "Có", 10, 1, "T2,T4,T6")
            .Add("13", "NCC002", "GV-01", 720000, "THUNG24", GoLive.AddDays(-3), null, "Có")
            .Add("13", "NCC002", "GV-02", 15000, "LO", GoLive.AddDays(-3), null, "Có")
            .Add("15", "MON001", "[DEMO] Khoai tây xào", "[DEMO] Món chính", 120).Add("15", "MON031", "[DEMO] Khoai sa tế", "[DEMO] Món chính", 120)
            .Add("16", "MON001", "MLOP5.4B", 12, "KG", 15, 0, null, "[DEMO] Gọt vỏ, thái sợi").Add("16", "MON001", "GV-01", 2, "CHAI", null, 0)
            .Add("16", "MON031", "MLOP5.4B", 10, "KG", 15, 5).Add("16", "MON031", "GV-02", 4, "LO", null, 0)
            .Add("17", "KH001", "Doanh nghiệp", "0200000001", "[DEMO] Công ty A", "[DEMO] A", "0920000001", null, "[DEMO] Địa chỉ A", "NV002")
            .Add("17", "KH002", "Cá nhân", "001090000001", "[DEMO] Khách lẻ", null, "0920000002", null, "[DEMO] Địa chỉ B")
            .Add("18", "KH001", "[DEMO] Người Nhận", "Hành chính", "0930000001", null, "Có", "Không", "Có", "Có")
            .Add("19", "KH001", "DG001", "[DEMO] Căng tin A", "[DEMO] Cổng 1", "[DEMO] Người Nhận", "0930000001", new TimeSpan(10, 30, 0), new TimeSpan(11, 30, 0), null, null, "Có")
            .Add("20", "01/2026/HĐ", "KH001", GoLive.AddDays(-10), GoLive.AddDays(-1), GoLive.AddYears(1), "30 ngày", "Số khách nhận", "Không")
            .Add("21", "01/2026/HĐ", "Trưa", 30000).Add("21", "01/2026/HĐ", "Tối", 32000);

        /// <summary>Đợt 4.</summary>
        public MasterImportBook Wave4() => this
            .Add("22", "KHO01", "MLOP5.4B", "Thô / nguyên bao", 50, 20000, "NCC001", GoLive.AddDays(-1), GoLive.AddDays(5))
            .Add("22", "KHO01", "GV-01", "Thô / nguyên bao", 48, 30000, "NCC002")
            .Add("23", "Khay inox", null, 500).Add("23", "Khay inox", "KH001", 200);

        public MasterImportBook All() => Wave1().Wave2().Wave3().Wave4();
    }
}

using System.Security.Cryptography;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1.1: đọc tệp + kiểm tra, chưa ghi gì (AC 3 và phần đọc của NAP-01, 02, 06, 07).</summary>
    public class MasterImportReaderTests
    {
        private static MasterImportFile Read(MasterImportBook book) => MasterImportReader.Read(book.Bytes());

        internal static async Task<MasterImportCheck> CheckAsync(MasterImportBook book, int wave, DatabaseContext? db = null)
        {
            var file = Read(book);
            file.FileError.Should().BeNull();
            using var own = db == null ? new DatabaseContext(new DbContextOptionsBuilder<DatabaseContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, new AppDelicare.Data.Share.CurrentActor(new Microsoft.AspNetCore.Http.HttpContextAccessor())) : null;
            var lookup = await MasterImportLookup.LoadAsync(db ?? own!, wave);
            return new MasterImportChecker(file, lookup, new BusinessRulesOptions(), new MasterImportOptions { InitialLoadEnabled = true }, MasterImportBook.GoLive.AddDays(-2))
                .Run(wave, [.. MasterImportSchema.Tables.Where(t => t.Wave == wave)]);
        }

        private static MasterImportRowModel[] Errors(MasterImportCheck c) => [.. c.Items.Where(i => i.Group == MasterImportGroup.Error)];

        [Fact]
        public async Task Clean_wave_1_has_no_error_and_lists_every_row_as_new()
        {
            var c = await CheckAsync(new MasterImportBook().Wave1(), 1);
            Errors(c).Should().BeEmpty();
            c.TotalRows.Should().Be(12);
            c.Count("ADD").Should().Be(12);
            c.Items.Count(i => i.Group == MasterImportGroup.Add).Should().Be(12);
            c.GoLiveDate.Should().Be(MasterImportBook.GoLive);
        }

        [Fact]
        public void Columns_are_found_by_header_not_by_position()
        {
            var f = Read(new MasterImportBook().Wave1().Edit(wb =>
            {
                var ws = wb.Worksheet("02_ChucVu");
                for (int r = 4; r <= 7; r++) (ws.Cell(r, 1).Value, ws.Cell(r, 2).Value) = (ws.Cell(r, 2).Value, ws.Cell(r, 1).Value);
            }));
            f.FileError.Should().BeNull();
            f.Rows["02"].Select(r => r.Text("Mã chức vụ")).Should().Equal("TP", "NV");
            f.Rows["02"][0].Row.Should().Be(6);
        }

        [Fact]
        public void Missing_or_duplicated_column_rejects_the_whole_file()
        {
            Read(new MasterImportBook().Wave1().Edit(wb => wb.Worksheet("11_NCC").Cell(4, 5).Value = "SĐT")).FileError.Should().Contain("11_NCC").And.Contain("Điện thoại");
            Read(new MasterImportBook().Wave1().Edit(wb => wb.Worksheet("05_DVT").Cell(4, 5).Value = "Mã ĐVT")).FileError.Should().Contain("2 cột cùng tên");
            Read(new MasterImportBook()).FileError.Should().Contain("chưa có dòng dữ liệu");
            MasterImportReader.Read([1, 2, 3, 4]).FileError.Should().Contain("Không mở được tệp");
        }

        [Fact]
        public void Example_row_is_skipped_but_data_typed_there_is_reported()
        {
            Read(new MasterImportBook().Wave1()).Rows["02"].Should().HaveCount(2, "dòng 5 là ví dụ");
            var f = Read(new MasterImportBook().Wave1().Edit(wb => wb.Worksheet("02_ChucVu").Cell(5, 3).Value = "OK"));
            f.Errors.Should().ContainSingle(e => e.Table == "02" && e.Row == 5 && e.Fix!.Contains("dòng 6"));
        }

        [Fact]
        public async Task Ac3_text_price_is_an_error_with_place_and_fix()
        {
            // AC 3: "125.000" gõ dạng chữ → lỗi chỉ đúng dòng, cột, cách sửa; không đọc thành 125.
            var c = await CheckAsync(new MasterImportBook().Wave1().Wave2().Wave3().Set("13", 0, "Đơn giá chưa VAT (đ)", "125.000"), 3);
            var e = Errors(c).Single(x => x.Rule == MasterImportRule.NumberText);
            (e.Table, e.Row, e.Column, e.Value).Should().Be(("13", 6, "Đơn giá chưa VAT (đ)", "125.000"));
            e.Fix.Should().Contain("125000");
            c.Items.Should().NotContain(x => x.Table == "13" && x.Row == 6 && x.Rule == MasterImportRule.Required, "một ô chỉ báo một lỗi");
        }

        [Fact]
        public void Ac3_percent_is_read_as_written()
        {
            // NAP-02: 0,5 = 0,5 %; 15 = 15 %; ô định dạng % của Excel (0,15 hiện 15 %) = 15 %.
            var f = Read(new MasterImportBook().Wave1().Wave2().Set("12", 0, "Hao hụt sơ chế (%)", 0.5).Set("12", 1, "Hao hụt sơ chế (%)", 15).Set("12", 2, "Hao hụt sơ chế (%)", 0.15)
                .Edit(wb => wb.Worksheet("12_NguyenLieu").Cell(8, 7).Style.NumberFormat.Format = "0%"));
            f.Rows["12"].Select(r => r.Number("Hao hụt sơ chế (%)")).Should().Equal(0.5m, 15m, 15m);
        }

        [Fact]
        public async Task Excel_error_missing_duplicate_reference_and_list_are_all_reported()
        {
            var c = await CheckAsync(new MasterImportBook().Wave1().Set("11", 0, "Loại NCC", "Hải sản").Set("11", 1, "Điện thoại", null)
                .Add("01", "BEP", "[DEMO] Bếp trùng", "Tổ", "DLC").Add("01", "TO1", "[DEMO] Tổ", "Tổ", "KHONGCO")
                .Edit(wb => wb.Worksheet("05_DVT").Cell(6, 2).Value = XLError.NoValueAvailable), 1);
            Errors(c).Select(e => (e.Table, e.Row, e.Rule)).Should().BeEquivalentTo(new[]
            {
                ("11", 6, MasterImportRule.NotInList), ("11", 7, MasterImportRule.Required), ("01", 9, MasterImportRule.Duplicate), ("01", 10, MasterImportRule.RefMissing), ("05", 6, MasterImportRule.CellError),
            }.Select(x => (x.Item1, x.Item2, (string?)x.Item3)));
            Errors(c).Should().OnlyContain(e => !string.IsNullOrWhiteSpace(e.Message) && !string.IsNullOrWhiteSpace(e.Fix) && !string.IsNullOrWhiteSpace(e.Column));
        }

        [Fact]
        public async Task Amis_codes_with_dots_and_leading_zero_phones_are_kept()
        {
            // NAP-06: mã AMIS giữ nguyên, kể cả dấu chấm; số 0 đầu của SĐT mất do ô dạng số → báo lỗi, không tự đoán.
            var c = await CheckAsync(new MasterImportBook().Wave1().Set("11", 0, "Mã NCC", "MLOP5.4B").Set("11", 1, "Điện thoại", 900000002), 1);
            c.Table("11")!.Rows[0].Text("Mã NCC").Should().Be("MLOP5.4B");
            Errors(c).Should().ContainSingle(e => e.Table == "11" && e.Row == 7 && e.Column == "Điện thoại");
        }

        [Fact]
        public async Task Unknown_unit_is_an_error_not_a_new_unit()
        {
            // NAP-07: đơn vị lạ không được tự tạo.
            var c = await CheckAsync(new MasterImportBook().Wave1().Wave2().Set("12", 0, "ĐVT kho", "KILO"), 2);
            Errors(c).Should().Contain(e => e.Table == "12" && e.Row == 6 && e.Column == "ĐVT kho" && e.Rule == MasterImportRule.RefMissing);
        }

        [Fact]
        public void Template_in_the_build_is_the_approved_one_and_readable()
        {
            using var stream = typeof(MasterImportService).Assembly.GetManifestResourceStream("AppDelicare.Services.Templates.DELICARE_Mau_nhap_du_lieu_that.xlsx");
            stream.Should().NotBeNull();
            using var ms = new MemoryStream();
            stream!.CopyTo(ms);
            string root = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(root, "docs", "frontend-handoff"))) root = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar))!;
            Convert.ToHexString(SHA256.HashData(ms.ToArray())).Should().Be(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, "docs", "frontend-handoff", "assets", "nhap-du-lieu-goc", "DELICARE_Mau_nhap_du_lieu_that.xlsx")))));
            var f = MasterImportReader.Read(ms.ToArray());
            f.FileError.Should().BeNull();
            f.Errors.Should().BeEmpty("mẫu gốc: dòng 5 là ví dụ, công thức chưa có dữ liệu không phải lỗi");
            f.GoLiveDate.Should().Be(MasterImportBook.GoLive);
            f.Rows.ToDictionary(x => x.Key, x => x.Value.Count).Should().BeEquivalentTo(new Dictionary<string, int> { ["01"] = 17, ["05"] = 19, ["10"] = 15, ["14"] = 8 });
        }
    }
}

#nullable enable
using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;

namespace AppDelicare.Services.Implement
{
    public sealed record AttendanceQrSheet(string Code, string Name, string? AreaName, string Link, int Version, DateTime PrintedAt);

    /// <summary>
    /// ATT-QR-1 (D-158 a): tờ A5 dọc dán tại trạm – "Quét để chấm công", tên + mã trạm, QR lớn (~95 mm), 3 bước hướng dẫn,
    /// "Bật định vị khi chấm", ngày in + lần in. Nhiều trạm → mỗi trạm 1 trang trong cùng PDF. Font Noto Sans nhúng như <see cref="PrintPdfRenderer"/>.
    /// </summary>
    public static class AttendanceQrRenderer
    {
        private static readonly Color Green = new(0x3F, 0x64, 0x20);
        private static readonly Color Muted = new(0x6B, 0x72, 0x80);

        public static byte[] ToPdf(IReadOnlyList<AttendanceQrSheet> sheets)
        {
            PdfFontResolver.EnsureRegistered();
            var document = new Document();
            document.Info.Title = sheets.Count == 1 ? "QR chấm công " + sheets[0].Code : $"QR chấm công ({sheets.Count} trạm)";
            document.Info.Author = "DELICARE";
            var normal = document.Styles[StyleNames.Normal]!;
            normal.Font.Name = PdfFontResolver.FamilyName;
            normal.Font.Size = 11;
            var temp = new List<string>();
            try
            {
                foreach (var s in sheets)
                {
                    string bmp = Path.Combine(Path.GetTempPath(), "delicare-attqr-" + Guid.NewGuid().ToString("N") + ".bmp");
                    File.WriteAllBytes(bmp, QrCodeRenderer.Bmp(s.Link, 8));
                    temp.Add(bmp);
                    Write(document.AddSection(), s, bmp);
                }
                var renderer = new PdfDocumentRenderer { Document = document };
                renderer.RenderDocument();
                using var stream = new MemoryStream();
                renderer.PdfDocument.Save(stream, false);
                return stream.ToArray();
            }
            finally
            {
                foreach (string f in temp)
                {
                    try { File.Delete(f); } catch (IOException) { /* tệp tạm */ }
                }
            }
        }

        private static Paragraph P(Section s, string text, double size, bool bold = false, Color? color = null, ParagraphAlignment align = ParagraphAlignment.Center, double after = 2)
        {
            var p = s.AddParagraph();
            p.Format.Alignment = align;
            p.Format.Font.Size = size;
            p.Format.Font.Bold = bold;
            p.Format.SpaceAfter = Unit.FromMillimeter(after);
            if (color is { } c)
            {
                p.Format.Font.Color = c;
            }
            p.AddText(text);
            return p;
        }

        private static void Write(Section s, AttendanceQrSheet sheet, string bmp)
        {
            s.PageSetup.PageWidth = Unit.FromMillimeter(148);
            s.PageSetup.PageHeight = Unit.FromMillimeter(210);
            s.PageSetup.LeftMargin = s.PageSetup.RightMargin = Unit.FromMillimeter(12);
            s.PageSetup.TopMargin = s.PageSetup.BottomMargin = Unit.FromMillimeter(10);
            P(s, "DELI-CARE", 10, true, Green, after: 1);
            P(s, "QUÉT ĐỂ CHẤM CÔNG", 22, true, after: 1);
            P(s, sheet.Name, 15, true, Green, after: 0.5);
            P(s, "Mã trạm " + sheet.Code + (string.IsNullOrWhiteSpace(sheet.AreaName) ? string.Empty : " · " + sheet.AreaName), 10, false, Muted, after: 3);
            var qp = s.AddParagraph();
            qp.Format.Alignment = ParagraphAlignment.Center;
            qp.Format.SpaceAfter = Unit.FromMillimeter(3);
            var img = qp.AddImage(bmp);
            img.Width = Unit.FromMillimeter(92);
            img.LockAspectRatio = true;
            P(s, "1. Mở camera điện thoại, hướng vào mã", 11, align: ParagraphAlignment.Left, after: 1);
            P(s, "2. Chạm vào đường link hiện ra để mở trang chấm công", 11, align: ParagraphAlignment.Left, after: 1);
            P(s, "3. Bấm nút lớn Vào ca / Ra ca", 11, align: ParagraphAlignment.Left, after: 3);
            P(s, "Bật định vị khi chấm – thiếu vị trí sẽ chờ quản lý xác nhận", 10, true, new Color(0x8A, 0x5A, 0x00), after: 3);
            P(s, $"In ngày {sheet.PrintedAt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} · lần in {sheet.Version} · tờ mất / rách: báo quản lý in mã mới", 8, false, Muted, after: 0);
        }
    }
}

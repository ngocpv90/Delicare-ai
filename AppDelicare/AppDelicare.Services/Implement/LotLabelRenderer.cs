#nullable enable
using System.Globalization;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// LOT-TAG-1 (D-152 c): tem lô in máy in nhiệt – mỗi tem 1 trang <see cref="LotLabelOptions.WidthMm"/> × <see cref="LotLabelOptions.HeightMm"/> (mặc định 50 × 30 mm).
    /// Bên trái: QR (≥ 15 mm, link &lt;BaseUrl&gt;/l/&lt;mã lô&gt;) + mã lô bằng chữ (gõ tay được khi QR mờ).
    /// Bên phải: tên + mã NL, NCC, ngày nhận, HSD chữ lớn, khối lượng / kiện, vùng bảo quản (khung màu: Mát xanh · Đông tím · Khô cam), kệ gợi ý,
    /// "ƯU TIÊN DÙNG TRƯỚC" khi lô nhận có điều kiện. Dùng cùng font Noto Sans nhúng + ảnh QR BMP tạm như <see cref="PrintPdfRenderer"/>.
    /// </summary>
    public static class LotLabelRenderer
    {
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        public static Color ZoneColor(string? storageType) => (storageType ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "CHILLED" or "COLD" or "COOL" => new Color(0x1E, 0x88, 0xE5),
            "FROZEN" => new Color(0x5E, 0x35, 0xB1),
            _ => new Color(0xEF, 0x6C, 0x00),
        };

        public static string ZoneName(string? storageType) => (storageType ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "CHILLED" or "COLD" or "COOL" => "MÁT",
            "FROZEN" => "ĐÔNG",
            _ => "KHÔ",
        };

        /// <summary>
        /// XNK-1.6 (D-218 n): số tem điền sẵn = số kiện của lô lúc nhập. Hàng đóng gói / đếm (đơn vị mua là bao, thùng, chai…) → mỗi đơn vị một kiện (làm tròn lên);
        /// hàng cân đã biết số / kiện (thẻ [KIEN:x] của lô) → số nhận ÷ số / kiện; còn lại (hàng cân chưa biết kiện) → 1. Trong khoảng 1 … <paramref name="max"/>; người dùng sửa được.
        /// </summary>
        public static int PackCount(decimal quantity, bool weigh, decimal? packSize, int max)
        {
            decimal n = quantity <= 0 ? 1m
                : packSize is > 0 ? Math.Ceiling(quantity / packSize.Value)
                : !weigh ? Math.Ceiling(quantity)
                : 1m;
            return (int)Math.Clamp(n, 1m, Math.Max(1, max));
        }

        public static byte[] ToPdf(IReadOnlyList<LotLabelModel> labels, LotLabelOptions options)
        {
            PdfFontResolver.EnsureRegistered();
            double w = Math.Clamp(options.WidthMm, 30, 150), h = Math.Clamp(options.HeightMm, 20, 150);
            double qrMm = Math.Clamp(options.QrMm, 15, Math.Min(h - 4, w / 2));
            var document = new Document();
            document.Info.Title = labels.Count == 1 ? "Tem lô " + labels[0].LotNumber : $"Tem lô ({labels.Count} tem)";
            document.Info.Author = "DELICARE";
            var normal = document.Styles[StyleNames.Normal]!;
            normal.Font.Name = PdfFontResolver.FamilyName;
            normal.Font.Size = 5.5;
            normal.ParagraphFormat.SpaceAfter = 0;
            normal.ParagraphFormat.SpaceBefore = 0;
            var tempFiles = new List<string>();
            var qrCache = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                foreach (var label in labels)
                {
                    if (!qrCache.TryGetValue(label.Link, out string? bmp))
                    {
                        bmp = Path.Combine(Path.GetTempPath(), "delicare-lot-" + Guid.NewGuid().ToString("N") + ".bmp");
                        File.WriteAllBytes(bmp, QrCodeRenderer.Bmp(label.Link, 6));
                        tempFiles.Add(bmp);
                        qrCache[label.Link] = bmp;
                    }
                    WriteLabel(document.AddSection(), label, w, h, qrMm, bmp);
                }
                var renderer = new PdfDocumentRenderer { Document = document };
                renderer.RenderDocument();
                using var stream = new MemoryStream();
                renderer.PdfDocument.Save(stream, false);
                return stream.ToArray();
            }
            finally
            {
                foreach (string f in tempFiles)
                {
                    try { File.Delete(f); } catch (IOException) { /* tệp tạm – bỏ qua */ }
                }
            }
        }

        private static string Cut(string? text, int max)
        {
            string t = (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
            return t.Length <= max ? t : t[..(max - 1)].TrimEnd() + "…";
        }

        private static Paragraph Line(Cell cell, string text, double size, bool bold = false, Color? color = null)
        {
            var p = cell.AddParagraph();
            p.Format.Font.Size = size;
            p.Format.Font.Bold = bold;
            if (color is { } c)
            {
                p.Format.Font.Color = c;
            }
            p.AddText(text);
            return p;
        }

        private static void WriteLabel(Section s, LotLabelModel label, double w, double h, double qrMm, string bmp)
        {
            const double margin = 1.2;
            s.PageSetup.Orientation = Orientation.Portrait;
            s.PageSetup.PageWidth = Unit.FromMillimeter(w);
            s.PageSetup.PageHeight = Unit.FromMillimeter(h);
            s.PageSetup.LeftMargin = s.PageSetup.RightMargin = s.PageSetup.TopMargin = s.PageSetup.BottomMargin = Unit.FromMillimeter(margin);
            s.PageSetup.HeaderDistance = s.PageSetup.FooterDistance = Unit.FromMillimeter(0);
            var zone = ZoneColor(label.StorageType);
            double inner = w - 2 * margin;
            double left = qrMm + 1.4;

            var table = s.AddTable();
            table.LeftPadding = table.RightPadding = Unit.FromMillimeter(0.6);
            table.TopPadding = table.BottomPadding = Unit.FromMillimeter(0.3);
            table.Borders.Color = zone;
            table.Borders.Width = 1.6;
            table.Borders.Visible = false;
            table.AddColumn(Unit.FromMillimeter(left));
            table.AddColumn(Unit.FromMillimeter(inner - left));
            var row = table.AddRow();
            row.Height = Unit.FromMillimeter(h - 2 * margin - 0.6);
            row.HeightRule = RowHeightRule.Exactly;
            foreach (var edge in new[] { row.Borders.Top, row.Borders.Bottom })
            {
                edge.Visible = true;
                edge.Color = zone;
                edge.Width = 1.6;
            }
            row.Cells[0].Borders.Left.Visible = true;
            row.Cells[0].Borders.Left.Color = zone;
            row.Cells[0].Borders.Left.Width = 1.6;
            row.Cells[1].Borders.Right.Visible = true;
            row.Cells[1].Borders.Right.Color = zone;
            row.Cells[1].Borders.Right.Width = 1.6;

            // Cột trái: QR + mã lô + vùng.
            var qrCell = row.Cells[0];
            qrCell.VerticalAlignment = VerticalAlignment.Center;
            var qp = qrCell.AddParagraph();
            qp.Format.Alignment = ParagraphAlignment.Center;
            var img = qp.AddImage(bmp);
            img.Width = Unit.FromMillimeter(qrMm);
            img.LockAspectRatio = true;
            var code = Line(qrCell, label.LotNumber, 5.2, bold: true);
            code.Format.Alignment = ParagraphAlignment.Center;
            var zp = Line(qrCell, ZoneName(label.StorageType), 6, bold: true, color: zone);
            zp.Format.Alignment = ParagraphAlignment.Center;

            // Cột phải: thông tin.
            var info = row.Cells[1];
            info.VerticalAlignment = VerticalAlignment.Top;
            Line(info, Cut(label.IngredientName, 44), 6.6, bold: true);
            Line(info, Cut(string.Join(" · ", new[] { label.IngredientCode, label.SupplierName }.Where(x => !string.IsNullOrWhiteSpace(x))), 48), 5);
            if (label.ReceivedDate is { } rd)
            {
                Line(info, "Nhận: " + rd.ToString("dd/MM/yyyy", Vi), 5);
            }
            var hsd = Line(info, "HSD " + (label.ExpiryDate is { } ed ? ed.ToString("dd/MM/yyyy", Vi) : "—"), 9.5, bold: true);
            hsd.Format.SpaceBefore = Unit.FromMillimeter(0.4);
            if (!string.IsNullOrWhiteSpace(label.OpenPackText))
            {
                Line(info, Cut(label.OpenPackText, 30), 6, bold: true, color: new Color(0xC6, 0x28, 0x28));
            }
            else if (!string.IsNullOrWhiteSpace(label.QuantityText))
            {
                Line(info, Cut(label.QuantityText, 30), 5.5, bold: true);
            }
            if (!string.IsNullOrWhiteSpace(label.LocationName))
            {
                Line(info, "Kệ: " + Cut(label.LocationName, 32), 5);
            }
            if (label.UseFirst)
            {
                Line(info, "ƯU TIÊN DÙNG TRƯỚC", 6, bold: true, color: new Color(0xC6, 0x28, 0x28));
            }
            if (label.Copies > 1)
            {
                var n = Line(info, $"Kiện {label.CopyNo}/{label.Copies}", 4.8);
                n.Format.Font.Color = new Color(0x60, 0x6B, 0x70);
            }
        }
    }
}

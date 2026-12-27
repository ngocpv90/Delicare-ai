using System.Text.RegularExpressions;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NLC-3 (D-229 d): Excel thực đơn tuần nhiều lựa chọn theo dạng tệp thực đơn đang dùng – mỗi bữa một sheet (Sáng · Trưa · Tối · Đêm);
    /// cột Thứ · Món · Lựa chọn 1 … 5 (trưa, tối: Menu chính · Menu phụ 1 · Menu phụ 2); mỗi thứ một nhóm dòng (sáng, đêm: Món chính · Món kèm · Đồ uống).
    /// Xuất: ô menu phụ đang theo menu chính để trống. Nhập: ô trống = giữ nguyên (menu phụ để trống = như menu chính); ô Thứ trống / gộp = thứ của dòng trên;
    /// tên món khớp danh mục (không phân biệt dấu / hoa thường) hoặc mã món; xem trước rồi mới ghi; chỉ chạm đúng lựa chọn của từng cột (D-229 f).
    /// PROPOSED – BA/PO CONFIRM: bố cục theo mô tả "cột Món, Lựa chọn 1 … 5, các thứ" (ROADMAP NLC-3) – chưa đối chiếu được tệp gốc (GAP-NLC-02).
    /// </summary>
    public partial class MenuService
    {
        private static readonly string[] DowLong = ["Thứ 2", "Thứ 3", "Thứ 4", "Thứ 5", "Thứ 6", "Thứ 7", "Chủ nhật"];

        private async Task<byte[]> LcExportAsync(MenuWeekModel w)
        {
            using var wb = new XLWorkbook();
            var head = XLColor.FromHtml("#91AF42");
            foreach (var meal in w.ListMeal)
            {
                string mt = meal.MealType!;
                var ws = wb.Worksheets.Add(MealName(mt));
                int maxOpt = MaxOptionsOf(mt);
                ws.Cell(1, 1).Value = "Thứ";
                ws.Cell(1, 2).Value = "Món";
                for (int o = 1; o <= maxOpt; o++)
                {
                    ws.Cell(1, 2 + o).Value = OptionName(mt, o);
                }
                ws.Range(1, 1, 1, 2 + maxOpt).Style.Font.SetBold().Fill.SetBackgroundColor(head).Font.SetFontColor(XLColor.White);
                var rows = (LcSlots.GetValueOrDefault(mt) ?? []).Select(s => (s.No, s.Label)).ToList();
                // Món thêm (≥ 10) đang có trong tuần – thêm dòng "Món thêm n".
                int extras = meal.ListOption.SelectMany(o => o.ListRow).Where(x => x.RowNo >= ExtraSlot).Select(x => x.RowNo).Distinct().Count();
                for (int i = 0; i < extras; i++)
                {
                    rows.Add((ExtraSlot + i, $"Món thêm {i + 1}"));
                }
                if (IsChoiceMeal(mt))
                {
                    rows.Add((DrinkSlot, "Đồ uống"));
                }
                int r = 2;
                for (int day = 1; day <= 7; day++)
                {
                    int top = r;
                    var extraNos = meal.ListOption.SelectMany(o => o.ListRow).Where(x => x.RowNo >= ExtraSlot).Select(x => x.RowNo).Distinct().OrderBy(x => x).ToList();
                    foreach (var (no, label) in rows)
                    {
                        ws.Cell(r, 1).Value = $"{DowLong[day - 1]} {w.ListDate[day - 1]:dd/MM}";
                        ws.Cell(r, 2).Value = label;
                        if (no == DrinkSlot)
                        {
                            ws.Cell(r, 3).Value = meal.DrinkRow?.ListCell.ElementAtOrDefault(day - 1)?.DishName ?? string.Empty;
                        }
                        else
                        {
                            int real = no >= ExtraSlot ? extraNos.ElementAtOrDefault(no - ExtraSlot) : no;
                            foreach (var o in meal.ListOption)
                            {
                                var c = o.ListRow.FirstOrDefault(x => x.RowNo == real)?.ListCell.ElementAtOrDefault(day - 1);
                                if (c?.DishName != null && !c.Inherited)
                                {
                                    ws.Cell(r, 2 + o.OptionNo).Value = c.DishName;
                                }
                            }
                        }
                        r++;
                    }
                    ws.Range(top, 1, r - 1, 2 + maxOpt).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                }
                ws.Cell(r + 1, 1).Value = IsChoiceMeal(mt)
                    ? "Mỗi cột một lựa chọn. Đồ uống ghi một lần ở cột Lựa chọn 1 – áp cho mọi lựa chọn trong ngày. Món kèm được để trống. Ô trống khi nhập = giữ món đang có."
                    : "Menu phụ chỉ ghi món khác menu chính – ô trống = như menu chính. Ô trống khi nhập = giữ món đang có.";
                ws.Column(1).Width = 16;
                ws.Column(2).Width = 16;
                ws.Columns(3, 2 + maxOpt).Width = 28;
                ws.SheetView.FreezeRows(1);
            }
            var ls = wb.Worksheets.Add("Danh mục món");
            string[] h2 = ["Mã món", "Tên món", "Nhóm món"];
            for (int i = 0; i < h2.Length; i++)
            {
                ls.Cell(1, i + 1).Value = h2[i];
            }
            ls.Range(1, 1, 1, h2.Length).Style.Font.SetBold().Fill.SetBackgroundColor(head).Font.SetFontColor(XLColor.White);
            var db = _unitOfWork.DbContext;
            var dishes = await (from d in db.Dish.AsNoTracking()
                                join c in db.DishCategory.AsNoTracking() on (d.DishCategoryId ?? d.CategoryId) equals c.Id into cj
                                from c in cj.DefaultIfEmpty()
                                where !d.IsDeleted && (d.Status == null || d.Status == "Active") && (d.Code == null || !d.Code.StartsWith(PackagingNormService.DishPrefix))
                                orderby c.Name, d.Name
                                select new { d.Code, d.Name, Cat = c == null ? null : c.Name }).ToListAsync();
            int r2 = 2;
            foreach (var d in dishes)
            {
                ls.Cell(r2, 1).Value = d.Code;
                ls.Cell(r2, 2).Value = d.Name;
                ls.Cell(r2, 3).Value = d.Cat;
                r2++;
            }
            ls.Columns(1, 3).AdjustToContents();
            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            return stream.ToArray();
        }

        /// <summary>Số lựa chọn của tiêu đề cột: "Lựa chọn 3" / "LC 3" / "3" → 3; "Menu chính" → 1; "Menu phụ 2" → 3. Không nhận → 0.</summary>
        internal static int LcOptionOfHeader(string meal, string header)
        {
            string h = NormName(header);
            if (h.Length == 0)
            {
                return 0;
            }
            if (h is "menu chinh" or "chinh")
            {
                return 1;
            }
            var num = Regex.Match(h, @"(\d+)");
            if (!num.Success)
            {
                return 0;
            }
            int n = int.Parse(num.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            int opt = h.Contains("phu") ? n + 1 : n;
            return opt >= 1 && opt <= MaxOptionsOf(meal) ? opt : 0;
        }

        /// <summary>Dòng của nhãn cột Món: theo nhãn vị trí (Món chính 1, Món kèm, Canh…), đồ uống / sữa → đồ uống cả ngày, "Món thêm" → dòng thêm. 0 = không nhận.</summary>
        internal static int LcSlotOfLabel(string meal, string label, ref int extra)
        {
            string l = NormName(label);
            if (l.Length == 0)
            {
                return 0;
            }
            if (IsChoiceMeal(meal) && (l.StartsWith("do uong") || l.StartsWith("sua") || l == "nuoc"))
            {
                return DrinkSlot;
            }
            if (l.StartsWith("mon them"))
            {
                return ExtraSlot + extra++;
            }
            foreach (var s in LcSlots.GetValueOrDefault(meal) ?? [])
            {
                if (NormName(s.Label) == l)
                {
                    return s.No;
                }
            }
            // Nhãn ngắn của tệp thật: "Chính 1", "Phụ", "Rau", "Canh", "Cơm", "Tráng miệng", "Kèm", "Món chính".
            foreach (var s in LcSlots.GetValueOrDefault(meal) ?? [])
            {
                string sl = NormName(s.Label).Replace("mon ", string.Empty);
                if (sl == l.Replace("mon ", string.Empty) || (s.No == 1 && l is "mon chinh" or "chinh"))
                {
                    return s.No;
                }
            }
            return 0;
        }

        private static int LcDayOf(string text)
        {
            string t = NormName(text);
            if (t.StartsWith("chu nhat") || t.StartsWith("cn"))
            {
                return 7;
            }
            var m = Regex.Match(t, @"^(?:thu|t)\s*([2-7])");
            return m.Success ? m.Groups[1].Value[0] - '1' : 0;
        }

        private async Task<IResult<MenuImportModel>> LcImportAsync(AppDelicare.Model.Entity.Menu menu, XLWorkbook wb, bool apply)
        {
            var db = _unitOfWork.DbContext;
            var dishes = await db.Dish.AsNoTracking().Where(d => !d.IsDeleted && (d.Status == null || d.Status == "Active") && (d.Code == null || !d.Code.StartsWith(PackagingNormService.DishPrefix)))
                .Select(d => new { d.Id, d.Code, d.Name }).ToListAsync();
            var byCode = dishes.Where(d => d.Code != null).GroupBy(d => d.Code!.Trim().ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());
            var byName = dishes.GroupBy(d => NormName(d.Name)).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());
            int locked = LockedDaysOf(OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today));
            var noServe = NoServeOf(menu);
            var model = new MenuImportModel { MenuId = menu.Id };
            bool any = false;
            foreach (var ws in wb.Worksheets)
            {
                string? meal = MenuSetRules.Meals.FirstOrDefault(m => NormName(MealName(m)) == NormName(ws.Name) || NormName("bữa " + MealName(m)) == NormName(ws.Name));
                if (meal == null)
                {
                    continue;
                }
                // Tiêu đề: dòng đầu có ô "Món"; cột lựa chọn = các cột sau có tiêu đề nhận được.
                int hr = Enumerable.Range(1, 5).FirstOrDefault(r => ws.Row(r).CellsUsed().Any(c => NormName(c.GetString()) == "mon"));
                if (hr == 0)
                {
                    continue;
                }
                var cells = ws.Row(hr).CellsUsed().ToList();
                int dishCol = cells.First(c => NormName(c.GetString()) == "mon").Address.ColumnNumber;
                int dayCol = cells.FirstOrDefault(c => NormName(c.GetString()) is "thu" or "ngay")?.Address.ColumnNumber ?? 1;
                var optCols = cells.Where(c => c.Address.ColumnNumber > dishCol).Select(c => (Col: c.Address.ColumnNumber, Opt: LcOptionOfHeader(meal, c.GetString()))).Where(x => x.Opt > 0).ToList();
                if (optCols.Count == 0)
                {
                    continue;
                }
                any = true;
                int last = ws.LastRowUsed()?.RowNumber() ?? hr, day = 0, extra = 0;
                for (int r = hr + 1; r <= last; r++)
                {
                    int d = LcDayOf(ws.Cell(r, dayCol).GetString());
                    if (d > 0 && d != day)
                    {
                        day = d;
                        extra = 0;
                    }
                    if (day == 0)
                    {
                        continue;
                    }
                    string label = ws.Cell(r, dishCol).GetString();
                    int slot = LcSlotOfLabel(meal, label, ref extra);
                    if (slot == 0)
                    {
                        continue;
                    }
                    foreach (var (col, opt) in optCols)
                    {
                        string text = ws.Cell(r, col).GetString().Trim();
                        if (text.Length == 0 || (slot == DrinkSlot && opt != optCols[0].Opt))
                        {
                            continue;
                        }
                        var cell = new MenuImportCellModel { Key = $"{ws.Name}|{r}|{col}", Row = r, MealType = meal, OptionNo = slot == DrinkSlot ? 1 : opt, Day = day, Category = label.Trim(), Text = text };
                        string code = Regex.Match(text, @"^\s*([A-Za-z]{1,6}-\d+)").Groups[1].Value.ToUpperInvariant();
                        var hit = code.Length > 0 && byCode.TryGetValue(code, out var bc) ? bc : byName.TryGetValue(NormName(text.Split('·').Last()), out var bn) ? bn : null;
                        if (hit == null)
                        {
                            cell.Error = ConstantHelper.Message.MenuImportDishNotFound;
                        }
                        else if (day <= locked)
                        {
                            cell.Error = ConstantHelper.Message.MenuImportDayLocked;
                        }
                        else if (noServe.Contains(NoServeKey(day, meal)))
                        {
                            cell.Error = ConstantHelper.Message.MenuImportNoServe;
                        }
                        else
                        {
                            cell.DishId = hit.Id;
                            cell.DishName = hit.Name;
                            cell.SetCode = slot.ToString(System.Globalization.CultureInfo.InvariantCulture); // vị trí dòng – dùng khi ghi
                        }
                        model.ListCell.Add(cell);
                    }
                }
            }
            if (!any)
            {
                return Result<MenuImportModel>.Fail(ConstantHelper.Message.MenuImportLcInvalid);
            }
            model.Matched = model.ListCell.Count(c => c.Error == null);
            model.Unmatched = model.ListCell.Count - model.Matched;
            if (apply && model.Matched > 0)
            {
                using var tran = await _unitOfWork.OpenTransaction();
                try
                {
                    foreach (var c in model.ListCell.Where(c => c.Error == null))
                    {
                        await LcSetDishAsync(menu.Id, c.MealType!, c.OptionNo, int.Parse(c.SetCode!, System.Globalization.CultureInfo.InvariantCulture), c.Day, c.DishId);
                        model.Written++;
                    }
                    _unitOfWork.CommitTransaction();
                }
                catch
                {
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            return Result<MenuImportModel>.Success(model, apply ? string.Format(ConstantHelper.Message.MenuImportSetApplied, model.Written, model.Unmatched) : string.Format(ConstantHelper.Message.MenuImportSetPreview, model.Matched, model.Unmatched));
        }
    }
}

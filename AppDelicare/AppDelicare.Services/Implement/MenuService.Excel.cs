using System.Globalization;
using System.Text;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MENU-SET-2 (D-207 c – thay mẫu theo món của UI-6.11): mẫu sheet "1. Menu" theo mã menu (Bữa · Mã bữa · T2…CN) → tải lên:
    /// khớp tên món với danh mục (không phân biệt dấu / hoa thường), món không khớp báo đỏ + gợi ý món gần giống; xem trước rồi mới ghi (chỉ thực đơn Nháp).
    /// </summary>
    public partial class MenuService
    {
        private const string MenuSheet = "1. Menu";

        public static string NormName(string? s)
        {
            if (string.IsNullOrWhiteSpace(s))
            {
                return string.Empty;
            }
            var sb = new StringBuilder();
            foreach (char c in s.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(char.IsWhiteSpace(c) ? ' ' : c);
                }
            }
            return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>
        /// MENU-SET-2 (D-207 c): mẫu Excel thực đơn tuần theo <b>mã menu</b> – sheet "1. Menu": Bữa · Mã bữa · T2…CN (mỗi ô "MS-00012 · Tên menu");
        /// sheet "2. Menu món ăn": menu đang dùng để tra mã (mã · tên · bữa gắn · giá NL / suất).
        /// </summary>
        public async Task<IResult<byte[]>> ExportWeekTemplate(MenuWeekRequest request)
        {
            try
            {
                var w = await BuildWeekAsync(OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7)));
                if (w.BuildMode == ModeLc)
                {
                    return Result<byte[]>.Success(await LcExportAsync(w), ConstantHelper.Message.GetAllSuccessfully); // NLC-3: dạng tệp nhiều lựa chọn
                }
                using var wb = new XLWorkbook();
                var ws = wb.Worksheets.Add(MenuSheet);
                string[] head = ["Bữa", "Mã bữa", "T2", "T3", "T4", "T5", "T6", "T7", "CN"];
                for (int i = 0; i < head.Length; i++)
                {
                    ws.Cell(1, i + 1).Value = i >= 2 ? $"{head[i]} {w.ListDate[i - 2]:dd/MM}" : head[i];
                }
                ws.Range(1, 1, 1, head.Length).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#91AF42")).Font.SetFontColor(XLColor.White);
                int r = 2;
                foreach (string meal in MenuSetRules.Meals)
                {
                    ws.Cell(r, 1).Value = MealName(meal);
                    ws.Cell(r, 2).Value = meal;
                    for (int d = 1; d <= 7; d++)
                    {
                        var c = w.ListSetCell.FirstOrDefault(x => x.MealType == meal && x.Day == d);
                        ws.Cell(r, 2 + d).Value = c?.SetCode != null ? $"{c.SetCode} · {c.SetName}" : string.Empty;
                    }
                    r++;
                }
                ws.Cell(r + 1, 1).Value = "Mỗi ô ghi mã menu (VD MS-00012) – tên sau dấu · chỉ để đọc; tra mã ở sheet \"2. Menu món ăn\". Ô trống = giữ menu đang có.";
                ws.Columns(1, 2).Width = 10;
                ws.Columns(3, 9).Width = 30;
                var ls = wb.Worksheets.Add("2. Menu món ăn");
                string[] h2 = ["Mã menu", "Tên menu", "Bữa gắn", "Giá NL / suất", "Các món"];
                for (int i = 0; i < h2.Length; i++)
                {
                    ls.Cell(1, i + 1).Value = h2[i];
                }
                ls.Range(1, 1, 1, h2.Length).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#91AF42")).Font.SetFontColor(XLColor.White);
                int r2 = 2;
                foreach (var s in (await SetCandidatesAsync()).Where(s => s.Usable).OrderBy(s => s.Code))
                {
                    ls.Cell(r2, 1).Value = s.Code;
                    ls.Cell(r2, 2).Value = s.Name;
                    ls.Cell(r2, 3).Value = string.Join(", ", s.Meals.Select(MealName));
                    if (s.Cost is { } cost)
                    {
                        ls.Cell(r2, 4).Value = cost;
                    }
                    ls.Cell(r2, 5).Value = string.Join(" · ", s.DishNames);
                    r2++;
                }
                ls.Column(4).Style.NumberFormat.Format = "#,##0";
                ls.Columns(1, 4).AdjustToContents();
                ls.Column(5).Width = 80;
                using var stream = new MemoryStream();
                wb.SaveAs(stream);
                return Result<byte[]>.Success(stream.ToArray(), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportWeekTemplate: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// MENU-SET-2: đọc mẫu theo mã menu. <paramref name="apply"/> = false → xem trước (menu khớp / lỗi từng ô); true → ghi các ô hợp lệ (thực đơn Nháp, chưa gửi duyệt).
        /// Ô hợp lệ: có mã (hoặc đúng tên) của menu Đang dùng, gắn bữa của hàng, trong trần, không trùng menu bữa khác cùng ngày trong tệp. Ô trống = giữ nguyên.
        /// </summary>
        public async Task<IResult<MenuImportModel>> ImportWeek(Guid menuId, Stream file, bool apply, IReadOnlyDictionary<string, Guid>? picks = null)
        {
            try
            {
                var (menu, error) = apply ? await EditableMenuAsync(menuId) : (await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId && !m.IsDeleted), null);
                if (error != null)
                {
                    return Result<MenuImportModel>.Fail(error);
                }
                if (menu == null)
                {
                    return Result<MenuImportModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                XLWorkbook wb;
                try
                {
                    wb = new XLWorkbook(file);
                }
                catch (Exception)
                {
                    return Result<MenuImportModel>.Fail(ConstantHelper.Message.MenuImportInvalid);
                }
                using (wb)
                {
                    if (IsLc(menu))
                    {
                        return await LcImportAsync(menu, wb, apply); // NLC-3 (D-229 d)
                    }
                    var ws = wb.Worksheets.FirstOrDefault(s => s.Name == MenuSheet) ?? wb.Worksheets.FirstOrDefault();
                    string h1 = ws == null ? string.Empty : NormName(ws.Cell(1, 1).GetString());
                    if (h1 == "buoi")
                    {
                        return Result<MenuImportModel>.Fail(ConstantHelper.Message.MenuImportOldFormat);
                    }
                    if (ws == null || h1 != "bua")
                    {
                        return Result<MenuImportModel>.Fail(ConstantHelper.Message.MenuImportInvalid);
                    }
                    var all = await _unitOfWork.DbContext.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuSetRules.Type)
                        .Select(m => new { m.Id, m.Code, m.Name }).ToListAsync();
                    var byCode = all.Where(m => m.Code != null).GroupBy(m => m.Code!.Trim().ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());
                    var byName = all.GroupBy(m => NormName(m.Name)).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());
                    var usable = (await SetCandidatesAsync()).Where(s => s.Usable).ToDictionary(s => s.Id);
                    var model = new MenuImportModel { MenuId = menuId };
                    int last = ws.LastRowUsed()?.RowNumber() ?? 1;
                    for (int r = 2; r <= last; r++)
                    {
                        string meal = CellMeal(ws.Cell(r, 2).GetString()) ?? MenuSetRules.Meals.FirstOrDefault(m => NormName(MealName(m)) == NormName(ws.Cell(r, 1).GetString())) ?? string.Empty;
                        if (meal.Length == 0)
                        {
                            continue;
                        }
                        for (int d = 1; d <= 7; d++)
                        {
                            string text = ws.Cell(r, 2 + d).GetString().Trim();
                            if (text.Length == 0)
                            {
                                continue;
                            }
                            var cell = new MenuImportCellModel { Key = $"{r}|{d}", Row = r, MealType = meal, OptionNo = 1, Day = d, Text = text };
                            string code = System.Text.RegularExpressions.Regex.Match(text, @"^\s*([A-Za-z]{1,4}-\d+)").Groups[1].Value.ToUpperInvariant();
                            var hit = code.Length > 0 && byCode.TryGetValue(code, out var bc) ? bc : byName.TryGetValue(NormName(text.Split('·').Last()), out var bn) ? bn : null;
                            if (hit == null)
                            {
                                cell.Error = ConstantHelper.Message.MenuImportSetNotFound;
                            }
                            else
                            {
                                cell.SetId = hit.Id;
                                cell.SetCode = hit.Code;
                                cell.SetName = hit.Name;
                                if (!usable.TryGetValue(hit.Id, out var set))
                                {
                                    cell.Error = string.Format(ConstantHelper.Message.MenuWeekSetUnusable, hit.Name);
                                }
                                else if (!set.Meals.Contains(meal))
                                {
                                    cell.Error = string.Format(ConstantHelper.Message.MenuWeekSetWrongMeal, hit.Name, MealName(meal));
                                }
                                else if (set.Fc.TryGetValue(meal, out var fc) && fc.Over)
                                {
                                    cell.Error = string.Format(ConstantHelper.Message.MenuWeekSetOverCap, hit.Name);
                                }
                                else if (model.ListCell.Any(x => x.Day == d && x.SetId == hit.Id && x.Error == null))
                                {
                                    cell.Error = string.Format(ConstantHelper.Message.MenuWeekSetSameDay, hit.Name);
                                }
                            }
                            model.ListCell.Add(cell);
                        }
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
                                await ApplySetCellAsync(menuId, c.MealType!, c.Day, usable[c.SetId!.Value]);
                                model.Written++;
                            }
                            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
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
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportWeek: ", ex.ToString()));
                throw;
            }
        }
    }
}

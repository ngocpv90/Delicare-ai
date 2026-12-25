#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Identity;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ACC-XLSX-1 (anh giao 25/12/2026): tạo nhiều tài khoản từ tệp Excel. Mẫu 3 sheet: "Tài khoản" (người dùng điền), "Danh sách quyền" (Mã quyền · Tên quyền –
    /// nhóm quyền dùng được cho nhân viên, cùng nguồn bộ chọn nhóm của màn Tài khoản), "Nhân viên chưa có tài khoản" (tra mã, tên gợi ý, nhóm theo chức vụ).
    /// Tải lên: đọc từng dòng → kiểm mã nhân viên / trùng dòng → cùng lõi <see cref="CreateManyAsync"/> với "Tạo tài khoản cho n người" (tên đúng định dạng,
    /// không trùng tài khoản có sẵn kể cả đã khóa, không trùng yêu cầu chờ duyệt / dòng khác, nhóm hợp lệ). Có dòng lỗi → không tạo tài khoản nào.
    /// Tài khoản luôn gắn nhân viên (D-82) – không tạo tài khoản rời. Không bảng / cột mới.
    /// </summary>
    public partial class AccountLifecycleService
    {
        public const string ImportSheetAccount = "Tài khoản", ImportSheetGroup = "Danh sách quyền", ImportSheetEmployee = "Nhân viên chưa có tài khoản";
        public const string ImportColEmployee = "Mã nhân viên", ImportColName = "Họ tên", ImportColUser = "Tên đăng nhập", ImportColGroups = "Mã quyền";
        /// <summary>Số dòng tối đa mỗi tệp (cùng một giao dịch).</summary>
        public const int ImportMaxRows = 300;
        private const int ImportFirstDataRow = 4;

        public async Task<IResult<FileContentModel>> GetAccountTemplate()
        {
            try
            {
                var groups = (await GetGroupOptions(false)).ListData ?? [];
                var employees = await NoAccountEmployeesAsync();
                using var wb = new XLWorkbook();
                var ws = wb.AddWorksheet(ImportSheetAccount);
                var wg = wb.AddWorksheet(ImportSheetGroup);
                var we = wb.AddWorksheet(ImportSheetEmployee);

                // ---- Danh sách quyền: 2 cột Mã quyền · Tên quyền
                Head(wg, 1, ["Mã quyền", "Tên quyền"]);
                for (int i = 0; i < groups.Count; i++)
                {
                    wg.Cell(i + 2, 1).SetValue(groups[i].Code ?? string.Empty);
                    wg.Cell(i + 2, 2).SetValue(groups[i].Name ?? string.Empty);
                }
                wg.Column(1).Width = 24;
                wg.Column(2).Width = 44;
                wg.SheetView.FreezeRows(1);

                // ---- Nhân viên chưa có tài khoản (tra cứu – chép dòng sang sheet Tài khoản)
                Head(we, 1, ["Mã nhân viên", "Họ tên", "Chức vụ", "Tên đăng nhập gợi ý", "Mã quyền theo chức vụ"]);
                for (int i = 0; i < employees.Count; i++)
                {
                    var e = employees[i];
                    we.Cell(i + 2, 1).SetValue(e.Code);
                    we.Cell(i + 2, 2).SetValue(e.FullName ?? string.Empty);
                    we.Cell(i + 2, 3).SetValue(e.Position ?? string.Empty);
                    we.Cell(i + 2, 4).SetValue(e.UserName);
                    we.Cell(i + 2, 5).SetValue(string.Join(", ", e.Groups));
                }
                foreach (var (col, width) in new[] { (1, 16), (2, 30), (3, 26), (4, 22), (5, 30) })
                {
                    we.Column(col).Width = width;
                }
                we.SheetView.FreezeRows(1);

                // ---- Tài khoản: người dùng điền từ dòng 4
                ws.Cell(1, 1).Value = "Tạo tài khoản hàng loạt – điền từ dòng 4. Mã nhân viên xem ở sheet \"" + ImportSheetEmployee + "\"; Mã quyền chọn ở sheet \"" + ImportSheetGroup
                    + "\" (nhiều mã cách nhau dấu phẩy).";
                ws.Cell(1, 1).Style.Font.Bold = true;
                ws.Cell(2, 1).Value = "Tên đăng nhập để trống = hệ thống gợi ý theo họ tên. Mã quyền để trống = nhóm theo chức vụ. Có dòng lỗi thì chưa tạo tài khoản nào.";
                ws.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#5F6B5A");
                string[] head = [ImportColEmployee, ImportColName, ImportColUser, ImportColGroups];
                Head(ws, 3, head);
                ws.Cell(3, 1).CreateComment().AddText("Bắt buộc. Nhân viên đang làm việc, chưa có tài khoản.");
                ws.Cell(3, 2).CreateComment().AddText("Không bắt buộc – chỉ để đối chiếu; khác hồ sơ thì hệ thống nhắc.");
                ws.Cell(3, 3).CreateComment().AddText("Chữ thường không dấu, số, dấu . _ - ; 3–30 ký tự. Để trống = hệ thống gợi ý.");
                ws.Cell(3, 4).CreateComment().AddText("Mã ở sheet " + ImportSheetGroup + ". Nhiều mã cách nhau dấu phẩy. Để trống = nhóm theo chức vụ.");
                int last = ImportFirstDataRow + ImportMaxRows - 1;
                ws.Range(ImportFirstDataRow, 1, last, 4).Style.NumberFormat.Format = "@";
                if (employees.Count > 0)
                {
                    var dv = ws.Range(ImportFirstDataRow, 1, last, 1).CreateDataValidation();
                    dv.List(we.Range(2, 1, employees.Count + 1, 1), true);
                    dv.IgnoreBlanks = true;
                    dv.ErrorStyle = XLErrorStyle.Warning;
                    dv.ErrorTitle = "Mã nhân viên";
                    dv.ErrorMessage = "Mã này không có trong sheet " + ImportSheetEmployee + " – hệ thống sẽ kiểm lại khi tải lên.";
                }
                if (groups.Count > 0)
                {
                    // Cho phép gõ nhiều mã cách nhau dấu phẩy → kiểu Thông tin (không chặn), danh sách thả xuống vẫn chọn được một mã.
                    var dv = ws.Range(ImportFirstDataRow, 4, last, 4).CreateDataValidation();
                    dv.List(wg.Range(2, 1, groups.Count + 1, 1), true);
                    dv.IgnoreBlanks = true;
                    dv.ErrorStyle = XLErrorStyle.Information;
                    dv.ErrorTitle = "Mã quyền";
                    dv.ErrorMessage = "Nhiều mã cách nhau dấu phẩy được. Hệ thống kiểm mã khi tải lên.";
                }
                foreach (var (col, width) in new[] { (1, 18), (2, 30), (3, 22), (4, 34) })
                {
                    ws.Column(col).Width = width;
                }
                ws.SheetView.FreezeRows(3);
                ws.SetTabActive();
                using var ms = new MemoryStream();
                wb.SaveAs(ms);
                return Result<FileContentModel>.Success(new FileContentModel
                {
                    Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", FileName = "Mau-tao-tai-khoan.xlsx",
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAccountTemplate: ", ex.ToString()));
                throw;
            }
        }

        private static void Head(IXLWorksheet ws, int row, string[] head)
        {
            for (int c = 0; c < head.Length; c++)
            {
                var cell = ws.Cell(row, c + 1);
                cell.Value = head[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
            }
        }

        private sealed record NoAccountEmployee(string Code, string? FullName, string? Position, string UserName, List<string> Groups);

        /// <summary>Nhân viên đang làm chưa gắn tài khoản nội bộ (theo Employee.PersonId – cùng cách màn Tài khoản) + tên gợi ý không trùng nhau / với tài khoản có sẵn.</summary>
        private async Task<List<NoAccountEmployee>> NoAccountEmployeesAsync()
        {
            var emps = (await Db.Employee.AsNoTracking().Where(e => !e.IsDeleted && (e.Code != null || e.EmployeeCode != null)).ToListAsync())
                .Where(e => EmployeeStatus.IsWorking(e.Status)).ToList();
            var personIds = emps.Where(e => e.PersonId != null).Select(e => e.PersonId!.Value).ToList();
            var linked = (await Db.User.AsNoTracking().Where(u => !u.IsDeleted && u.PersonId != null && personIds.Contains(u.PersonId.Value)
                    && (u.AccountType == null || u.AccountType == PersonLink.Internal)).Select(u => u.PersonId!.Value).ToListAsync()).ToHashSet();
            var positions = await Db.Position.AsNoTracking().ToDictionaryAsync(p => p.Id, p => new { p.Code, p.Name });
            var taken = await ExistingUserNamesAsync();
            taken.UnionWith(await PendingUserNamesAsync());
            var byPosition = new Dictionary<Guid, List<string>>();
            var list = new List<NoAccountEmployee>();
            foreach (var e in emps.Where(e => e.PersonId == null || !linked.Contains(e.PersonId.Value)).OrderBy(e => e.Code ?? e.EmployeeCode, StringComparer.OrdinalIgnoreCase))
            {
                string user = UserNameRules.Suggest(e.FullName, taken.Contains);
                taken.Add(UserNameRules.Key(user));
                List<string> groups = [];
                if (e.PositionId is { } po)
                {
                    if (!byPosition.TryGetValue(po, out groups!))
                    {
                        byPosition[po] = groups = await SuggestedGroupsAsync(po);
                    }
                }
                list.Add(new NoAccountEmployee((e.Code ?? e.EmployeeCode)!, e.FullName, e.PositionId is { } p && positions.TryGetValue(p, out var pos) ? pos.Name ?? pos.Code : null, user, groups));
            }
            return list;
        }

        /// <summary>
        /// Đọc tệp → kiểm từng dòng. <paramref name="create"/> = false: chỉ kiểm tra (không ghi gì); true: mọi dòng hợp lệ thì tạo cả tệp trong một giao dịch
        /// (có dòng lỗi → không tạo dòng nào, trả lỗi từng dòng như lần kiểm tra).
        /// </summary>
        public async Task<IResult<AccountImportModel>> ImportAccounts(Stream stream, string? fileName, bool create)
        {
            var m = new AccountImportModel { FileName = fileName };
            try
            {
                List<AccountImportRowModel> rows;
                try
                {
                    rows = ReadImportRows(stream, out string? readError);
                    if (readError != null)
                    {
                        return Result<AccountImportModel>.Fail(readError, m);
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Log.Warning(ex, "[AccountLifecycleService] ImportAccounts: không đọc được tệp {File}", fileName);
                    return Result<AccountImportModel>.Fail("Không đọc được tệp – dùng tệp .xlsx tải từ nút \"Tải file mẫu\"", m);
                }
                m.ListRow = rows;
                m.RowCount = rows.Count;
                if (rows.Count == 0)
                {
                    return Result<AccountImportModel>.Fail("Tệp chưa có dòng nào – điền từ dòng " + ImportFirstDataRow + " của sheet \"" + ImportSheetAccount + "\"", m);
                }
                if (rows.Count > ImportMaxRows)
                {
                    return Result<AccountImportModel>.Fail($"Tệp có {rows.Count} dòng – tối đa {ImportMaxRows} dòng mỗi lần, chia thành nhiều tệp", m);
                }

                // ---- Mã nhân viên: có, tìm thấy, không trùng dòng khác
                var codes = rows.Where(r => !string.IsNullOrWhiteSpace(r.EmployeeCode)).Select(r => r.EmployeeCode!.Trim().ToUpperInvariant()).Distinct().ToList();
                var emps = (await Db.Employee.AsNoTracking().Where(e => !e.IsDeleted && ((e.Code != null && codes.Contains(e.Code.ToUpper())) || (e.EmployeeCode != null && codes.Contains(e.EmployeeCode.ToUpper()))))
                        .ToListAsync());
                var byCode = new Dictionary<string, AppDelicare.Model.Entity.Employee>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in emps.OrderBy(e => e.CreatedDate))
                {
                    foreach (string? c in new[] { e.Code, e.EmployeeCode })
                    {
                        if (!string.IsNullOrWhiteSpace(c))
                        {
                            byCode.TryAdd(c.Trim(), e);
                        }
                    }
                }
                var firstRowOf = new Dictionary<Guid, int>();
                foreach (var r in rows)
                {
                    if (string.IsNullOrWhiteSpace(r.EmployeeCode))
                    {
                        r.ListError.Add("Thiếu mã nhân viên");
                        continue;
                    }
                    if (!byCode.TryGetValue(r.EmployeeCode.Trim(), out var e))
                    {
                        r.ListError.Add($"Không tìm thấy nhân viên mã {r.EmployeeCode}");
                        continue;
                    }
                    r.EmployeeId = e.Id;
                    r.EmployeeName = e.FullName;
                    if (firstRowOf.TryGetValue(e.Id, out int first))
                    {
                        r.ListError.Add($"Nhân viên trùng với dòng {first}");
                        continue;
                    }
                    firstRowOf[e.Id] = r.RowNo;
                    if (!string.IsNullOrWhiteSpace(r.FullName) && UserNameRules.Key(r.FullName).Replace(" ", string.Empty) != UserNameRules.Key(e.FullName).Replace(" ", string.Empty))
                    {
                        r.ListWarning.Add($"Họ tên trong tệp khác hồ sơ nhân viên ({e.FullName})");
                    }
                }

                // ---- Tên đăng nhập, nhóm quyền, nhân viên đang làm / chưa có tài khoản: cùng lõi với "Tạo tài khoản cho n người"
                var ready = rows.Where(r => r.ListError.Count == 0 && r.EmployeeId != null).ToList();
                bool anyError = rows.Any(r => r.ListError.Count > 0);
                if (ready.Count > 0)
                {
                    var items = ready.Select(r => new UserCreateForEmployeeRequest
                    {
                        EmployeeId = r.EmployeeId!.Value, UserName = string.IsNullOrWhiteSpace(r.UserName) ? null : r.UserName, Groups = r.Groups.Count == 0 ? null : string.Join(",", r.Groups),
                    }).ToList();
                    foreach (var r in ready)
                    {
                        r.UserNameSuggested = string.IsNullOrWhiteSpace(r.UserName);
                        r.GroupsByPosition = r.Groups.Count == 0;
                    }
                    var core = await CreateManyAsync(items, dryRun: !create || anyError, max: ImportMaxRows);
                    var d = core.Data ?? new AccountCreateManyModel();
                    foreach (var er in d.ListError)
                    {
                        var r = ready.First(x => x.EmployeeId == er.EmployeeId);
                        r.ListError.Add(er.Message ?? ConstantHelper.Message.InternalServer);
                        r.Suggestion ??= er.Suggestion;
                    }
                    foreach (var p in d.ListPlanned)
                    {
                        var r = ready.First(x => x.EmployeeId == p.EmployeeId);
                        r.UserName = p.UserName;
                        r.Groups = p.Groups;
                    }
                    if (d.ListError.Count == 0 && d.ListPlanned.Count == 0 && core.ResponseCode != 200)
                    {
                        return Result<AccountImportModel>.Fail(core.ResponseMessage ?? ConstantHelper.Message.InternalServer, Count(m));
                    }
                    if (create && !anyError && core.ResponseCode == 200)
                    {
                        m.Created = true;
                        m.ListCreated = d.ListCreated;
                    }
                }
                // Tên gợi ý khi trùng: lõi gợi ý theo thứ tự dòng → có thể trùng tên dòng SAU (vd. dòng sau để trống được gợi ý đúng tên đó). Gợi ý lại tránh mọi tên
                // đã có / chờ duyệt / của dòng khác trong tệp, để người dùng chép thẳng vào tệp.
                if (!m.Created && rows.Any(r => r.Suggestion != null))
                {
                    var taken = await ExistingUserNamesAsync();
                    taken.UnionWith(await PendingUserNamesAsync());
                    taken.UnionWith(rows.Where(r => !string.IsNullOrWhiteSpace(r.UserName)).Select(r => UserNameRules.Key(r.UserName)));
                    foreach (var r in rows.Where(r => r.Suggestion != null))
                    {
                        if (taken.Contains(UserNameRules.Key(r.Suggestion)))
                        {
                            r.Suggestion = UserNameRules.Suggest(r.EmployeeName, taken.Contains);
                        }
                        taken.Add(UserNameRules.Key(r.Suggestion));
                    }
                }
                foreach (var r in rows)
                {
                    r.Valid = r.ListError.Count == 0;
                }
                Count(m);
                if (m.Created)
                {
                    Log.Information("[AccountLifecycle] Tạo {Count} tài khoản từ tệp {File}", m.ListCreated.Count, fileName);
                    return Result<AccountImportModel>.Success(m, $"Đã tạo {m.ListCreated.Count} tài khoản");
                }
                if (m.ErrorCount > 0)
                {
                    return Result<AccountImportModel>.Fail($"{m.ErrorCount} dòng cần sửa – chưa tạo tài khoản nào. Sửa trong tệp rồi tải lên lại.", m);
                }
                return Result<AccountImportModel>.Success(m, $"{m.ValidCount} dòng hợp lệ – sẵn sàng tạo tài khoản");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportAccounts: ", ex.ToString()));
                throw;
            }
        }

        private static AccountImportModel Count(AccountImportModel m)
        {
            m.ValidCount = m.ListRow.Count(r => r.ListError.Count == 0);
            m.ErrorCount = m.ListRow.Count - m.ValidCount;
            return m;
        }

        /// <summary>Sheet "Tài khoản" (không có → sheet đầu); dòng tiêu đề = dòng có ô "Mã nhân viên" trong 20 dòng đầu; bỏ dòng trống.</summary>
        private static List<AccountImportRowModel> ReadImportRows(Stream stream, out string? error)
        {
            error = null;
            using var wb = new XLWorkbook(stream);
            var ws = wb.Worksheets.FirstOrDefault(w => w.Name.Equals(ImportSheetAccount, StringComparison.OrdinalIgnoreCase)) ?? wb.Worksheets.First();
            int headRow = 0;
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in ws.RowsUsed().Take(20))
            {
                foreach (var cell in row.CellsUsed())
                {
                    string t = cell.GetString().Trim().TrimEnd('*').Trim();
                    if (t is ImportColEmployee or ImportColName or ImportColUser or ImportColGroups)
                    {
                        col[t] = cell.Address.ColumnNumber;
                    }
                }
                if (col.ContainsKey(ImportColEmployee))
                {
                    headRow = row.RowNumber();
                    break;
                }
                col.Clear();
            }
            if (headRow == 0)
            {
                error = $"Không thấy cột \"{ImportColEmployee}\" – dùng tệp tải từ nút \"Tải file mẫu\"";
                return [];
            }
            string Get(IXLRow row, string name) => col.TryGetValue(name, out int c) ? row.Cell(c).GetString().Trim() : string.Empty;
            var list = new List<AccountImportRowModel>();
            int lastRow = ws.LastRowUsed()?.RowNumber() ?? headRow;
            for (int n = headRow + 1; n <= lastRow; n++)
            {
                var row = ws.Row(n);
                string code = Get(row, ImportColEmployee), name = Get(row, ImportColName), user = Get(row, ImportColUser), groups = Get(row, ImportColGroups);
                if (code.Length == 0 && name.Length == 0 && user.Length == 0 && groups.Length == 0)
                {
                    continue;
                }
                list.Add(new AccountImportRowModel
                {
                    RowNo = n, EmployeeCode = code.Length == 0 ? null : code, FullName = name.Length == 0 ? null : name,
                    UserName = user.Length == 0 ? null : user.ToLowerInvariant(), Groups = ImportGroupCodes(groups),
                });
            }
            return list;
        }

        /// <summary>Mã quyền trong ô: cách nhau , ; xuống dòng; chép cả "MÃ – Tên" từ sheet Danh sách quyền vẫn nhận phần mã.</summary>
        private static List<string> ImportGroupCodes(string text)
            => text.Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.Split([" – ", " - ", "\t"], 2, StringSplitOptions.TrimEntries)[0])
                .Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}

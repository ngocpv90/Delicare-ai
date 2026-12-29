#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Identity;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.55 (D-150): tên đăng nhập gợi ý "tenhodem" + kiểm trùng (mọi tài khoản kể cả đã khóa / xóa mềm + tên đang giữ ở yêu cầu cấp tài khoản chờ duyệt),
    /// tạo tài khoản cho nhiều nhân viên (kiểm hết rồi mới tạo cả lô), danh sách nhóm cho bộ chọn theo khối (ẩn nhóm cũ, nhóm hệ thống chỉ cho quản trị).
    /// Khóa <c>sp_getapplock</c> trong giao dịch: hai người lưu cùng lúc không tạo trùng tên.
    /// </summary>
    public partial class AccountLifecycleService
    {
        private const string UserNameLock = "AppDelicare:UserName";

        /// <summary>Khóa độc quyền tới hết giao dịch hiện tại (SQL Server). Không có giao dịch / DB thử InMemory → bỏ qua.</summary>
        private async Task LockUserNamesAsync()
        {
            if (!Db.Database.IsRelational() || Db.Database.CurrentTransaction == null)
            {
                return;
            }
            await Db.Database.ExecuteSqlRawAsync(
                "DECLARE @r int; EXEC @r = sp_getapplock @Resource = {0}, @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 15000; "
                + "IF @r < 0 THROW 51000, N'Đang có người khác tạo tài khoản – thử lại sau giây lát', 1;", UserNameLock);
        }

        /// <summary>Tên đăng nhập đã có (mọi tài khoản, kể cả đã khóa / xóa mềm) – khóa so không dấu, chữ thường.</summary>
        private async Task<HashSet<string>> ExistingUserNamesAsync()
            => [.. (await Db.User.AsNoTracking().Where(u => u.UserName != null).Select(u => u.UserName!).ToListAsync()).Select(UserNameRules.Key)];

        /// <summary>Tên đang giữ ở yêu cầu cấp tài khoản chờ duyệt (trừ <paramref name="exceptUserName"/> – tên của chính yêu cầu đang sửa).</summary>
        private async Task<HashSet<string>> PendingUserNamesAsync(string? exceptUserName = null)
        {
            var payloads = await Db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == AccountLifecycleCodes.CreateBusinessType && (a.RequestStatus == "Pending" || a.RequestStatus == "InProgress"))
                .Select(a => a.PayloadJson).ToListAsync();
            var result = new HashSet<string>();
            foreach (string? p in payloads)
            {
                var (_, proposal) = ApprovalRequestService.UnwrapPayload(p);
                string? u = ParseProposal(proposal).UserName;
                if (!string.IsNullOrWhiteSpace(u) && !string.Equals(UserNameRules.Key(u), UserNameRules.Key(exceptUserName), StringComparison.Ordinal))
                {
                    result.Add(UserNameRules.Key(u));
                }
            }
            return result;
        }

        private async Task<bool> UserNameExistsAsync(string userName) => (await ExistingUserNamesAsync()).Contains(UserNameRules.Key(userName));

        /// <summary>Trùng tài khoản đã có hoặc tên đang giữ ở yêu cầu khác.</summary>
        private async Task<bool> TakenUserNameAsync(string userName, string? exceptPending)
        {
            string k = UserNameRules.Key(userName);
            return (await ExistingUserNamesAsync()).Contains(k) || (await PendingUserNamesAsync(exceptPending)).Contains(k);
        }

        private async Task<string> SuggestForAsync(string? fullName, IEnumerable<string> exclude, bool includePending = true)
        {
            var taken = await ExistingUserNamesAsync();
            if (includePending)
            {
                taken.UnionWith(await PendingUserNamesAsync());
            }
            taken.UnionWith(exclude.Select(UserNameRules.Key));
            return UserNameRules.Suggest(fullName, taken.Contains);
        }

        // ================================================================ API

        public async Task<IResult<UserNameSuggestModel>> SuggestUserName(UserNameSuggestRequest request)
        {
            try
            {
                string? name = request.FullName;
                if (request.EmployeeId is { } id)
                {
                    name = await Db.Employee.AsNoTracking().Where(e => e.Id == id && !e.IsDeleted).Select(e => e.FullName).FirstOrDefaultAsync();
                    if (name == null)
                    {
                        return Result<UserNameSuggestModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                    }
                }
                string b = UserNameRules.Base(name);
                if (b.Length == 0)
                {
                    return Result<UserNameSuggestModel>.Fail("Họ tên không có chữ cái – nhập tên đăng nhập tay");
                }
                return Result<UserNameSuggestModel>.Success(new UserNameSuggestModel { Base = b, UserName = await SuggestForAsync(name, request.Exclude ?? []) }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SuggestUserName: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<UserNameCheckModel>> CheckUserName(string? userName, Guid? employeeId)
        {
            try
            {
                string u = (userName ?? string.Empty).Trim().ToLowerInvariant();
                var m = new UserNameCheckModel { UserName = u };
                m.Message = UserNameRules.FormatError(u);
                if (m.Message == null && await TakenUserNameAsync(u, null))
                {
                    m.Message = "Đã có tài khoản / yêu cầu khác dùng tên này (kể cả tài khoản đã khóa)";
                }
                m.Ok = m.Message == null;
                if (m.Ok)
                {
                    m.Message = "Còn trống – dùng được";
                }
                else if (employeeId is { } id)
                {
                    string? name = await Db.Employee.AsNoTracking().Where(e => e.Id == id).Select(e => e.FullName).FirstOrDefaultAsync();
                    m.Suggestion = await SuggestForAsync(name, []);
                }
                return Result<UserNameCheckModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CheckUserName: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// UI-6.55 (D-150 a): tạo tài khoản cho nhiều nhân viên. Kiểm hết các dòng trước (nhân viên đang làm chưa có tài khoản, tên đúng định dạng, không trùng tài khoản / yêu cầu
        /// khác và không trùng giữa các dòng, nhóm hợp lệ – trống thì theo chức vụ); có dòng lỗi → không tạo dòng nào, trả lỗi từng dòng. Đúng hết → tạo cả lô trong một giao dịch.
        /// </summary>
        public Task<IResult<AccountCreateManyModel>> CreateForEmployees(UserCreateForEmployeesRequest request)
            => CreateManyAsync(request.ListItem ?? [], dryRun: false, max: 100);

        /// <summary>
        /// Lõi tạo nhiều tài khoản – dùng chung cho bảng "Tạo tài khoản cho n người" và nhập từ Excel (ACC-XLSX-1).
        /// <paramref name="dryRun"/> = chỉ kiểm tra: cùng mọi quy tắc, trả ListPlanned (tên đăng nhập / nhóm sẽ dùng), không ghi gì.
        /// </summary>
        private async Task<IResult<AccountCreateManyModel>> CreateManyAsync(List<UserCreateForEmployeeRequest> rows, bool dryRun, int max)
        {
            if (rows.Count == 0)
            {
                return Result<AccountCreateManyModel>.Fail("Chọn ít nhất một nhân viên");
            }
            if (rows.Count > max)
            {
                return Result<AccountCreateManyModel>.Fail($"Tạo tối đa {max} tài khoản mỗi lần");
            }
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                await LockUserNamesAsync();
                var m = new AccountCreateManyModel();
                var existing = await ExistingUserNamesAsync();
                var pending = await PendingUserNamesAsync();
                var ids = rows.Select(r => r.EmployeeId).ToList();
                var emps = await Db.Employee.AsNoTracking().Where(e => ids.Contains(e.Id) && !e.IsDeleted).ToDictionaryAsync(e => e.Id);
                var seen = new Dictionary<string, Guid>();
                var plan = new List<(Guid EmployeeId, string UserName, List<string> Groups)>();
                foreach (var r in rows)
                {
                    void Err(string field, string msg, string? suggestion = null) => m.ListError.Add(new AccountRowErrorModel { EmployeeId = r.EmployeeId, Field = field, Message = msg, Suggestion = suggestion });
                    if (!emps.TryGetValue(r.EmployeeId, out var e))
                    {
                        Err("employee", ConstantHelper.Message.RecordNotFoundMessage);
                        continue;
                    }
                    if (!EmployeeStatus.IsWorking(e.Status))
                    {
                        Err("employee", ConstantHelper.Message.AccountEmployeeNotWorking);
                        continue;
                    }
                    if (await PersonLink.UserOfEmployeeAsync(Db, e) is { } has)
                    {
                        Err("employee", string.Format(ConstantHelper.Message.AccountAlreadyExists, has.UserName));
                        continue;
                    }
                    string u = string.IsNullOrWhiteSpace(r.UserName)
                        ? UserNameRules.Suggest(e.FullName, k => existing.Contains(k) || pending.Contains(k) || seen.ContainsKey(k))
                        : r.UserName.Trim().ToLowerInvariant();
                    string key = UserNameRules.Key(u);
                    string Alt() => UserNameRules.Suggest(e.FullName, k => existing.Contains(k) || pending.Contains(k) || seen.ContainsKey(k));
                    if (UserNameRules.FormatError(u) is { } fe)
                    {
                        Err("userName", fe);
                    }
                    else if (seen.ContainsKey(key))
                    {
                        Err("userName", $"Trùng tên đăng nhập với dòng khác ({u})", Alt());
                    }
                    else if (existing.Contains(key) || pending.Contains(key))
                    {
                        Err("userName", string.Format(ConstantHelper.Message.AccountUserNameTaken, u), Alt());
                    }
                    seen.TryAdd(key, r.EmployeeId);
                    var groups = ParseGroups(r.Groups);
                    if (groups.Count == 0)
                    {
                        groups = await SuggestedGroupsAsync(e.PositionId);
                    }
                    if (groups.Count == 0)
                    {
                        Err("groups", ConstantHelper.Message.AccountNoGroup);
                    }
                    else if ((await GroupIdsAsync(groups, employeeOnly: true)).Error is { } ge)
                    {
                        Err("groups", ge);
                    }
                    plan.Add((r.EmployeeId, u, groups));
                }
                m.ListPlanned = plan.Select(p => new AccountPlannedModel { EmployeeId = p.EmployeeId, UserName = p.UserName, Groups = p.Groups }).ToList();
                if (m.ListError.Count > 0)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<AccountCreateManyModel>.Fail($"{m.ListError.Select(x => x.EmployeeId).Distinct().Count()} dòng cần sửa – chưa tạo tài khoản nào", m);
                }
                if (dryRun)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<AccountCreateManyModel>.Success(m, $"{plan.Count} dòng hợp lệ – sẵn sàng tạo tài khoản");
                }
                foreach (var (employeeId, userName, groups) in plan)
                {
                    string? error = await CreateAccountAsync(employeeId, groups, userName);
                    if (error != null)
                    {
                        unitOfWork.RollbackTransaction();
                        m.ListError.Add(new AccountRowErrorModel { EmployeeId = employeeId, Field = "employee", Message = error });
                        return Result<AccountCreateManyModel>.Fail("Chưa tạo tài khoản nào – " + error, m);
                    }
                }
                unitOfWork.CommitTransaction();
                foreach (var (employeeId, _, _) in plan)
                {
                    var created = cache.Get<AccountCreatedModel>(CreatedKey(employeeId)) ?? new AccountCreatedModel();
                    cache.Remove(CreatedKey(employeeId));
                    created.EmployeeId = employeeId;
                    created.FullName = emps[employeeId].FullName;
                    m.ListCreated.Add(created);
                }
                return Result<AccountCreateManyModel>.Success(m, $"Đã tạo {m.ListCreated.Count} tài khoản");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateManyAsync: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>UI-6.55 (D-150 d, e, f): nhóm cho bộ chọn theo khối – bỏ nhóm cũ (LEGACY); nhóm hệ thống (SYSTEM) chỉ khi <paramref name="system"/> và người xem là quản trị.</summary>
        public async Task<IResults<UserGroupOptionModel>> GetGroupOptions(bool system)
        {
            try
            {
                bool admin = false;
                if (system && currentActor.Actor is { } actor)
                {
                    admin = (await permissions.GetAsync(actor.UserId)).IsAdmin;
                }
                var labels = refs.Value.Lists.TryGetValue("UserGroupBlock", out var l)
                    ? l.Where(x => x.Code != null).GroupBy(x => x.Code!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Label ?? g.Key, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var rows = await Db.UserGroup.AsNoTracking().Where(g => !g.IsDeleted && (g.Code != null || g.Name != null)).ToListAsync();
                var list = rows.Where(g => g.GroupBlock != UserGroupBlocks.Legacy && (g.GroupBlock != UserGroupBlocks.System || admin))
                    .Select(g => new UserGroupOptionModel
                    {
                        Id = g.Id, Code = g.Code ?? g.Name, Name = g.Name ?? g.Code, Description = g.Description, Block = g.GroupBlock,
                        BlockName = g.GroupBlock == null ? "Chưa xếp khối" : labels.GetValueOrDefault(g.GroupBlock) ?? g.GroupBlock,
                    })
                    .OrderBy(g => g.Block == null ? 99 : Array.IndexOf(UserGroupBlocks.Order, g.Block) is var i && i >= 0 ? i : 50).ThenBy(g => g.Name, StringComparer.Create(new System.Globalization.CultureInfo("vi-VN"), true))
                    .ToList();
                return Results<UserGroupOptionModel>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetGroupOptions: ", ex.ToString()));
                throw;
            }
        }
    }
}

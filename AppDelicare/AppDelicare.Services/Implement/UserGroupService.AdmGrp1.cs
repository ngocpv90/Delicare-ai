using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ADM-GRP-1 (D-206): Ngừng dùng (chuyển khối LEGACY, chuyển tài khoản sang nhóm nhận), Dùng lại, Xóa hẳn (4 điều kiện + gõ lại mã),
    /// Sao chép thành nhóm mới, Đặt lại theo ma trận chuẩn. Mọi thao tác ghi AuditChange (Lịch sử nhóm) và xóa bộ nhớ quyền.
    /// </summary>
    public partial class UserGroupService
    {
        public const string ResetAction = "RoleResetStd", CopyAction = "RoleCopy", RetireAction = "GroupRetire", ReactivateAction = "GroupReactivate", DeleteAction = "GroupDelete";

        private void Audit(Guid groupId, string action, string changes)
            => _unitOfWork.DbContext.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = groupId, EntityName = nameof(UserGroup), Action = action, Changes = changes,
                CreatedDate = Svc<IClock>().Now, CreatedBy = Svc<ICurrentActor>().Actor?.UserId,
            });

        private Task<int> AccountCountAsync(Guid groupId)
        {
            var db = _unitOfWork.DbContext;
            return db.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserGroupId == groupId && c.UserId != null && db.User.Any(u => u.Id == c.UserId && !u.IsDeleted))
                .Select(c => c.UserId).Distinct().CountAsync();
        }

        /// <summary>Loại duyệt (D-31: Truy cập + Sửa trên mục "#/wf-inbox?type=") nhóm đang được duyệt → tên mục.</summary>
        private async Task<List<(Guid MenuId, string Name)>> ApprovalsOfAsync(Guid groupId)
        {
            var db = _unitOfWork.DbContext;
            return [.. (await (from r in db.UserRole.AsNoTracking()
                               join om in db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals om.Id
                               where r.UserGroupId == groupId && !r.IsDeleted && r.AllowAccess && r.AllowEdit && !om.IsDeleted && om.IsActive
                                     && om.MetaLink != null && om.MetaLink.StartsWith(PermissionKinds.ApprovalPrefix) && om.MetaLink != PermissionKinds.ApprovalPrefix + "wf-inbox"
                               select new { om.Id, om.Name }).ToListAsync()).Select(x => (x.Id, x.Name ?? string.Empty))];
        }

        private async Task<bool> InApprovalFlowAsync(UserGroup g)
        {
            var db = _unitOfWork.DbContext;
            return (g.Code != null && await CodeInUseAsync(g.Code)) || (g.Name != null && await db.ApprovalStep.AsNoTracking().AnyAsync(s => !s.IsDeleted && s.ApproverRoleCode == g.Name));
        }

        /// <summary>Lý do chưa xóa hẳn được (rỗng = xóa được) – máy chủ kiểm lại, giao diện chỉ hiện.</summary>
        private async Task<List<string>> DeleteReasonsAsync(UserGroup g)
        {
            var reasons = new List<string>();
            string kind = PermissionKinds.Of(g.Code);
            if (kind == PermissionKinds.Admin)
            {
                reasons.Add("nhóm Quản trị hệ thống không xóa được");
            }
            else if (kind == PermissionKinds.Agent)
            {
                reasons.Add("nhóm riêng của agent – quản lý ở Trung tâm agent");
            }
            else if (PermissionKinds.HasStandard(g.Code))
            {
                reasons.Add("thuộc ma trận quyền chuẩn (bộ sinh mã sẽ tạo lại) – dùng Ngừng dùng");
            }
            int accounts = await AccountCountAsync(g.Id);
            if (accounts > 0)
            {
                reasons.Add(string.Format("còn {0} tài khoản – chuyển sang nhóm khác trước", accounts));
            }
            if (await InApprovalFlowAsync(g))
            {
                reasons.Add("đang dùng ở luồng duyệt / cấu hình (bước duyệt, nhóm gợi ý chức vụ, nhóm nhắc duyệt quá hạn)");
            }
            var approvals = await ApprovalsOfAsync(g.Id);
            if (approvals.Count > 0)
            {
                reasons.Add(string.Format("đang được duyệt {0} loại yêu cầu – tắt ở tab Quyền duyệt trước", approvals.Count));
            }
            if (PermissionKinds.AgentsOf(g.Code).Count > 0)
            {
                reasons.Add("agent đang soi quyền nhóm này");
            }
            return reasons;
        }

        public async Task<IResult<UserGroupDeleteCheckModel>> GetDeleteCheck(Guid id)
        {
            var db = _unitOfWork.DbContext;
            var g = await db.UserGroup.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (g == null)
            {
                return Result<UserGroupDeleteCheckModel>.Fail(ConstantHelper.Message.GroupNotFound);
            }
            var reasons = await DeleteReasonsAsync(g);
            int rows = await db.UserRole.AsNoTracking().CountAsync(r => r.UserGroupId == id && !r.IsDeleted && r.AllowAccess);
            return Result<UserGroupDeleteCheckModel>.Success(new UserGroupDeleteCheckModel { CanDelete = reasons.Count == 0, ListReason = reasons, RoleRows = rows }, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>Xóa hẳn nhóm tạo tay (xóa mềm nhóm + dòng quyền) – chỉ khi đủ 4 điều kiện và gõ lại đúng mã.</summary>
        public async Task<IResult<bool>> DeleteGroup(UserGroupDeleteRequest request)
        {
            var db = _unitOfWork.DbContext;
            var g = await db.UserGroup.FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
            if (g == null)
            {
                return Result<bool>.Fail(ConstantHelper.Message.GroupNotFound);
            }
            string code = g.Code ?? g.Name ?? string.Empty;
            if (!string.Equals((request.ConfirmCode ?? string.Empty).Trim(), code, StringComparison.OrdinalIgnoreCase))
            {
                return Result<bool>.Fail(string.Format(ConstantHelper.Message.GroupDeleteConfirm, code));
            }
            var reasons = await DeleteReasonsAsync(g);
            if (reasons.Count > 0)
            {
                return Result<bool>.Fail(string.Format(ConstantHelper.Message.GroupDeleteBlocked, string.Join("; ", reasons)));
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var rows = await db.UserRole.Where(r => r.UserGroupId == g.Id && !r.IsDeleted).ToListAsync();
                rows.ForEach(r => r.IsDeleted = true);
                foreach (var c in await db.UserClaim.Where(c => c.UserGroupId == g.Id && !c.IsDeleted).ToListAsync())
                {
                    c.IsDeleted = true; // tài khoản đã xóa còn sót dòng nhóm
                }
                g.IsDeleted = true;
                g.ModifiedDate = Svc<IClock>().Now;
                g.ModifiedBy = Svc<ICurrentActor>().Actor?.UserId;
                Audit(g.Id, DeleteAction, string.Format("Xóa nhóm {0} – {1} ({2} dòng quyền có truy cập)", code, g.Name, rows.Count(r => r.AllowAccess)));
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Delete);
                _unitOfWork.CommitTransaction();
                Svc<IPermissionService>().InvalidateAll();
                return Result<bool>.Success(true, ConstantHelper.Message.GroupDeleted);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeleteGroup: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// Ngừng dùng: chuyển nhóm sang khối LEGACY (ẩn khỏi ô chọn nhóm, giữ quyền + lịch sử – D-202 b). Còn tài khoản → bắt buộc nhóm nhận
        /// (thêm vào nhóm nhận, bỏ khỏi nhóm này – không tài khoản nào hết nhóm). Chặn: Quản trị, nhóm agent, đang ở luồng duyệt / cấu hình,
        /// nhóm duyệt duy nhất của một loại yêu cầu.
        /// </summary>
        public async Task<IResult<bool>> Retire(UserGroupStatusRequest request)
        {
            var db = _unitOfWork.DbContext;
            var g = await db.UserGroup.FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
            if (g == null)
            {
                return Result<bool>.Fail(ConstantHelper.Message.GroupNotFound);
            }
            if (string.Equals(g.GroupBlock, PermissionKinds.LegacyBlock, StringComparison.OrdinalIgnoreCase))
            {
                return Result<bool>.Fail(ConstantHelper.Message.GroupAlreadyRetired);
            }
            string kind = PermissionKinds.Of(g.Code);
            if (kind == PermissionKinds.Admin || kind == PermissionKinds.Agent)
            {
                return Result<bool>.Fail(string.Format(ConstantHelper.Message.GroupRetireNotAllowed, PermissionKinds.Labels[kind]));
            }
            if (await InApprovalFlowAsync(g))
            {
                return Result<bool>.Fail(string.Format(ConstantHelper.Message.GroupRetireNotAllowed, "đang dùng ở luồng duyệt / cấu hình"));
            }
            // Nhóm duyệt duy nhất: loại yêu cầu không còn nhóm đang dùng nào khác được duyệt.
            var approvals = await ApprovalsOfAsync(g.Id);
            var sole = new List<string>();
            foreach (var (menuId, name) in approvals)
            {
                bool other = await (from r in db.UserRole.AsNoTracking()
                                    join x in db.UserGroup.AsNoTracking() on r.UserGroupId equals x.Id
                                    where r.ObjectMenuId == menuId && r.UserGroupId != g.Id && !r.IsDeleted && r.AllowAccess && r.AllowEdit && !x.IsDeleted
                                          && (x.GroupBlock == null || x.GroupBlock != PermissionKinds.LegacyBlock) && (x.Code == null || !x.Code.StartsWith(PermissionKinds.AgentPrefix))
                                    select r.Id).AnyAsync();
                if (!other)
                {
                    sole.Add(name);
                }
            }
            if (sole.Count > 0)
            {
                return Result<bool>.Fail(string.Format(ConstantHelper.Message.GroupRetireNotAllowed, string.Format(ConstantHelper.Message.GroupSoleApprover, string.Join(", ", sole))));
            }
            var claims = await db.UserClaim.Where(c => !c.IsDeleted && c.UserGroupId == g.Id && c.UserId != null).ToListAsync();
            var liveUsers = await db.User.AsNoTracking().Where(u => !u.IsDeleted).Select(u => u.Id).ToListAsync();
            var movers = claims.Where(c => liveUsers.Contains(c.UserId!.Value)).Select(c => c.UserId!.Value).Distinct().ToList();
            UserGroup? receiver = null;
            if (movers.Count > 0)
            {
                if (request.ReceiverGroupId == null)
                {
                    return Result<bool>.Fail(string.Format(ConstantHelper.Message.GroupReceiverRequired, movers.Count));
                }
                receiver = await db.UserGroup.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.ReceiverGroupId && !x.IsDeleted);
                string rk = PermissionKinds.Of(receiver?.Code);
                if (receiver == null || receiver.Id == g.Id || string.Equals(receiver.GroupBlock, PermissionKinds.LegacyBlock, StringComparison.OrdinalIgnoreCase)
                    || rk == PermissionKinds.Agent || rk == PermissionKinds.Head)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.GroupReceiverInvalid);
                }
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                DateTime now = Svc<IClock>().Now;
                Guid? actor = Svc<ICurrentActor>().Actor?.UserId;
                if (receiver != null)
                {
                    var already = await db.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserGroupId == receiver.Id && c.UserId != null && movers.Contains(c.UserId.Value))
                        .Select(c => c.UserId!.Value).ToListAsync();
                    foreach (var uid in movers.Except(already))
                    {
                        db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = uid, UserGroupId = receiver.Id, CreatedDate = now, CreatedBy = actor });
                    }
                }
                claims.ForEach(c => c.IsDeleted = true);
                string oldBlock = g.GroupBlock ?? string.Empty;
                g.GroupBlock = PermissionKinds.LegacyBlock;
                g.ModifiedDate = now;
                g.ModifiedBy = actor;
                Audit(g.Id, RetireAction, string.Concat("Khối ", oldBlock, " → ", PermissionKinds.LegacyBlock,
                    receiver != null ? string.Format("; chuyển {0} tài khoản sang {1}", movers.Count, receiver.Name) : string.Empty));
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                movers.ForEach(Svc<IPermissionService>().Invalidate);
                return Result<bool>.Success(true, receiver != null ? string.Format(ConstantHelper.Message.GroupRetiredMoved, movers.Count, receiver.Name) : ConstantHelper.Message.GroupRetired);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Retire: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Dùng lại nhóm đã ngừng: đưa về khối đang dùng (bắt buộc chọn) – nhóm hiện lại trong ô chọn nhóm ở Tài khoản.</summary>
        public async Task<IResult<bool>> Reactivate(UserGroupStatusRequest request)
        {
            var db = _unitOfWork.DbContext;
            var g = await db.UserGroup.FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
            if (g == null)
            {
                return Result<bool>.Fail(ConstantHelper.Message.GroupNotFound);
            }
            if (!string.Equals(g.GroupBlock, PermissionKinds.LegacyBlock, StringComparison.OrdinalIgnoreCase))
            {
                return Result<bool>.Fail(ConstantHelper.Message.GroupNotRetired);
            }
            string block = (request.GroupBlock ?? string.Empty).Trim().ToUpperInvariant();
            var blocks = BlockLabels();
            if (block.Length == 0 || block == PermissionKinds.LegacyBlock || (blocks.Count > 0 && !blocks.ContainsKey(block)))
            {
                return Result<bool>.Fail(ConstantHelper.Message.GroupBlockRequired);
            }
            g.GroupBlock = block;
            g.ModifiedDate = Svc<IClock>().Now;
            g.ModifiedBy = Svc<ICurrentActor>().Actor?.UserId;
            Audit(g.Id, ReactivateAction, string.Concat("Khối ", PermissionKinds.LegacyBlock, " → ", block));
            await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            return Result<bool>.Success(true, ConstantHelper.Message.GroupReactivated);
        }

        /// <summary>Tạo nhóm mới (tùy chọn chép quyền từ nhóm khác) – nhóm tạo tay là "Admin cấp tay", ngoài ma trận chuẩn.</summary>
        public async Task<IResult<Guid>> Copy(UserGroupCopyRequest request)
        {
            var db = _unitOfWork.DbContext;
            var req = new UserGroupRequest { Name = request.Name, Code = request.Code, GroupBlock = request.GroupBlock, Description = request.Description };
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                return Result<Guid>.Fail(ConstantHelper.Message.GroupCodeRequired);
            }
            if (await RulesAsync(req, null) is { } rule)
            {
                return Result<Guid>.Fail(rule);
            }
            if (string.Equals(req.GroupBlock, PermissionKinds.LegacyBlock, StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(req.GroupBlock))
            {
                return Result<Guid>.Fail(ConstantHelper.Message.GroupBlockRequired);
            }
            if (await db.UserGroup.AsNoTracking().AnyAsync(x => !x.IsDeleted && x.Name == req.Name))
            {
                return Result<Guid>.Fail(string.Format(ConstantHelper.Message.NameExist, req.Name));
            }
            UserGroup? from = null;
            if (request.FromId != null)
            {
                from = await db.UserGroup.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.FromId && !x.IsDeleted);
                if (from == null)
                {
                    return Result<Guid>.Fail(ConstantHelper.Message.GroupNotFound);
                }
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                DateTime now = Svc<IClock>().Now;
                Guid? actor = Svc<ICurrentActor>().Actor?.UserId;
                var g = new UserGroup { Id = Guid.NewGuid(), Name = req.Name, Code = req.Code, GroupBlock = req.GroupBlock, Description = req.Description, CreatedDate = now, CreatedBy = actor };
                db.UserGroup.Add(g);
                var source = from == null ? [] : await db.UserRole.AsNoTracking().Where(r => r.UserGroupId == from.Id && !r.IsDeleted).ToListAsync();
                var menus = await db.ObjectMenu.AsNoTracking().Where(m => !m.IsDeleted).Select(m => m.Id).ToListAsync();
                int copied = 0;
                foreach (var menuId in menus)
                {
                    var s = source.FirstOrDefault(r => r.ObjectMenuId == menuId);
                    db.UserRole.Add(new UserRole
                    {
                        Id = Guid.NewGuid(), UserGroupId = g.Id, ObjectMenuId = menuId, CreatedDate = now, CreatedBy = actor,
                        AllowAccess = s?.AllowAccess ?? false, AllowAdd = s?.AllowAdd ?? false, AllowEdit = s?.AllowEdit ?? false, AllowDelete = s?.AllowDelete ?? false,
                        AllowPrint = s?.AllowPrint ?? false, AllowExport = s?.AllowExport ?? false, AllowImport = s?.AllowImport ?? false,
                    });
                    copied += s?.AllowAccess == true ? 1 : 0;
                }
                if (from != null)
                {
                    Audit(g.Id, CopyAction, string.Format("Chép {0} dòng quyền từ nhóm {1} ({2})", copied, from.Name, from.Code));
                }
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
                return Result<Guid>.Success(g.Id, string.Format(ConstantHelper.Message.GroupCopied, g.Name, copied));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Copy: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        public Task<IResult<int>> ResetToStandard(UserGroupStatusRequest request) => _userRoleService.ResetToStandard(request.Id);
    }
}

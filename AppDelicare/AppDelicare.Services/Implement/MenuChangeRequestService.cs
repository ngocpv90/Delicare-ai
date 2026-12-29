#nullable enable
using AutoMapper;
using Dapper;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Globalization;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.Services.Implement
{
    public partial class MenuChangeRequestService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper, IReferenceGuard referenceGuard
        , IClock clock, ICurrentActor currentActor, IDocumentNumberService documentNumberService, IApprovalRequestService approvalRequestService, Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules, INotificationService notifications) : IMenuChangeRequestService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly IReferenceGuard _referenceGuard = referenceGuard;
        private readonly IClock _clock = clock;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;
        private readonly IApprovalRequestService _approvalRequestService = approvalRequestService;

        public async Task<IResults<MenuChangeRequestViewModel>> GetAll(MenuChangeRequestSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add("@OrderId", request.OrderId);
                dynamicParameters.Add("@MenuId", request.MenuId);
                dynamicParameters.Add("@OriginalDishId", request.OriginalDishId);
                dynamicParameters.Add("@RequestedDishId", request.RequestedDishId);
                dynamicParameters.Add("@ShiftId", request.ShiftId);
                dynamicParameters.Add("@RequestStatus", request.RequestStatus);
                dynamicParameters.Add(ConstantHelper.Page, request.Page);
                dynamicParameters.Add(ConstantHelper.PageSize, request.PageSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<MenuChangeRequestViewModel>("uspMenuChangeRequest_GetAll", dynamicParameters)).ToList();
                int i = 0;
                list.ForEach(x =>
                {
                    i++;
                    x.STT = (request.Page - 1) * request.PageSize + i;
                });
                return new Results<MenuChangeRequestViewModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.FirstOrDefault()?.TotalRow ?? 0
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                throw;
            }
        }

        public IResults<MenuChangeRequest> GetAllData()
        {
            try
            {
                var list = _unitOfWork.MenuChangeRequestRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<MenuChangeRequest>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.Count
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAllData: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<bool>> Save(MenuChangeRequestRequest request, string typeSave)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var result = string.Empty;
                switch (typeSave)
                {
      case ConstantHelper.TypeSave.Insert:
          result = await Insert(request, typeSave);
          break;
      case ConstantHelper.TypeSave.Update:
          result = await Update(request, typeSave);
          break;
      case ConstantHelper.TypeSave.Delete:
          result = await Delete(request.Id, typeSave);
          break;                    default:
                        result = "Loại thao tác lưu dữ liệu không hợp lệ.";
                        break;
                }
                _unitOfWork.CommitTransaction();
                if (!string.IsNullOrEmpty(result))
                {
                    return new Result<bool>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = result,
                        Data = false
                    };
                }
                return new Result<bool>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = typeSave == ConstantHelper.TypeSave.Delete ? ConstantHelper.Message.DeleteSuccess : ConstantHelper.Message.SaveSuccess,
                    Data = true
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Save: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>BE2.2: yêu cầu đổi món chỉ tạo qua <c>MenuChangeRequest/Create</c> (số PH-, người gửi, gửi duyệt MENU_CHANGE) – CRUD Insert không ghi.</summary>
        private Task<string> Insert(MenuChangeRequestRequest request, string typeSave)
            => Task.FromResult(ConstantHelper.Message.MenuChangeCrudBlocked);

        /// <summary>BE2.2: không sửa trực tiếp (nội dung đã gửi duyệt – hash); duyệt / từ chối / hủy qua hộp duyệt.</summary>
        private Task<string> Update(MenuChangeRequestRequest request, string typeSave)
            => Task.FromResult(ConstantHelper.Message.MenuChangeCrudBlocked);

        /// <summary>BE2.2: chỉ xóa (mềm) yêu cầu đã Từ chối / Hủy.</summary>
        private async Task<string> Delete(Guid? id, string typeSave)
        {
            if (id == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // T07: bản ghi đang được tham chiếu (quan hệ logic, truy vấn có tham số) → không cho xóa.
            if ((await _referenceGuard.FindUsagesAsync("MenuChangeRequest", (Guid)id)).Count > 0)
            {
                return ConstantHelper.Message.DeleteExistFail;
            }
            var delete = _unitOfWork.MenuChangeRequestRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if (delete.RequestStatus is not (MenuChangeStatus.Rejected or MenuChangeStatus.Cancelled))
            {
                return string.Format(ConstantHelper.Message.StatusActionInvalid, "xóa", "yêu cầu đổi món",
                    MenuChangeStatus.Label(MenuChangeStatus.Rejected) + " / " + MenuChangeStatus.Label(MenuChangeStatus.Cancelled), MenuChangeStatus.Label(delete.RequestStatus));
            }
            _unitOfWork.MenuChangeRequestRepository.Update(delete);
            await _unitOfWork.MenuChangeRequestRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        public async Task<IResult<MenuChangeRequest>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.MenuChangeRequestRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<MenuChangeRequest>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = null,
                    };
                }
                return new Result<MenuChangeRequest>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    Data = data,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                throw;
            }
        }

        // ============================================================ BE2.2 – yêu cầu đổi món (spec 6.4, Catalog 104)
        private static readonly string[] ClosedOrderStatuses = [OrderStatus.Cancelled, OrderStatus.Delivered, OrderStatus.Reconciled];

        private static string Num(decimal? v) => (v ?? 0m).ToString("0.####", CultureInfo.InvariantCulture);

        /// <summary>Thực đơn (trong <paramref name="menuIds"/>) có món <paramref name="dishId"/> ở thứ của ngày ăn.</summary>
        private async Task<List<Guid>> MenusWithDishAsync(IReadOnlyCollection<Guid> menuIds, Guid dishId, DateTime mealDate)
        {
            int dayOfWeek = MenuService.MenuDayOf(mealDate);
            return await _unitOfWork.DbContext.MenuLine.AsNoTracking()
                .Where(l => menuIds.Contains(l.MenuId) && !l.IsDeleted && l.DishId == dishId && l.DayOfWeek == dayOfWeek)
                .Select(l => l.MenuId).Distinct().ToListAsync();
        }

        /// <summary>
        /// Spec 6.4 POST change-requests (Catalog 104) – 1 transaction: kiểm lý do, món cũ / mới (khác nhau, đang dùng), số suất &gt; 0; có đơn → đơn chưa giao / chưa hủy,
        /// ngày ăn = ngày ăn của đơn, món cũ phải có trong thực đơn của đơn ở thứ đó, số suất trống = Σ suất dòng đơn có thực đơn đó, ca trống = ca của dòng (nếu 1 ca);
        /// không đơn → ngày ăn + số suất bắt buộc (đổi cho mọi đơn của ngày / ca). Số <c>PH-YYMMDD-NNNN</c>, RequestedBy = người đăng nhập, Chờ duyệt,
        /// ApprovalRequest MENU_CHANGE (engine T12, quyền mục <c>#/wf-inbox?type=menu-change-request</c>). Xin khách chấp thuận (G1) làm ngoài hệ thống (PROPOSED – D-51).
        /// </summary>
        public async Task<IResult<MenuChangeDetailModel>> Create(MenuChangeCreateRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                string? reason = request.Reason?.Trim();
                if (string.IsNullOrEmpty(reason) || reason.Length < 3)
                {
                    return Fail(ConstantHelper.Message.MenuChangeReasonRequired);
                }
                var dishIds = new[] { request.OriginalDishId, request.RequestedDishId };
                if (request.OriginalDishId == request.RequestedDishId
                    || await db.Dish.AsNoTracking().CountAsync(d => dishIds.Contains(d.Id) && !d.IsDeleted) != 2)
                {
                    return Fail(ConstantHelper.Message.MenuChangeDishRequired);
                }
                if (request.Quantity is <= 0)
                {
                    return Fail(ConstantHelper.Message.MenuChangeQuantityInvalid);
                }
                if (request.ShiftId is { } sid && !await db.Shift.AsNoTracking().AnyAsync(s => s.Id == sid && !s.IsDeleted))
                {
                    return Fail(string.Format(ConstantHelper.Message.NotExist, "Ca").Trim());
                }
                DateTime mealDate;
                Guid? menuId = request.MenuId is { } m && m != Guid.Empty ? m : null;
                Guid? shiftId = request.ShiftId;
                decimal? quantity = request.Quantity;
                if (request.OrderId is { } orderId && orderId != Guid.Empty)
                {
                    var order = await db.Order.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId && !o.IsDeleted);
                    if (order == null)
                    {
                        return Fail(ConstantHelper.Message.ReconcileOrderNotFound);
                    }
                    if (ClosedOrderStatuses.Contains(order.Status))
                    {
                        return Fail(string.Format(ConstantHelper.Message.MenuChangeOrderInvalid, order.OrderNumber ?? order.OrderNo, OrderStatus.Label(order.Status)));
                    }
                    mealDate = order.MealDate.Date;
                    if (request.MealDate is { } md && md.Date != mealDate)
                    {
                        return Fail(string.Format(ConstantHelper.Message.MenuChangeDateMismatch, mealDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                    }
                    var lines = await db.OrderLine.AsNoTracking().Where(l => l.OrderId == orderId && !l.IsDeleted && l.MenuId != null && l.Quantity > 0).ToListAsync();
                    var candidates = menuId != null ? [menuId.Value] : lines.Select(l => l.MenuId!.Value).Distinct().ToList();
                    var menus = await MenusWithDishAsync(candidates, request.OriginalDishId, mealDate);
                    if (menus.Count == 0)
                    {
                        return Fail(string.Format(ConstantHelper.Message.MenuChangeDishNotInMenu, mealDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                    }
                    menuId ??= menus.Count == 1 ? menus[0] : null;
                    var affected = lines.Where(l => menus.Contains(l.MenuId!.Value) && (shiftId == null || l.ShiftId == shiftId)).ToList();
                    quantity ??= affected.Sum(l => l.Quantity);
                    shiftId ??= affected.Select(l => l.ShiftId).Distinct().Count() == 1 ? affected[0].ShiftId : null;
                    if (quantity is not > 0)
                    {
                        return Fail(ConstantHelper.Message.MenuChangeQuantityInvalid);
                    }
                }
                else
                {
                    if (request.MealDate == null)
                    {
                        return Fail(string.Format(ConstantHelper.Message.NotExist, "Ngày ăn").Trim());
                    }
                    if (quantity == null)
                    {
                        return Fail(ConstantHelper.Message.MenuChangeQuantityInvalid);
                    }
                    mealDate = request.MealDate.Value.Date;
                    if (menuId != null && (await MenusWithDishAsync([menuId.Value], request.OriginalDishId, mealDate)).Count == 0)
                    {
                        return Fail(string.Format(ConstantHelper.Message.MenuChangeDishNotInMenu, mealDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                    }
                }
                // TDM-1 (D-224 l): bữa + lựa chọn – gửi lên thì dùng; trống → món cũ nằm đúng 1 bữa thì tự lấy, nhiều bữa → bắt chọn.
                int dow = MenuService.MenuDayOf(mealDate);
                var spots = await db.MenuLine.AsNoTracking()
                    .Where(l => !l.IsDeleted && l.DishId == request.OriginalDishId && l.DayOfWeek == dow && (menuId == null || l.MenuId == menuId))
                    .Select(l => new { l.MealType, Option = l.SequenceNo ?? 1 }).Distinct().ToListAsync();
                string? mealType = request.MealType?.Trim().ToUpperInvariant();
                int option = request.OptionNo is > 0 ? request.OptionNo.Value : 1;
                if (string.IsNullOrEmpty(mealType))
                {
                    var distinct = spots.Select(x => ((x.MealType ?? string.Empty).Trim().ToUpperInvariant(), x.Option)).Distinct().ToList();
                    if (distinct.Count > 1)
                    {
                        return Fail(string.Format(ConstantHelper.Message.MenuChangeMealRequired, mealDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                            string.Join(", ", distinct.Select(x => MenuService.MealLabel(x.Item1) + (distinct.Count(y => y.Item1 == x.Item1) > 1 ? " LC" + x.Option : string.Empty)))));
                    }
                    if (distinct.Count == 1)
                    {
                        (mealType, option) = distinct[0];
                    }
                }
                if (!string.IsNullOrEmpty(mealType))
                {
                    reason = MenuChangeScope.Tag(mealType, option, request.Quantity == null) + reason;
                }
                var entity = new MenuChangeRequest
                {
                    Id = Guid.NewGuid(),
                    RequestNo = await _documentNumberService.NextAsync(DocumentKind.MenuChange, _clock.Today),
                    OrderId = request.OrderId is { } oid && oid != Guid.Empty ? oid : null,
                    MenuId = menuId,
                    OriginalDishId = request.OriginalDishId,
                    RequestedDishId = request.RequestedDishId,
                    MealDate = mealDate,
                    ShiftId = shiftId,
                    Quantity = quantity,
                    Reason = reason,
                    RequestedBy = _currentActor.RequireActor().UserId,
                    RequestStatus = MenuChangeStatus.Pending,
                };
                _unitOfWork.MenuChangeRequestRepository.Add(entity);
                await _unitOfWork.MenuChangeRequestRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                var (approval, approvalError) = await _approvalRequestService.CreateAsync(MenuChangeStatus.BusinessType, entity.Id);
                if (approvalError != null)
                {
                    return Fail(approvalError);
                }
                _unitOfWork.CommitTransaction();
                return Result<MenuChangeDetailModel>.Success((await DetailAsync(entity.Id))!, string.Format(ConstantHelper.Message.MenuChangeSubmitted, entity.RequestNo, approval!.RequestNo));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }

            IResult<MenuChangeDetailModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                return Result<MenuChangeDetailModel>.Fail(message);
            }
        }

        private Task<ApprovalRequest?> LatestApprovalAsync(Guid id, bool pendingOnly)
            => _unitOfWork.DbContext.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == MenuChangeStatus.BusinessType && a.BusinessId == id && (!pendingOnly || ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus)))
                .OrderByDescending(a => a.RequestedAt).FirstOrDefaultAsync();

        /// <summary>Duyệt / từ chối qua engine T12 (<c>ApprovalRequestService.Decide</c>: quyền mục "Phê duyệt › Yêu cầu đổi món", hash, ApprovalDecision).</summary>
        public async Task<IResult<bool>> Decide(MenuChangeActionRequest request, bool approve)
        {
            try
            {
                var pending = await LatestApprovalAsync(request.Id, true);
                if (pending == null)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.MenuChangeNotPending, false);
                }
                return await _approvalRequestService.Decide(new ApprovalDecideRequest { Id = pending.Id, Approve = approve, Note = request.Note });
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Decide: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<MenuChangeDetailModel>> GetDetail(Guid id)
        {
            try
            {
                var detail = await DetailAsync(id);
                return detail == null ? Result<MenuChangeDetailModel>.Fail(ConstantHelper.Message.MenuChangeNotFound)
                    : Result<MenuChangeDetailModel>.Success(detail, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                throw;
            }
        }

        private async Task<MenuChangeDetailModel?> DetailAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            var r = await db.MenuChangeRequest.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (r == null)
            {
                return null;
            }
            var dishIds = new[] { r.OriginalDishId, r.RequestedDishId }.Where(x => x != null).Select(x => x!.Value).ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var order = r.OrderId is { } oid ? await db.Order.AsNoTracking().FirstOrDefaultAsync(o => o.Id == oid) : null;
            var approval = await LatestApprovalAsync(id, false);
            DateTime day = r.MealDate.Date, next = day.AddDays(1);
            var plan = await db.ProductionPlan.AsNoTracking().Where(p => !p.IsDeleted && p.ProductionDate >= day && p.ProductionDate < next)
                .OrderBy(p => p.CreatedDate).FirstOrDefaultAsync();
            var detail = new MenuChangeDetailModel
            {
                Request = r,
                StatusName = MenuChangeStatus.Label(r.RequestStatus),
                OrderNumber = order?.OrderNumber ?? order?.OrderNo,
                CustomerName = order == null ? null : await db.Customer.AsNoTracking().Where(c => c.Id == order.CustomerId).Select(c => c.DisplayName ?? c.Name).FirstOrDefaultAsync(),
                MenuCode = r.MenuId is { } mid ? await db.Menu.AsNoTracking().Where(m => m.Id == mid).Select(m => m.Code).FirstOrDefaultAsync() : null,
                OriginalDishName = r.OriginalDishId is { } o ? dishes.GetValueOrDefault(o) : null,
                RequestedDishName = r.RequestedDishId is { } q ? dishes.GetValueOrDefault(q) : null,
                ShiftCode = r.ShiftId is { } s ? await db.Shift.AsNoTracking().Where(x => x.Id == s).Select(x => x.Code).FirstOrDefaultAsync() : null,
                RequestedByName = r.RequestedBy is { } u ? await db.User.AsNoTracking().Where(x => x.Id == u).Select(x => x.UserName).FirstOrDefaultAsync() : null,
                ApprovalRequestId = approval?.Id,
                ApprovalRequestNo = approval?.RequestNo,
                ProductionPlanId = plan?.Id,
                ProductionPlanNumber = plan?.PlanNumber ?? plan?.PlanNo,
                ProductionPlanStatus = plan?.Status,
                PlanNeedsManualAction = plan != null && plan.Status != ProductionPlanStatus.Draft,
            };
            if (detail.PlanNeedsManualAction && r.RequestStatus is MenuChangeStatus.Pending or MenuChangeStatus.Approved)
            {
                detail.ListWarning.Add($"Kế hoạch {detail.ProductionPlanNumber} đang {ProductionPlanStatus.Label(plan!.Status)} – đổi món không tự áp vào lệnh sản xuất / mẻ đã lập, bếp trưởng xử lý tay");
            }
            return detail;
        }

        /// <summary>Nội dung được duyệt của MENU_CHANGE (sửa sau khi gửi → không duyệt được).</summary>
        public async Task<string?> BuildApprovalStateAsync(Guid id)
        {
            var r = await _unitOfWork.DbContext.MenuChangeRequest.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            return r == null ? null : JsonConvert.SerializeObject(new
            {
                r.Id, r.RequestStatus, r.OrderId, r.MenuId, r.OriginalDishId, r.RequestedDishId, MealDate = r.MealDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.ShiftId, Quantity = Num(r.Quantity), r.Reason,
            });
        }

        /// <summary>TDM-8: "Menu A → Menu B" ghi sau dấu đổi menu trong lý do.</summary>
        internal static string? SwapNames(string? reason)
        {
            string text = MenuChangeScope.Strip(reason) ?? string.Empty;
            int at = text.IndexOf(']');
            if (!text.StartsWith("[Đổi menu", StringComparison.Ordinal) || at < 0)
            {
                return null;
            }
            string rest = text[(at + 1)..].Trim();
            int dot = rest.IndexOf(" · ", StringComparison.Ordinal);
            return dot > 0 ? rest[..dot] : rest;
        }

        /// <summary>Tiêu đề hộp duyệt: số phiếu – món cũ → món mới – ngày ăn – số suất (– đơn).</summary>
        public async Task<string?> DescribeAsync(Guid id)
        {
            var detail = await DetailAsync(id);
            if (detail?.Request is not { } r)
            {
                return null;
            }
            var (meal, option, all) = MenuChangeScope.Parse(r.Reason);
            string mealText = meal == null ? string.Empty : $" bữa {MenuService.MealLabel(meal).ToLowerInvariant()}{(option is > 1 ? " LC" + option : string.Empty)}";
            if (MenuChangeScope.ParseSwap(r.Reason) is { } sw)
            {
                return $"Đổi menu {r.RequestNo}: {SwapNames(r.Reason) ?? sw.From + " → " + sw.To} – ngày ăn {r.MealDate:dd/MM/yyyy}{mealText} – mọi suất ({Num(r.Quantity)} suất lúc gửi)";
            }
            if (r.OriginalDishId == null)
            {
                return $"Bổ sung món {r.RequestNo}: {detail.RequestedDishName} – ngày ăn {r.MealDate:dd/MM/yyyy}{mealText} – mọi suất ({Num(r.Quantity)} suất lúc gửi)";
            }
            return $"Đổi món {r.RequestNo}: {detail.OriginalDishName} → {detail.RequestedDishName} – ngày ăn {r.MealDate:dd/MM/yyyy}{mealText} – {(all ? "mọi suất (" + Num(r.Quantity) + " suất lúc gửi)" : Num(r.Quantity) + " suất")}"
                + (detail.OrderNumber != null ? $" – đơn {detail.OrderNumber}" : string.Empty);
        }

        /// <summary>
        /// Engine (handler MENU_CHANGE) – duyệt: Đã duyệt + ApprovedBy / ApprovedAt; kế hoạch sản xuất của ngày còn <b>Nháp</b> → cập nhật dòng kế hoạch ngay
        /// (bớt món cũ tối đa số suất đổi, thêm / cộng món mới cùng ca); kế hoạch đã Duyệt / Phát hành → không sửa (chi tiết yêu cầu báo bếp trưởng xử lý tay).
        /// Kế hoạch sinh lại / MRP tính lại đều áp đổi món đã duyệt (<see cref="ProductionRules.ApplyMenuChanges"/>).
        /// </summary>
        public async Task<string?> ApproveFromEngineAsync(Guid id, Guid actorUserId)
        {
            var r = _unitOfWork.MenuChangeRequestRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (r == null || r.RequestStatus != MenuChangeStatus.Pending)
            {
                return ConstantHelper.Message.MenuChangeNotPending;
            }
            r.RequestStatus = MenuChangeStatus.Approved;
            r.ApprovedBy = actorUserId;
            r.ApprovedAt = _clock.Now;
            _unitOfWork.MenuChangeRequestRepository.Update(r);
            DateTime day = r.MealDate.Date, next = day.AddDays(1);
            if (MenuChangeScope.ParseSwap(r.Reason) is { } swap)
            {
                return await ApplySwapAsync(r, swap.To);
            }
            if (r.OriginalDishId == null)
            {
                return await ApplyAddDishAsync(r);
            }
            var plan = _unitOfWork.ProductionPlanRepository.GetAll().Where(p => !p.IsDeleted && p.ProductionDate >= day && p.ProductionDate < next)
                .OrderBy(p => p.CreatedDate).FirstOrDefault();
            if (plan == null)
            {
                return null;
            }
            if (plan.Status != ProductionPlanStatus.Draft)
            {
                // UI-6.13 (D-91 c): kế hoạch đã phát hành → không tự sửa; bot 🔴 bếp + kho + kế hoạch kèm món cũ → mới, số suất, ngày (xử lý tay).
                await AlertReleasedPlanAsync(r, plan);
                return null;
            }
            var lines = _unitOfWork.ProductionPlanLineRepository.GetAll().Where(l => l.ProductionPlanId == plan.Id && !l.IsDeleted).ToList();
            decimal remaining = r.Quantity ?? decimal.MaxValue, moved = 0m;
            foreach (var line in lines.Where(l => l.DishId == r.OriginalDishId && (r.ShiftId == null || l.ShiftId == null || l.ShiftId == r.ShiftId)))
            {
                decimal take = Math.Min(line.PlannedQuantity, remaining);
                if (take <= 0)
                {
                    continue;
                }
                line.PlannedQuantity -= take;
                line.PlannedQty = line.PlannedQuantity;
                remaining -= take;
                moved += take;
                _unitOfWork.ProductionPlanLineRepository.Update(line);
            }
            if (moved > 0)
            {
                var target = lines.FirstOrDefault(l => l.DishId == r.RequestedDishId && l.ShiftId == r.ShiftId)
                    ?? lines.FirstOrDefault(l => l.DishId == r.RequestedDishId && r.ShiftId == null);
                if (target == null)
                {
                    target = new ProductionPlanLine
                    {
                        Id = Guid.NewGuid(), ProductionPlanId = plan.Id, DishId = r.RequestedDishId!.Value, ShiftId = r.ShiftId, Status = ProductionPlanStatus.Draft,
                    };
                    _unitOfWork.ProductionPlanLineRepository.Add(target);
                }
                else
                {
                    _unitOfWork.ProductionPlanLineRepository.Update(target);
                }
                target.PlannedQuantity += moved;
                target.PlannedQty = target.PlannedQuantity;
            }
            return null;
        }

        /// <summary>
        /// TDM-4 (D-224 k, AC 9): duyệt bổ sung món – thêm <c>MenuLine</c> vào đúng thực đơn / thứ / bữa / lựa chọn (mọi suất của bữa, kể cả suất tăng sau).
        /// Nhu cầu mua + sản xuất đọc MenuLine nên tự có món mới ở lần tính kế tiếp; kế hoạch mua trừ phần đã có phiếu (OpenRequestLines) nên không cộng trùng.
        /// Kế hoạch SX ngày đó còn Nháp → thêm dòng món mới = số suất hiện tại của bữa; đã phát hành → báo bếp / kho xử lý tay.
        /// </summary>
        private async Task<string?> ApplyAddDishAsync(MenuChangeRequest r)
        {
            var (meal, option, _) = MenuChangeScope.Parse(r.Reason);
            if (r.MenuId is not { } menuId || meal == null || r.RequestedDishId is not { } dishId)
            {
                return ConstantHelper.Message.MenuCellInvalid;
            }
            int opt = option ?? 1, dow = MenuService.MenuDayOf(r.MealDate);
            var cell = _unitOfWork.MenuLineRepository.GetAll().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && (l.SequenceNo ?? 1) == opt && l.DayOfWeek == dow).ToList();
            bool lc = MenuService.IsLc(_unitOfWork.MenuRepository.GetSingle(m => m.Id == menuId));
            if (cell.All(l => l.DishId != dishId))
            {
                // NLC-3 (D-229): tuần nhiều lựa chọn – món bổ sung vào dòng "món thêm" (≥ 10) của lựa chọn; menu phụ chép theo khi bổ sung cho menu chính.
                int sort = lc ? MenuService.MealRank(meal) * 100 + Math.Max(MenuService.ExtraSlot, cell.Where(l => l.Note != MenuService.InheritNote && l.Note != MenuService.DrinkNote).Select(MenuService.SlotOf).DefaultIfEmpty(0).Max() + 1)
                    : cell.Count == 0 ? 1 : cell.Max(l => l.SortOrder) + 1;
                _unitOfWork.MenuLineRepository.Add(new MenuLine
                {
                    Id = Guid.NewGuid(), MenuId = menuId, DishId = dishId, MealType = meal, SequenceNo = opt, DayOfWeek = dow, PortionQty = 1m, IsRequired = true,
                    SortOrder = sort, Note = $"Bổ sung món {r.RequestNo}",
                });
                if (lc)
                {
                    await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    await MenuService.LcSyncDay(_unitOfWork, menuId, meal, dow);
                }
            }
            DateTime day = r.MealDate.Date, next = day.AddDays(1);
            // Dòng đơn đặt khi bữa chưa có món (MenuId trống) → gắn thực đơn chung để kế hoạch SX / nhu cầu mua / tin báo thấy món bổ sung (như Menu/Publish).
            if (_unitOfWork.MenuRepository.GetSingle(m => m.Id == menuId)?.MenuType == MenuScope.Common)
            {
                string[] open = [OrderStatus.Draft, OrderStatus.Submitted, OrderStatus.Confirmed, OrderStatus.Locked];
                var loose = (from l in _unitOfWork.OrderLineRepository.GetAll()
                             join o in _unitOfWork.OrderRepository.GetAll() on l.OrderId equals o.Id
                             where !l.IsDeleted && !o.IsDeleted && l.MenuId == null && l.MealType == meal && o.MealDate >= day && o.MealDate < next && open.Contains(o.Status!)
                             select l).ToList();
                foreach (var l in loose)
                {
                    l.MenuId = menuId;
                    l.MenuOptionNo ??= opt;
                    _unitOfWork.OrderLineRepository.Update(l);
                }
            }
            var plan = _unitOfWork.ProductionPlanRepository.GetAll().Where(p => !p.IsDeleted && p.ProductionDate >= day && p.ProductionDate < next)
                .OrderBy(p => p.CreatedDate).FirstOrDefault();
            if (plan == null)
            {
                return null;
            }
            if (plan.Status != ProductionPlanStatus.Draft)
            {
                await AlertReleasedPlanAsync(r, plan);
                return null;
            }
            decimal qty = (await ScopeAsync(menuId, meal, opt, day, true)).Lines.Sum(l => l.Qty);
            if (qty > 0 && !_unitOfWork.ProductionPlanLineRepository.GetAll().Any(l => l.ProductionPlanId == plan.Id && !l.IsDeleted && l.DishId == dishId && l.ShiftId == r.ShiftId))
            {
                _unitOfWork.ProductionPlanLineRepository.Add(new ProductionPlanLine
                {
                    Id = Guid.NewGuid(), ProductionPlanId = plan.Id, DishId = dishId, ShiftId = r.ShiftId, Status = ProductionPlanStatus.Draft, PlannedQuantity = qty, PlannedQty = qty,
                });
            }
            return null;
        }

        /// <summary>
        /// TDM-8 (D-224 o): duyệt đổi cả menu – ô (thực đơn, thứ, bữa, lựa chọn) thay toàn bộ món bằng món của menu mới (SourceMenuId = menu mới), nên mọi suất
        /// (kể cả tăng sau), kế hoạch SX sinh lại, nhu cầu mua, tin báo khách đều theo menu mới. Kế hoạch SX ngày đó còn Nháp → bớt món cũ / thêm món mới theo số suất
        /// hiện tại của bữa; đã phát hành → báo bếp / kho xử lý tay.
        /// </summary>
        private async Task<string?> ApplySwapAsync(MenuChangeRequest r, string toCode)
        {
            var (meal, option, _) = MenuChangeScope.Parse(r.Reason);
            var set = _unitOfWork.MenuRepository.GetAll().FirstOrDefault(m => !m.IsDeleted && m.MenuType == MenuSetRules.Type && m.Code == toCode);
            if (r.MenuId is not { } menuId || meal == null || set == null)
            {
                return ConstantHelper.Message.MenuCellInvalid;
            }
            int opt = option ?? 1, dow = MenuService.MenuDayOf(r.MealDate);
            var setLines = _unitOfWork.MenuLineRepository.GetAll().Where(l => l.MenuId == set.Id && !l.IsDeleted).OrderBy(l => l.SortOrder).ThenBy(l => l.CreatedDate).ToList();
            if (setLines.Count == 0)
            {
                return ConstantHelper.Message.MenuSetStopped;
            }
            var cell = _unitOfWork.MenuLineRepository.GetAll().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && (l.SequenceNo ?? 1) == opt && l.DayOfWeek == dow).ToList();
            var oldPortions = cell.GroupBy(l => l.DishId).ToDictionary(g => g.Key, g => g.Sum(l => l.PortionQty is > 0 ? l.PortionQty.Value : 1m));
            var newPortions = setLines.GroupBy(l => l.DishId).ToDictionary(g => g.Key, g => g.Sum(l => l.PortionQty is > 0 ? l.PortionQty.Value : 1m));
            if (MenuService.IsLc(_unitOfWork.MenuRepository.GetSingle(m => m.Id == menuId)))
            {
                // NLC-3 (D-229 d, f): tuần nhiều lựa chọn – món của menu xếp vào đúng dòng, chỉ chạm lựa chọn này, giữ đồ uống cả ngày; dòng chép đồng bộ lại.
                await MenuService.LcApplyLines(_unitOfWork, menuId, meal, opt, dow, set.Id, setLines.Select(l => (l.DishId, l.PortionQty, l.StandardQuantity)).ToList(), null);
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                await MenuService.LcSyncDay(_unitOfWork, menuId, meal, dow);
                newPortions = _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.SequenceNo == opt && l.DayOfWeek == dow).AsEnumerable()
                    .GroupBy(l => l.DishId).ToDictionary(g => g.Key, g => g.Sum(l => l.PortionQty is > 0 ? l.PortionQty.Value : 1m));
            }
            else
            {
                int sort = cell.Count == 0 ? MenuService.MealRank(meal) * 100 : cell.Min(l => l.SortOrder);
                foreach (var l in cell)
                {
                    l.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(l);
                }
                int i = 0;
                foreach (var l in setLines)
                {
                    _unitOfWork.MenuLineRepository.Add(new MenuLine
                    {
                        Id = Guid.NewGuid(), MenuId = menuId, DishId = l.DishId, MealType = meal, SequenceNo = opt, DayOfWeek = dow, SortOrder = sort + i++,
                        PortionQty = l.PortionQty is > 0 ? l.PortionQty : 1m, StandardQuantity = l.StandardQuantity, IsRequired = true, SourceMenuId = set.Id, Note = $"Đổi menu {r.RequestNo}",
                    });
                }
            }
            DateTime day = r.MealDate.Date, next = day.AddDays(1);
            var plan = _unitOfWork.ProductionPlanRepository.GetAll().Where(p => !p.IsDeleted && p.ProductionDate >= day && p.ProductionDate < next)
                .OrderBy(p => p.CreatedDate).FirstOrDefault();
            if (plan == null)
            {
                return null;
            }
            if (plan.Status != ProductionPlanStatus.Draft)
            {
                await AlertReleasedPlanAsync(r, plan);
                return null;
            }
            decimal qty = (await ScopeAsync(menuId, meal, opt, day)).Lines.Sum(l => l.Qty);
            if (qty <= 0)
            {
                return null;
            }
            var planLines = _unitOfWork.ProductionPlanLineRepository.GetAll().Where(l => l.ProductionPlanId == plan.Id && !l.IsDeleted).ToList();
            foreach (var dish in oldPortions.Keys.Union(newPortions.Keys))
            {
                decimal delta = qty * (newPortions.GetValueOrDefault(dish) - oldPortions.GetValueOrDefault(dish));
                if (delta < 0)
                {
                    decimal remaining = -delta;
                    foreach (var line in planLines.Where(l => l.DishId == dish && (r.ShiftId == null || l.ShiftId == null || l.ShiftId == r.ShiftId)))
                    {
                        decimal take = Math.Min(line.PlannedQuantity, remaining);
                        if (take <= 0)
                        {
                            continue;
                        }
                        line.PlannedQuantity -= take;
                        line.PlannedQty = line.PlannedQuantity;
                        remaining -= take;
                        _unitOfWork.ProductionPlanLineRepository.Update(line);
                    }
                }
                else if (delta > 0)
                {
                    var target = planLines.FirstOrDefault(l => l.DishId == dish && l.ShiftId == r.ShiftId);
                    if (target == null)
                    {
                        target = new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan.Id, DishId = dish, ShiftId = r.ShiftId, Status = ProductionPlanStatus.Draft };
                        _unitOfWork.ProductionPlanLineRepository.Add(target);
                        planLines.Add(target);
                    }
                    else
                    {
                        _unitOfWork.ProductionPlanLineRepository.Update(target);
                    }
                    target.PlannedQuantity += delta;
                    target.PlannedQty = target.PlannedQuantity;
                }
            }
            return null;
        }

        /// <summary>Engine (handler MENU_CHANGE): từ chối → Từ chối; người gửi hủy → Đã hủy.</summary>
        public Task<string?> CloseFromEngineAsync(Guid id, bool cancelled)
        {
            var r = _unitOfWork.MenuChangeRequestRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (r == null || r.RequestStatus != MenuChangeStatus.Pending)
            {
                return Task.FromResult<string?>(ConstantHelper.Message.MenuChangeNotPending);
            }
            r.RequestStatus = cancelled ? MenuChangeStatus.Cancelled : MenuChangeStatus.Rejected;
            _unitOfWork.MenuChangeRequestRepository.Update(r);
            return Task.FromResult<string?>(null);
        }
    }
}

using AppDelicare.Data.Share;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Dapper;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using System.Text.RegularExpressions;
using AppDelicare.Model.Option;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement
{
    public partial class CustomerService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper
        , IAuditChangeService auditChangeService, IClock clock, IDocumentNumberService documentNumberService, ICurrentActor currentActor
        , IPackagingLedgerService packagingLedgerService, IOptions<BusinessRulesOptions> rules, IPermissionService permissionService
        , ITaxCodeLookupService taxCodeLookup) : ICustomerService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly IAuditChangeService _auditChangeService = auditChangeService;
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly BusinessRulesOptions _rules = rules.Value;

        /// <summary>MA-1.2: mã vừa cấp khi thêm mới – báo kèm trong thông báo thành công (D-63 j).</summary>
        private string? _createdCode;
        /// <summary>UI-5.8: bản ghi tạo kèm khách mới (liên hệ chính, điểm giao) – nối vào thông báo thành công.</summary>
        private readonly List<string> _createdExtras = [];

        public async Task<IResults<CustomerViewModel>> GetAll(CustomerSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add("@CompanyId", request.CompanyId);
                dynamicParameters.Add("@Code", request.Code);
                dynamicParameters.Add("@Name", request.Name);
                dynamicParameters.Add("@TaxCode", request.TaxCode);
                dynamicParameters.Add("@Phone", request.Phone);
                dynamicParameters.Add("@Email", request.Email);
                //dynamicParameters.Add("@Address", request.Address);
                dynamicParameters.Add("@CustomerType", request.CustomerType);
                dynamicParameters.Add("@Status", request.Status);
                //dynamicParameters.Add("@Note", request.Note);
                dynamicParameters.Add(ConstantHelper.Page, request.Page);
                dynamicParameters.Add(ConstantHelper.PageSize, request.PageSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<CustomerViewModel>("uspCustomer_GetAll", dynamicParameters)).ToList();
                if (list.Count != 0)
                {
                    int i = 0;
                    list.ForEach(x =>
                    {
                        i++;
                        x.STT = (request.Page - 1) * request.PageSize + i;
                    });
                }
                return new Results<CustomerViewModel>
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

        public IResults<Customer> GetAllData()
        {
            try
            {
                var list = _unitOfWork.CustomerRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<Customer>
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

        public async Task<IResult<bool>> Save(CustomerRequest request, string typeSave)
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
                        break;
                    default:
                        result = "Loại thao tác lưu dữ liệu không hợp lệ.";
                        break;
                }
                // CUST-1.A: lỗi nghiệp vụ (vd dòng liên hệ / điểm giao sai sau khi đã ghi đầu khách) → lùi cả transaction, không ghi dở.
                if (!string.IsNullOrEmpty(result))
                {
                    _unitOfWork.RollbackTransaction();
                }
                else
                {
                    _unitOfWork.CommitTransaction();
                }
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
                    ResponseMessage = typeSave == ConstantHelper.TypeSave.Delete ? ConstantHelper.Message.DeleteSuccess
                        : _createdCode != null ? string.Join(" · ", new[] { string.Format(ConstantHelper.Message.SaveSuccessWithCode, "khách hàng", _createdCode) }.Concat(_createdExtras))
                        : _updatedMessage ?? ConstantHelper.Message.SaveSuccess,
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


        private static DocumentKind CodeKind(string? type) => type == CustomerTypes.Individual ? DocumentKind.CustomerIndividual : DocumentKind.CustomerBusiness;

        /// <summary>D-63 h: công ty của người tạo = công ty của nhân viên gắn với tài khoản (GAP-HR-02); không tìm được → giá trị gửi lên.</summary>
        private async Task<Guid?> CreatorCompanyAsync()
        {
            if (_currentActor.Actor is not { } actor)
            {
                return null;
            }
            var employee = await HrRules.ResolveEmployeeAsync(_unitOfWork.DbContext, actor.UserId);
            return employee?.CompanyId;
        }


        private async Task<string> Delete(Guid? id, string typeSave)
        {
            if (id == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // T07: ReferenceGuard (quan hệ logic, truy vấn có tham số) thay SQL động uspSystem_ExecuteQuery (A10).
            if (await _auditChangeService.IsReferencedAsync(nameof(Customer), (Guid)id))
            {
                return ConstantHelper.Message.DeleteExistFail;
            }
            var delete = _unitOfWork.CustomerRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            _unitOfWork.CustomerRepository.Update(delete);
            await _unitOfWork.CustomerRepository.CommitAsync(typeSave);
            return string.Empty;
        }



        /// <summary>
        /// UI-2 (D-66 b, d, f1): tên chi nhánh / NV phụ trách, hạn hợp đồng gần nhất, phản ánh quá hạn, khay ở khách + thất thoát, khối "Cần chú ý".
        /// Ngưỡng: hợp đồng còn ≤ 30 ngày; thất thoát khay theo ngưỡng sổ bao bì; chưa chốt đơn ngày mai từ (giờ chốt – 1) giờ (mặc định 19:00).
        /// </summary>
        private async Task FillProfileAsync(CustomerOverviewModel model, Customer customer, List<Contract> contracts,
            List<(string? Status, DateTime? SlaDueAt)> complaints, DateTime today, DateTime now)
        {
            var db = _unitOfWork.DbContext;
            if (customer.BranchId is { } branchId)
            {
                model.BranchName = await db.OrganizationUnit.AsNoTracking().Where(x => x.Id == branchId).Select(x => x.Name).FirstOrDefaultAsync();
            }
            if (customer.UserAssignId is { } userId)
            {
                var user = await db.User.AsNoTracking().Where(x => x.Id == userId).Select(x => new { x.UserName, x.PersonId }).FirstOrDefaultAsync();
                string? person = user?.PersonId is { } pid ? await db.Person.AsNoTracking().Where(p => p.Id == pid).Select(p => p.FullName).FirstOrDefaultAsync() : null;
                model.UserAssignName = person ?? user?.UserName;
            }
            var active = contracts.Where(c => IsActiveContract(c, today)).ToList();
            model.NearestContractEndDate = active.Where(c => c.EffectiveTo != null).Select(c => c.EffectiveTo!.Value.Date).OrderBy(d => d).Cast<DateTime?>().FirstOrDefault();
            model.DaysToContractEnd = model.NearestContractEndDate is { } end ? (int)(end - today).TotalDays : null;
            model.OverdueComplaintCount = complaints.Count(c => !ComplaintStatus.Done.Contains(c.Status) && c.SlaDueAt != null && c.SlaDueAt < now);

            var balance = await packagingLedgerService.GetBalance(new PackagingBalanceRequest { CustomerId = customer.Id });
            var items = balance.Data?.ListItem ?? [];
            model.ContainersAtCustomer = items.Sum(i => i.Outstanding);
            model.PackagingLossRatePct = items.Where(i => i.LossRatePct != null).Select(i => i.LossRatePct).DefaultIfEmpty(null).Max();
            model.PackagingLossThresholdPct = items.Select(i => i.LossThresholdPct).DefaultIfEmpty(0m).Max();

            var alerts = model.ListAlert;
            foreach (var c in active.Where(c => c.EffectiveTo != null && (c.EffectiveTo.Value.Date - today).TotalDays <= 30).OrderBy(c => c.EffectiveTo))
            {
                int days = (int)(c.EffectiveTo!.Value.Date - today).TotalDays;
                alerts.Add(new CustomerAlertModel
                {
                    Code = "CONTRACT_EXPIRING", Severity = days <= 7 ? "HIGH" : "MEDIUM", Screen = "crm-contract",
                    Message = string.Format(ConstantHelper.Message.CustomerAlertContractExpiring, c.ContractNumber ?? c.ContractNo, days),
                });
            }
            if (model.OverdueComplaintCount > 0)
            {
                alerts.Add(new CustomerAlertModel { Code = "COMPLAINT_OVERDUE", Severity = "HIGH", Screen = "log-complaint",
                    Message = string.Format(ConstantHelper.Message.CustomerAlertComplaintOverdue, model.OverdueComplaintCount) });
            }
            if (items.Any(i => i.IsOverThreshold))
            {
                alerts.Add(new CustomerAlertModel { Code = "PACKAGING_LOSS", Severity = "MEDIUM", Screen = "log-packaging-ledger",
                    Message = string.Format(ConstantHelper.Message.CustomerAlertPackagingLoss, model.PackagingLossRatePct, model.PackagingLossThresholdPct) });
            }
            if (active.Count > 0 && now.Hour >= Math.Max(0, _rules.OrderCutoffHourPreviousDay - 1))
            {
                DateTime tomorrow = today.AddDays(1);
                var tomorrowOrders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.CustomerId == customer.Id && o.MealDate >= tomorrow && o.MealDate < tomorrow.AddDays(1) && o.Status != OrderStatus.Cancelled)
                    .Select(o => o.Status).ToListAsync();
                if (tomorrowOrders.Count == 0 || tomorrowOrders.Any(s => s is OrderStatus.Draft or OrderStatus.Submitted))
                {
                    alerts.Add(new CustomerAlertModel { Code = "ORDER_NOT_LOCKED", Severity = "HIGH", Screen = "crm-order",
                        Message = string.Format(tomorrowOrders.Count == 0 ? ConstantHelper.Message.CustomerAlertNoOrderTomorrow : ConstantHelper.Message.CustomerAlertOrderNotConfirmed,
                            tomorrow.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture), _rules.OrderCutoffHourPreviousDay) });
                }
            }
            if (model.ListLocation.Count == 0)
            {
                alerts.Add(new CustomerAlertModel { Code = "NO_DELIVERY_LOCATION", Severity = "MEDIUM", Screen = "crm-customer", Message = ConstantHelper.Message.CustomerAlertNoLocation });
            }
            if (!model.ListContact.Any(x => x.IsPrimary == true))
            {
                alerts.Add(new CustomerAlertModel { Code = "NO_PRIMARY_CONTACT", Severity = "LOW", Screen = "crm-contact", Message = ConstantHelper.Message.CustomerAlertNoPrimaryContact });
            }
        }

        /// <summary>UI-2 (D-66 f2): suất đặt / giao / nhận / phục vụ theo ngày ăn + cơ cấu loại suất.</summary>
        public async Task<IResult<CustomerTrendModel>> GetTrend(Guid id, DateTime? from, DateTime? to)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                if (!await db.Customer.AsNoTracking().AnyAsync(x => x.Id == id && !x.IsDeleted))
                {
                    return Result<CustomerTrendModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                DateTime end = (to ?? clock.Today).Date, start = (from ?? end.AddDays(-29)).Date;
                if (start > end || (end - start).TotalDays > 366)
                {
                    return Result<CustomerTrendModel>.Fail(ConstantHelper.Message.CustomerTrendRangeInvalid);
                }
                DateTime endExcl = end.AddDays(1);
                var orders = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.CustomerId == id && o.MealDate >= start && o.MealDate < endExcl && o.Status != OrderStatus.Cancelled)
                    .Select(o => new { o.Id, o.MealDate }).ToListAsync();
                var orderIds = orders.Select(o => o.Id).ToList();
                var dayOf = orders.ToDictionary(o => o.Id, o => o.MealDate.Date);
                var lines = await db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.OrderId))
                    .Select(l => new { l.OrderId, l.MealType, l.Quantity }).ToListAsync();
                var pods = await (from p in db.ProofOfDelivery.AsNoTracking()
                                  join d in db.DeliveryOrder.AsNoTracking() on p.DeliveryOrderId equals d.Id
                                  where !p.IsDeleted && !d.IsDeleted && orderIds.Contains(d.OrderId)
                                  select new { d.OrderId, Delivered = p.DeliveredQuantity ?? p.DeliveredQty ?? 0m, Accepted = p.AcceptedQuantity ?? p.AcceptedQty ?? 0m }).ToListAsync();
                var recs = await db.OrderReconciliation.AsNoTracking().Where(r => !r.IsDeleted && orderIds.Contains(r.OrderId))
                    .Select(r => new { r.OrderId, r.AcceptedQuantity }).ToListAsync();
                var model = new CustomerTrendModel { From = start, To = end };
                for (DateTime d = start; d <= end; d = d.AddDays(1))
                {
                    var ids = dayOf.Where(x => x.Value == d).Select(x => x.Key).ToHashSet();
                    model.ListDay.Add(new CustomerTrendDayModel
                    {
                        Date = d,
                        Ordered = lines.Where(l => ids.Contains(l.OrderId)).Sum(l => l.Quantity),
                        Delivered = pods.Where(p => ids.Contains(p.OrderId)).Sum(p => p.Delivered),
                        Accepted = pods.Where(p => ids.Contains(p.OrderId)).Sum(p => p.Accepted),
                        Served = recs.Where(r => ids.Contains(r.OrderId)).Sum(r => r.AcceptedQuantity),
                    });
                }
                model.ListMealType = lines.GroupBy(l => string.IsNullOrWhiteSpace(l.MealType) ? "(khác)" : l.MealType!)
                    .Select(g => new CustomerTrendMealTypeModel { MealType = g.Key, Quantity = g.Sum(x => x.Quantity) })
                    .OrderByDescending(x => x.Quantity).ToList();
                return Result<CustomerTrendModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTrend: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Hợp đồng hiệu lực tại ngày: Active và trong khoảng hiệu lực.</summary>
        private static bool IsActiveContract(Contract c, DateTime day)
            => c.Status == ContractStatus.Active && c.EffectiveFrom.Date <= day && (c.EffectiveTo == null || c.EffectiveTo.Value.Date >= day);

        /// <summary>UI-1.2 (D-64): 4 thẻ của danh sách khách hàng – lọc giống danh sách (chi nhánh, loại, tìm theo mã / tên / SĐT / MST).</summary>
        public async Task<IResult<CustomerSummaryModel>> GetSummary(Guid? branchId, string? customerType, string? searchText)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var q = db.Customer.AsNoTracking().Where(x => !x.IsDeleted);
                if (branchId is { } b && b != Guid.Empty)
                {
                    q = q.Where(x => x.BranchId == b);
                }
                if (!string.IsNullOrWhiteSpace(customerType))
                {
                    string t = customerType.Trim();
                    q = q.Where(x => x.CustomerType == t);
                }
                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    string s = searchText.Trim();
                    q = q.Where(x => x.Code!.Contains(s) || x.Name!.Contains(s) || x.DisplayName!.Contains(s) || x.PhoneNumber!.Contains(s) || x.TaxCode!.Contains(s));
                }
                var rows = await q.Select(x => new { x.Id, x.Status }).ToListAsync();
                var idList = rows.Select(x => x.Id).ToList();
                DateTime today = clock.Today, since = today.AddDays(-7);
                var contracts = await db.Contract.AsNoTracking().Where(c => !c.IsDeleted && idList.Contains(c.CustomerId) && c.Status == ContractStatus.Active).ToListAsync();
                decimal meals = await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && idList.Contains(o.CustomerId) && o.MealDate >= since && o.MealDate < today && CompletedOrderStatuses.Contains(o.Status!))
                    .SumAsync(o => o.TotalQuantity) ?? 0m;
                return Result<CustomerSummaryModel>.Success(new CustomerSummaryModel
                {
                    TotalCount = rows.Count,
                    ActiveCount = rows.Count(x => x.Status == "Active"),
                    ActiveContractCount = contracts.Count(c => IsActiveContract(c, today)),
                    AvgMealsPerDay7d = Math.Round(meals / 7m, 1),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSummary: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>UI-5 (D-63 r): chi nhánh (chỉ loại BRANCH), NV phụ trách (tài khoản đang hoạt động, tên từ Person), danh mục, cờ chi nhánh bắt buộc.</summary>
        public async Task<IResult<CustomerFormOptionsModel>> GetFormOptions()
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var branches = await db.OrganizationUnit.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.UnitType == OrganizationUnitService.BranchType)
                    .OrderBy(x => x.Name).Select(x => new { x.Id, x.Code, x.Name }).ToListAsync();
                // FIX-E2E-1.6 (D-163 f – #9): NV phụ trách = tài khoản nội bộ đang hoạt động, có hồ sơ người (bỏ admin / system / agent / khách),
                // thuộc nhóm quyền Sửa được màn Khách hàng (ma trận quyền cũ – không theo tên nhóm).
                var salesGroups = await (from ur in db.UserRole.AsNoTracking()
                                         join m in db.ObjectMenu.AsNoTracking() on ur.ObjectMenuId equals m.Id
                                         where m.MetaLink == "#/crm-customer" && ur.AllowAccess == true && ur.AllowEdit == true
                                         select ur.UserGroupId).Distinct().ToListAsync();
                var users = await db.User.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.IsActive && !x.IsAdmin && x.PersonId != null && x.AccountType != "CUSTOMER"
                        && db.UserClaim.Any(c => c.UserId == x.Id && !c.IsDeleted && c.UserGroupId != null && salesGroups.Contains(c.UserGroupId.Value)))
                    .Select(x => new { x.Id, x.UserName, x.PersonId }).ToListAsync();
                var personIds = users.Where(x => x.PersonId != null).Select(x => x.PersonId!.Value).Distinct().ToList();
                var names = await db.Person.AsNoTracking().Where(p => personIds.Contains(p.Id)).Select(p => new { p.Id, p.FullName }).ToDictionaryAsync(p => p.Id, p => p.FullName);
                static List<CustomerFormOptionItem> Items(IEnumerable<CatalogItem> list) => [.. list.Select(x => new CustomerFormOptionItem { Code = x.Code, Name = x.Name })];
                var model = new CustomerFormOptionsModel
                {
                    BranchRequired = branches.Count > 0,
                    TaxCodeLookupEnabled = taxCodeLookup.Enabled,
                    ListBranch = [.. branches.Select(x => new CustomerFormOptionItem { Code = x.Id.ToString(), Name = x.Name ?? x.Code ?? string.Empty, Hint = x.Code })],
                    ListAssignee = [.. users
                        .Select(x => new CustomerFormOptionItem
                        {
                            Code = x.Id.ToString(),
                            Name = x.PersonId is { } pid && names.TryGetValue(pid, out var n) && !string.IsNullOrWhiteSpace(n) ? n! : x.UserName ?? string.Empty,
                            Hint = x.UserName,
                        })
                        .OrderBy(x => x.Name, StringComparer.CurrentCulture)],
                    Catalogs = new Dictionary<string, List<CustomerFormOptionItem>>
                    {
                        ["Industry"] = Items(CustomerCatalogs.Industry),
                        ["CompanySize"] = Items(CustomerCatalogs.CompanySize),
                        ["Gender"] = Items(CustomerCatalogs.Gender),
                        ["Source"] = Items(CustomerCatalogs.Source),
                        ["Status"] = Items(CustomerCatalogs.Status),
                    },
                };
                return Result<CustomerFormOptionsModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetFormOptions: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// UI-2R (D-69 c–d): quyền xem thông tin cá nhân (ngày sinh, CCCD + ngày / nơi cấp của khách cá nhân – chỉ người có quyền Sửa crm-customer;
        /// lọc ở máy chủ), tên người tạo / cập nhật, suất / ngày theo điểm giao (30 ngày đã qua).
        /// </summary>
        private async Task FillInfoPanelAsync(CustomerOverviewModel model, Customer customer, IQueryable<Order> orders, DateTime today)
        {
            var db = _unitOfWork.DbContext;
            model.CanViewPersonal = _currentActor.Actor is not { } actor
                || permissionService.IsAllowed(await permissionService.GetAsync(actor.UserId), "crm-customer", PermissionAction.Edit);
            if (!model.CanViewPersonal)
            {
                // Bản sao tách khỏi DbContext – không đụng bản ghi đang theo dõi.
                db.Entry(customer).State = EntityState.Detached;
                customer.DateOfBirth = null;
                customer.IdentityNumber = null;
                customer.IdentityDate = null;
                customer.IdentityPlace = null;
            }
            var names = await InfoPanelRules.UserNamesAsync(db, [customer.CreatedBy, customer.ModifiedBy]);
            model.CreatedByName = names.NameOf(customer.CreatedBy);
            model.ModifiedByName = names.NameOf(customer.ModifiedBy);
            DateTime since = today.AddDays(-30);
            var perLocation = await orders.Where(o => o.DeliveryLocationId != null && o.MealDate >= since && o.MealDate < today && CompletedOrderStatuses.Contains(o.Status!))
                .GroupBy(o => o.DeliveryLocationId!.Value).Select(g => new { g.Key, Total = g.Sum(o => o.TotalQuantity) ?? 0m }).ToListAsync();
            model.ListLocationStat = [.. perLocation.Select(x => new CustomerLocationStatModel { LocationId = x.Key, AvgMealsPerDay = Math.Round(x.Total / 30m, 0) })];
        }

        /// <summary>Đơn đã giao xong – dùng tính số suất trung bình 7 ngày.</summary>
        private static readonly string[] CompletedOrderStatuses = ["Delivered", "Reconciled"];

        /// <summary>T45R (spec 4.1): hồ sơ khách hàng 360° – liên hệ, điểm giao, hợp đồng + suất, 15 đơn gần nhất, KPI.</summary>
        public async Task<IResult<CustomerOverviewModel>> GetOverview(Guid id)
        {
            try
            {
                var customer = await _unitOfWork.CustomerRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (customer == null)
                {
                    return Result<CustomerOverviewModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var db = _unitOfWork.DbContext;
                var contracts = await db.Contract.AsNoTracking().Where(x => !x.IsDeleted && x.CustomerId == id).OrderByDescending(x => x.StartDate).ToListAsync();
                var contractIds = contracts.Select(x => x.Id).ToList();
                var meals = await db.ContractMeal.AsNoTracking().Where(m => !m.IsDeleted && contractIds.Contains(m.ContractId)).ToListAsync();
                var orders = db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.CustomerId == id);
                DateTime since = clock.Today /* Rà soát BE: giờ nghiệp vụ VN */.AddDays(-7);
                // UI-1: 7 ngày ĐÃ QUA (không gồm hôm nay / ngày tương lai) – khớp Customer/GetSummary.
                DateTime until = clock.Today;
                decimal meals7d = await orders.Where(o => o.MealDate >= since && o.MealDate < until && CompletedOrderStatuses.Contains(o.Status!)).SumAsync(o => o.TotalQuantity) ?? 0m;
                var model = new CustomerOverviewModel
                {
                    Customer = customer,
                    ListContact = await db.CustomerContact.AsNoTracking().Where(x => !x.IsDeleted && x.CustomerId == id).ToListAsync(),
                    ListLocation = await db.CustomerDeliveryLocation.AsNoTracking().Where(x => !x.IsDeleted && x.CustomerId == id).ToListAsync(),
                    ListContract = contracts.Select(x => new ContractOverviewModel
                    {
                        Id = x.Id, ContractNumber = x.ContractNumber, Name = x.Name, StartDate = x.StartDate, EndDate = x.EndDate, Status = x.Status,
                        ContractValue = x.ContractValue, PaymentTerm = x.PaymentTerm, ListMeal = meals.Where(m => m.ContractId == x.Id).ToList(),
                    }).ToList(),
                    ListRecentOrder = await orders.OrderByDescending(o => o.MealDate).Take(15).Select(o => new OrderBriefModel
                    {
                        Id = o.Id, OrderNumber = o.OrderNumber, MealDate = o.MealDate, DeliveryDate = o.DeliveryDate,
                        TotalQuantity = o.TotalQuantity, TotalAmount = o.TotalAmount, Status = o.Status,
                    }).ToListAsync(),
                    OrderCount = await orders.CountAsync(),
                    ReconciledRevenue = await (from r in db.OrderReconciliation.AsNoTracking()
                                               join o in db.Order.AsNoTracking() on r.OrderId equals o.Id
                                               where !r.IsDeleted && !o.IsDeleted && o.CustomerId == id
                                               select r.FinalAmount).SumAsync() ?? 0m,
                    ComplaintCount = await db.CustomerComplaint.AsNoTracking().CountAsync(x => !x.IsDeleted && x.CustomerId == id),
                    AvgMealsPerDay7d = Math.Round(meals7d / 7m, 1),
                };
                // UI-1.3 (D-64): thẻ chỉ số hồ sơ 360.
                DateTime today = clock.Today, now = clock.Now;
                model.ActiveContractCount = contracts.Count(c => IsActiveContract(c, today));
                var complaints = await db.CustomerComplaint.AsNoTracking().Where(x => !x.IsDeleted && x.CustomerId == id)
                    .Select(x => new { x.ComplaintStatus, x.SlaDueAt, x.ResolvedAt }).ToListAsync();
                model.OpenComplaintCount = complaints.Count(c => !ComplaintStatus.Done.Contains(c.ComplaintStatus));
                var withSla = complaints.Where(c => c.SlaDueAt != null).ToList();
                model.ComplaintOnTimePct = withSla.Count == 0 ? null : Math.Round(100m * withSla.Count(c =>
                    ComplaintStatus.Done.Contains(c.ComplaintStatus) ? c.ResolvedAt == null || c.ResolvedAt <= c.SlaDueAt : c.SlaDueAt >= now) / withSla.Count, 1);
                model.ReconciledOrderCount = await (from r in db.OrderReconciliation.AsNoTracking()
                                                    join o in db.Order.AsNoTracking() on r.OrderId equals o.Id
                                                    where !r.IsDeleted && !o.IsDeleted && o.CustomerId == id
                                                    select r.OrderId).Distinct().CountAsync();
                await FillProfileAsync(model, customer, contracts, complaints.Select(c => (c.ComplaintStatus, c.SlaDueAt)).ToList(), today, now);
                await FillInfoPanelAsync(model, customer, orders, today);
                return Result<CustomerOverviewModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetOverview: ", ex.ToString()));
                throw;
            }
        }
    }
}

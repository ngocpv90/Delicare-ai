using AutoMapper;
using Dapper;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;
using Microsoft.EntityFrameworkCore;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Implement
{
    public class WarehouseService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper
        , IAuditChangeService auditChangeService, IDocumentNumberService documentNumberService, ICurrentActor currentActor) : IWarehouseService
    {
        private readonly ICurrentActor _currentActor = currentActor;

        /// <summary>KHO-2.1 (D-164 l): kho trong phạm vi nhà máy của người đăng nhập (null = tất cả).</summary>
        private Task<HashSet<Guid>?> ScopeAsync() => WarehouseScope.AllowedWarehouseIdsAsync(_unitOfWork.DbContext, _currentActor.Actor?.UserId ?? Guid.Empty);
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;
        /// <summary>MA-1.3 (D-63): mã vừa cấp khi thêm mới – báo kèm trong thông báo thành công.</summary>
        private string? _createdCode;
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly IAuditChangeService _auditChangeService = auditChangeService;

        public async Task<IResults<WarehouseViewModel>> GetAll(WarehouseSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add("@CompanyId", request.CompanyId);
                dynamicParameters.Add("@OrganizationUnitId", request.OrganizationUnitId);
                dynamicParameters.Add("@WarehouseType", request.WarehouseType);
                dynamicParameters.Add(ConstantHelper.Page, request.Page);
                dynamicParameters.Add(ConstantHelper.PageSize, request.PageSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<WarehouseViewModel>("uspWarehouse_GetAll", dynamicParameters)).ToList();
                var scope = await ScopeAsync();
                int hidden = 0;
                if (scope != null)
                {
                    hidden = list.RemoveAll(x => !scope.Contains(x.Id));
                }
                if (list.Count != 0)
                {
                    int i = 0;
                    list.ForEach(x =>
                    {
                        i++;
                        x.STT = (request.Page - 1) * request.PageSize + i;
                    });
                }
                return new Results<WarehouseViewModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = Math.Max(0, (list.FirstOrDefault()?.TotalRow ?? 0) - hidden)
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                throw;
            }
        }

        public IResults<Warehouse> GetAllData()
        {
            try
            {
                var scope = ScopeAsync().GetAwaiter().GetResult();
                var list = _unitOfWork.WarehouseRepository.GetAll().Where(x => !x.IsDeleted).ToList().Where(x => scope == null || scope.Contains(x.Id)).ToList();
                return new Results<Warehouse>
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

        public async Task<IResult<bool>> Save(WarehouseRequest request, string typeSave)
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
                    ResponseMessage = typeSave == ConstantHelper.TypeSave.Delete ? ConstantHelper.Message.DeleteSuccess
                        : _createdCode != null ? string.Format(ConstantHelper.Message.SaveSuccessWithCode, "kho", _createdCode)
                        : ConstantHelper.Message.SaveSuccess,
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

        private async Task<string> Insert(WarehouseRequest request, string typeSave)
        {
            var insert = _mapper.Map<Warehouse>(request);
            // MA-1.3 (D-63): mã danh mục máy chủ tự sinh (…), bỏ qua giá trị gửi lên; không đổi sau khi cấp.
            insert.Code = await _documentNumberService.NextCodeAsync(DocumentKind.Warehouse);
            _createdCode = insert.Code;
            _unitOfWork.WarehouseRepository.Add(insert);
            await _unitOfWork.WarehouseRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        private async Task<string> Update(WarehouseRequest request, string typeSave)
        {
            var exist = _unitOfWork.WarehouseRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (request.Id == null || exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // MA-1.3 (D-63): mã không đổi sau khi cấp – bỏ qua giá trị gửi lên.
            request.Code = exist.Code;
            var update = _mapper.Map(request, exist);
            _unitOfWork.WarehouseRepository.Update(update);
            await _unitOfWork.WarehouseRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        private async Task<string> Delete(Guid? id, string typeSave)
        {
            if (id == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // T07: ReferenceGuard (quan hệ logic, truy vấn có tham số) thay SQL động uspSystem_ExecuteQuery (A10).
            if (await _auditChangeService.IsReferencedAsync(nameof(Warehouse), (Guid)id))
            {
                return ConstantHelper.Message.DeleteExistFail;
            }
            var delete = _unitOfWork.WarehouseRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            _unitOfWork.WarehouseRepository.Update(delete);
            await _unitOfWork.WarehouseRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        public async Task<IResult<Warehouse>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.WarehouseRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<Warehouse>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = null,
                    };
                }
                return new Result<Warehouse>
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

        /// <summary>T45R (spec 4.6): sơ đồ kho – khu bảo quản (ngưỡng nhiệt) → vị trí lưu trữ.</summary>
        public async Task<IResult<WarehouseLayoutModel>> GetLayout(Guid id)
        {
            try
            {
                var warehouse = await _unitOfWork.WarehouseRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (warehouse == null)
                {
                    return Result<WarehouseLayoutModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var zones = await _unitOfWork.StorageZoneRepository.GetAll().AsNoTracking().Where(z => !z.IsDeleted && z.WarehouseId == id).OrderBy(z => z.Code).ToListAsync();
                var zoneIds = zones.Select(z => z.Id).ToList();
                // StorageZoneId là cột mới, ZoneId là cột cũ (DEPRECATED_COLUMNS) – đọc cả hai.
                var locations = await _unitOfWork.StorageLocationRepository.GetAll().AsNoTracking()
                    .Where(l => !l.IsDeleted && ((l.StorageZoneId != null && zoneIds.Contains(l.StorageZoneId.Value)) || zoneIds.Contains(l.ZoneId)))
                    .OrderBy(l => l.Code).ToListAsync();
                return Result<WarehouseLayoutModel>.Success(new WarehouseLayoutModel
                {
                    Warehouse = warehouse,
                    ListZone = zones.Select(z => new StorageZoneLayoutModel
                    {
                        Zone = z,
                        ListLocation = locations.Where(l => (l.StorageZoneId ?? l.ZoneId) == z.Id).ToList(),
                    }).ToList(),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLayout: ", ex.ToString()));
                throw;
            }
        }
    }
}

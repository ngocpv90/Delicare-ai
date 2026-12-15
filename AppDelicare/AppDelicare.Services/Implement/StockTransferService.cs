#nullable enable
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

namespace AppDelicare.Services.Implement
{
    /// <summary>Sinh bằng CodeGen, bổ sung tay KHO-2.5 (nghiệp vụ ở <c>StockTransferService.Flow.cs</c>). Insert / Update chung bị chặn – phiếu chỉ đổi qua nút nghiệp vụ.</summary>
    public partial class StockTransferService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper, IReferenceGuard referenceGuard,
        ICurrentActor currentActor, IClock clock, IDocumentNumberService documentNumberService, IInventoryLedgerService ledger, IPermissionService permissionService,
        Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules) : IStockTransferService
    {
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly IClock _clock = clock;
        private readonly AppDelicare.Model.Option.BusinessRulesOptions _rules = rules.Value;
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;
        private readonly IInventoryLedgerService _ledger = ledger;
        private readonly IPermissionService _permissionService = permissionService;
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly IReferenceGuard _referenceGuard = referenceGuard;

        public async Task<IResults<StockTransferViewModel>> GetAll(StockTransferSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add("@FromWarehouseId", request.FromWarehouseId);
                dynamicParameters.Add("@ToWarehouseId", request.ToWarehouseId);
                dynamicParameters.Add("@Status", request.Status);
                dynamicParameters.Add(ConstantHelper.Page, request.Page);
                dynamicParameters.Add(ConstantHelper.PageSize, request.PageSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<StockTransferViewModel>("uspStockTransfer_GetAll", dynamicParameters)).ToList();
                int i = 0;
                list.ForEach(x =>
                {
                    i++;
                    x.STT = (request.Page - 1) * request.PageSize + i;
                });
                return new Results<StockTransferViewModel>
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

        public IResults<StockTransfer> GetAllData()
        {
            try
            {
                var list = _unitOfWork.StockTransferRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<StockTransfer>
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

        public async Task<IResult<bool>> Save(StockTransferRequest request, string typeSave)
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

        // KHO-2.5: phiếu chuyển có số G1 + máy trạng thái – tạo qua Create (không qua CRUD chung).
        private static Task<string> Insert(StockTransferRequest request, string typeSave) => Task.FromResult(ConstantHelper.Message.TransferUseActions);

        private async Task<string> Update(StockTransferRequest request, string typeSave)
        {
            var exist = _unitOfWork.StockTransferRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (request.Id == null || exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // KHO-2.5: chỉ sửa ghi chú khi còn Nháp; trạng thái / số / kho đổi bằng nút nghiệp vụ.
            if (exist.Status != StockTransferStatus.Draft)
            {
                return ConstantHelper.Message.TransferUseActions;
            }
            request.TransferNumber = exist.TransferNumber;
            request.Status = exist.Status;
            request.ShippedAt = exist.ShippedAt;
            request.ShippedBy = exist.ShippedBy;
            request.ReceivedAt = exist.ReceivedAt;
            request.ReceivedBy = exist.ReceivedBy;
            var entity = _mapper.Map(request, exist);
            _unitOfWork.StockTransferRepository.Update(entity);
            await _unitOfWork.StockTransferRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        private async Task<string> Delete(Guid? id, string typeSave)
        {
            if (id == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // T07: bản ghi đang được tham chiếu (quan hệ logic, truy vấn có tham số) → không cho xóa.
            if ((await _referenceGuard.FindUsagesAsync("StockTransfer", (Guid)id)).Count > 0)
            {
                return ConstantHelper.Message.DeleteExistFail;
            }
            var delete = _unitOfWork.StockTransferRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // KHO-2.5: chỉ xóa phiếu Nháp (đã xuất → Hủy để hàng về lại kho đi).
            if (delete.Status != StockTransferStatus.Draft)
            {
                return string.Format(ConstantHelper.Message.TransferNotDraft, delete.TransferNumber);
            }
            _unitOfWork.StockTransferRepository.Update(delete);
            await _unitOfWork.StockTransferRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        public async Task<IResult<StockTransfer>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.StockTransferRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<StockTransfer>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = null,
                    };
                }
                return new Result<StockTransfer>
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
    }
}

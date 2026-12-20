using AutoMapper;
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

namespace AppDelicare.Services.Implement
{
    public partial class UserGroupService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IUserRoleService userRoleService
        , IMapper mapper, IAuditChangeService auditChangeService, IServiceProvider services) : IUserGroupService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IUserRoleService _userRoleService = userRoleService;
        private readonly IMapper _mapper = mapper;
        private readonly IAuditChangeService _auditChangeService = auditChangeService;
        private readonly IServiceProvider _services = services;

        public async Task<IResults<UserGroupViewModel>> GetAll(UserGroupSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add(ConstantHelper.Page, request.Page);
                dynamicParameters.Add(ConstantHelper.PageSize, request.PageSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<UserGroupViewModel>("uspUserGroup_GetAll", dynamicParameters)).ToList();
                if (list.Count != 0)
                {
                    int i = 0;
                    list.ForEach(x =>
                    {
                        i++;
                        x.STT = (request.Page - 1) * request.PageSize + i;
                    });
                }
                return new Results<UserGroupViewModel>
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

        public IResults<UserGroup> GetAllData()
        {
            try
            {
                var list = _unitOfWork.UserGroupRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<UserGroup>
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

        public async Task<IResult<UserGroup>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.UserGroupRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<UserGroup>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = data,
                    };
                }
                return new Result<UserGroup>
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

        public async Task<IResult<bool>> Save(UserGroupRequest request, string typeSave)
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

        private async Task<string> Insert(UserGroupRequest request, string typeSave)
        {
            if (await RulesAsync(request, null) is { } rule)
            {
                return rule;
            }
            var checkDuplicate = _unitOfWork.UserGroupRepository.GetSingle(x => x.Name == request.Name && !x.IsDeleted);
            if (checkDuplicate != null)
            {
                return string.Format(ConstantHelper.Message.NameExist, request.Name);
            }
            var insert = _mapper.Map<UserGroup>(request);
            _unitOfWork.UserGroupRepository.Add(insert);
            await _unitOfWork.UserGroupRepository.CommitAsync(typeSave);
            await _userRoleService.Insert(insert.Id);
            return string.Empty;
        }

        private async Task<string> Update(UserGroupRequest request, string typeSave)
        {
            var exist = _unitOfWork.UserGroupRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (string.IsNullOrEmpty(request.Id.ToString()) || exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if (await RulesAsync(request, exist) is { } rule)
            {
                return rule;
            }
            var checkDuplicate = _unitOfWork.UserGroupRepository.GetSingle(x => x.Id != request.Id && x.Name == request.Name && !x.IsDeleted);
            if (checkDuplicate != null)
            {
                return string.Format(ConstantHelper.Message.NameExist, request.Name);
            }
            var update = _mapper.Map(request, exist);
            _unitOfWork.UserGroupRepository.Update(update);
            await _unitOfWork.UserGroupRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        private async Task<string> Delete(Guid? id, string typeSave)
        {
            if (string.IsNullOrEmpty(id.ToString()))
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // T07: ReferenceGuard thay SQL động (A10). UserRole của nhóm bị xóa kèm nên bỏ qua.
            if (await _auditChangeService.IsReferencedAsync(nameof(UserGroup), id.GetValueOrDefault(), nameof(UserRole)))
            {
                return ConstantHelper.Message.DeleteExistFail;
            }
            var delete = _unitOfWork.UserGroupRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // ADM-GRP-1 (D-206): API xóa cũ cũng phải qua 4 điều kiện như UserGroup/DeleteGroup (không xóa nhóm chuẩn / còn tài khoản / nhóm duyệt / agent soi).
            if (await DeleteReasonsAsync(delete) is { Count: > 0 } reasons)
            {
                return string.Format(ConstantHelper.Message.GroupDeleteBlocked, string.Join("; ", reasons));
            }
            _unitOfWork.UserGroupRepository.Update(delete);
            await _unitOfWork.UserGroupRepository.CommitAsync(typeSave);
            await _userRoleService.DeleteByUserGroupId(id ?? Guid.Parse(string.Empty));
            return string.Empty;
        }
    }
}

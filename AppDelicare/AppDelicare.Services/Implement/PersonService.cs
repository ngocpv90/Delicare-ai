using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Model.ViewModels.Custom;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.Services.Implement
{
    public class PersonService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper
        , IImportService importService, IOptions<AppSettingHelper> options, IAuditChangeService auditChangeService
        , IUserService userService, Data.Share.IAuthenticatedService authenticatedService) : IPersonService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly IImportService _importService = importService;
        private readonly AppSettingHelper _appSettingHelper = options.Value;
        private readonly IUserService _userService = userService;
        private readonly Data.Share.IAuthenticatedService _authenticatedService = authenticatedService;
        private readonly IAuditChangeService _auditChangeService = auditChangeService;

        public async Task<IResults<PersonViewModel>> GetAll(PersonSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add(ConstantHelper.Page, request.Page);
                dynamicParameters.Add(ConstantHelper.PageSize, request.PageSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<PersonViewModel>("uspPerson_GetAll", dynamicParameters)).ToList();
                if (list.Count != 0)
                {
                    int i = 0;
                    list.ForEach(x =>
                    {
                        i++;
                        x.STT = (request.Page - 1) * request.PageSize + i;
                    });
                }
                return new Results<PersonViewModel>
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

        public IResults<Person> GetAllData()
        {
            try
            {
                var list = _unitOfWork.PersonRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<Person>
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

        public async Task<IResult<bool>> Save(PersonCustomRequest request, string typeSave)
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

        private async Task<string> Insert(PersonCustomRequest request, string typeSave)
        {
            var (error, _) = await InsertCore(request, typeSave);
            return error;
        }

        /// <summary>
        /// T45R.8 (D-38): <c>Person/Insert</c> = tạo người dùng 1 bước: Person + ĐÚNG 1 User (tên đăng nhập nhập vào hoặc tự sinh)
        /// + nhóm quyền, trong CÙNG transaction. Trả tài khoản vừa tạo kèm mật khẩu tạm (D-39) – chỉ trả một lần.
        /// </summary>
        public async Task<IResult<PersonUserCreatedViewModel>> InsertPersonUser(PersonCustomRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var (error, created) = await InsertCore(request, ConstantHelper.TypeSave.Insert);
                if (!string.IsNullOrEmpty(error) || created == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PersonUserCreatedViewModel>.Fail(error);
                }
                _unitOfWork.CommitTransaction();
                return Result<PersonUserCreatedViewModel>.Success(created, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " InsertPersonUser: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        private async Task<(string Error, PersonUserCreatedViewModel? Created)> InsertCore(PersonCustomRequest request, string typeSave)
        {
            // Kiểm tài khoản TRƯỚC khi ghi Person (không để lại hồ sơ mồ côi khi tên đăng nhập trùng / nhóm sai).
            string error = _userService.ValidateNewAccount(request.UserName, request.FullName, request.ListUserGroupId, out string userName);
            if (!string.IsNullOrEmpty(error))
            {
                return (error, null);
            }
            // HR-ACC-1.5 (D-82 e): chọn nhân viên → nhân viên phải chưa gắn người; ô trống của hồ sơ lấy từ nhân viên.
            Employee? employee = null;
            if (request.EmployeeId is { } employeeId)
            {
                employee = await _unitOfWork.DbContext.Employee.FirstOrDefaultAsync(e => e.Id == employeeId && !e.IsDeleted);
                if (employee == null)
                {
                    return (ConstantHelper.Message.RecordNotFoundMessage, null);
                }
                if (employee.PersonId != null)
                {
                    return (string.Format(ConstantHelper.Message.PersonLinkTaken, (employee.Code ?? employee.EmployeeCode) + " – " + employee.FullName), null);
                }
            }
            var insert = _mapper.Map<Person>(request);
            if (employee != null)
            {
                insert.FullName = string.IsNullOrWhiteSpace(insert.FullName) ? employee.FullName : insert.FullName;
                insert.PhoneNumber = string.IsNullOrWhiteSpace(insert.PhoneNumber) ? employee.Phone : insert.PhoneNumber;
                insert.DateOfBirth ??= employee.DateOfBirth;
                insert.Sex = string.IsNullOrWhiteSpace(insert.Sex) ? employee.Gender : insert.Sex;
                insert.Address = string.IsNullOrWhiteSpace(insert.Address) ? employee.Address : insert.Address;
            }
            _unitOfWork.PersonRepository.Add(insert);
            await _unitOfWork.PersonRepository.CommitAsync(typeSave);
            if (employee != null)
            {
                employee.PersonId = insert.Id;
                await _unitOfWork.DbContext.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            }
            var account = await _userService.InsertUserAfter(insert.Id, insert.FullName, typeSave, userName, request.ListUserGroupId, request.IsActive ?? false);
            if (account.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || account.Data == null)
            {
                return (account.ResponseMessage ?? ConstantHelper.Message.InternalServer, null);
            }
            account.Data.PersonId = insert.Id;
            return (string.Empty, account.Data);
        }

        private async Task<string> Update(PersonCustomRequest request, string typeSave)
        {
            var exist = _unitOfWork.PersonRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (string.IsNullOrEmpty(request.Id.ToString()) || exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            var update = _mapper.Map(request, exist);
            _unitOfWork.PersonRepository.Update(update);
            await _unitOfWork.PersonRepository.CommitAsync(typeSave);
            await SyncEmployeeAsync(update);
            return string.Empty;
        }

        /// <summary>
        /// HR-ACC-1.5 (D-82 e): Person là gốc; nhân viên gắn với người này giữ bản sao (họ tên, SĐT, ngày sinh, giới tính, địa chỉ) – ghi cùng transaction
        /// để báo cáo / SP cũ đọc Employee không lệch. Email giữ ở Employee.
        /// </summary>
        private async Task SyncEmployeeAsync(Person person)
        {
            var employees = await _unitOfWork.DbContext.Employee.Where(e => e.PersonId == person.Id && !e.IsDeleted).ToListAsync();
            if (employees.Count == 0)
            {
                return;
            }
            foreach (var e in employees)
            {
                e.FullName = person.FullName;
                e.Phone = person.PhoneNumber;
                e.DateOfBirth = person.DateOfBirth;
                e.Gender = person.Sex;
                e.Address = person.Address;
            }
            await _unitOfWork.DbContext.SaveChangesAsync(ConstantHelper.TypeSave.Update);
        }

        private async Task<string> Delete(Guid? id, string typeSave)
        {
            if (string.IsNullOrEmpty(id.ToString()))
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            // T07: ReferenceGuard (quan hệ logic, truy vấn có tham số) thay SQL động uspSystem_ExecuteQuery (A10).
            if (await _auditChangeService.IsReferencedAsync(nameof(Person), id.GetValueOrDefault()))
            {
                return ConstantHelper.Message.DeleteExistFail;
            }
            var delete = _unitOfWork.PersonRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            _unitOfWork.PersonRepository.Update(delete);
            await _unitOfWork.PersonRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        public async Task<IResult<Person>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.PersonRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<Person>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = null,
                    };
                }
                data.Avatar = !string.IsNullOrEmpty(data.Avatar) ? Path.Combine(_appSettingHelper.DomainFile ?? string.Empty, ConstantHelper.Import, ConstantHelper.FolderName.PERSON_IMAGE, data.Avatar) : string.Empty;
                return new Result<Person>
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

        public async Task<IResults<PersonViewModel>> GetAllDataByKey(string key, bool isEdit)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@Key", key);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<PersonViewModel>("uspPerson_GetAllDataByKey", dynamicParameters)).ToList();
                if (list.Count != 0)
                {
                    if (isEdit)
                    {
                        list = [.. list.Take(10).OrderBy(x => x.FullName)];
                    }
                    else
                    {
                        // T45R.8 (D-38): 1 Person ↔ tối đa 1 User → loại mọi hồ sơ đã có tài khoản (kể cả tài khoản đang khóa).
                        var listPersonId = _unitOfWork.UserRepository.GetAll().Where(x => !x.IsDeleted).Select(x => x.PersonId).ToList();
                        list = [.. list.Where(x => !listPersonId.Contains(x.Id)).Take(10).OrderBy(x => x.FullName)];
                    }
                }
                return new Results<PersonViewModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.FirstOrDefault()?.TotalRow ?? 0
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAllDataByKey: ", ex.ToString()));
                throw;
            }
        }

        public IResult<PersonCustomViewModel> GetProfile()
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@Id", _authenticatedService.Id);
                var data = _dapperRepository.QueryFirstOrDefaultUsingStoreProc<PersonCustomViewModel>("uspPerson_GetProfile", dynamicParameters);
                if (data == null)
                {
                    // Tài khoản chưa gắn hồ sơ nhân viên (vd. admin hệ thống) – trước đây lỗi null → 500.
                    return new Result<PersonCustomViewModel>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = "Tài khoản chưa gắn hồ sơ nhân viên.",
                    };
                }
                data.Avatar = !string.IsNullOrEmpty(data.Avatar) ? Path.Combine(_appSettingHelper.DomainFile ?? string.Empty, ConstantHelper.Import, ConstantHelper.FolderName.PERSON_IMAGE, data.Avatar) : string.Empty;
                return new Result<PersonCustomViewModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    Data = data,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetProfile: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<bool>> UpdateProfile(PersonCustomRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                // Rà soát BE: chỉ sửa hồ sơ của CHÍNH người đăng nhập (Person gắn với User hiện tại) – trước đây sửa được hồ sơ bất kỳ theo Id gửi lên.
                Guid me = _authenticatedService.Id;
                Guid? myPersonId = _unitOfWork.UserRepository.GetSingle(x => x.Id == me && !x.IsDeleted)?.PersonId;
                if (myPersonId == null || (request.Id is Guid requested && requested != Guid.Empty && requested != myPersonId))
                {
                    _unitOfWork.RollbackTransaction();
                    return new Result<bool>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = "Chỉ sửa được hồ sơ của chính tài khoản đang đăng nhập.",
                        Data = false
                    };
                }
                var update = _unitOfWork.PersonRepository.GetSingle(x => x.Id == myPersonId && !x.IsDeleted);
                if (update == null)
                {
                    return new Result<bool>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = false
                    };
                }
                if (request.File != null)
                {
                    List<IFormFile> listFile =
                    [
                        request.File
                    ];
                    var uploadFileResponse = _importService.UploadFileForInsertUpdate(listFile, ConstantHelper.FolderName.PERSON_IMAGE);
                    if (uploadFileResponse.Result)
                    {
                        if (uploadFileResponse.ListFile != null)
                        {
                            update.Avatar = uploadFileResponse.ListFile?.FirstOrDefault()?.FileNameHas ?? string.Empty;
                        }
                    }
                    else
                    {
                        return new Result<bool>
                        {
                            ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                            ResponseMessage = ConstantHelper.Message.UploadFileFail,
                            Data = false
                        };
                    }
                }
                update.FullName = request.FullName;
                update.PhoneNumber = request.PhoneNumber;
                update.DateOfBirth = request.DateOfBirth;
                update.Sex = request.Sex;
                update.Address = request.Address;
                _unitOfWork.PersonRepository.Update(update);
                await _unitOfWork.PersonRepository.CommitAsync(ConstantHelper.TypeSave.UpdateProfile);
                await SyncEmployeeAsync(update);
                _unitOfWork.CommitTransaction(); // Rà soát BE: trước đây thiếu commit → thay đổi hồ sơ bị rollback.
                return new Result<bool>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = !string.IsNullOrEmpty(update.Avatar) ? Path.Combine(_appSettingHelper.DomainFile ?? string.Empty, ConstantHelper.Import, ConstantHelper.FolderName.PERSON_IMAGE, update.Avatar) : string.Empty,
                    Data = true
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UpdateProfile: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

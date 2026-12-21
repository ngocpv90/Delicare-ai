using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    public class UserGroupController(IUserGroupService service) : BaseController
    {
        private readonly IUserGroupService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] UserGroupSearchRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetAll(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Insert")]
        public async Task<IActionResult> Insert([FromForm] UserGroupRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Save(request, ConstantHelper.TypeSave.Insert));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Insert: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPut("Update")]
        public async Task<IActionResult> Update([FromForm] UserGroupRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Save(request, ConstantHelper.TypeSave.Update));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Update: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpDelete("Delete")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                UserGroupRequest request = new()
                {
                    Id = id
                };
                return Ok(await _service.Save(request, ConstantHelper.TypeSave.Delete));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Delete: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetById")]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                return Ok(await _service.GetById(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetAllData")]
        public IActionResult GetAllData()
        {
            try
            {
                return Ok(_service.GetAllData());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAllData: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        // UI-6.43 (D-124): danh sách nhóm theo khối, thêm / bỏ tài khoản, ngừng dùng nhóm.
        [HttpGet("GetList")]
        public async Task<IActionResult> GetList(string? keyword, bool emptyOnly)
        {
            try
            {
                return Ok(await _service.GetList(keyword, emptyOnly));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetDetail")]
        public async Task<IActionResult> GetDetail(Guid id)
        {
            try
            {
                return Ok(await _service.GetDetail(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("AddUsers")]
        public async Task<IActionResult> AddUsers([FromBody] AppDelicare.Model.Model.UserGroupUsersRequest request)
        {
            try
            {
                return Ok(await _service.AddUsers(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AddUsers: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("RemoveUsers")]
        public async Task<IActionResult> RemoveUsers([FromBody] AppDelicare.Model.Model.UserGroupUsersRequest request)
        {
            try
            {
                return Ok(await _service.RemoveUsers(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RemoveUsers: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Security.Permission("adm-usergroup", AppDelicare.Services.Interface.PermissionAction.Delete)]
        [HttpPost("Retire")]
        public async Task<IActionResult> Retire([FromBody] AppDelicare.Model.Model.UserGroupStatusRequest request)
        {
            try
            {
                return Ok(await _service.Retire(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Retire: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        // ADM-GRP-1 (D-206): Dùng lại nhóm đã ngừng (khối mới).
        [HttpPost("Reactivate")]
        public async Task<IActionResult> Reactivate([FromBody] AppDelicare.Model.Model.UserGroupStatusRequest request)
        {
            try
            {
                return Ok(await _service.Reactivate(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Reactivate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        // ADM-GRP-1: lý do chưa xóa hẳn được (hộp thoại Xóa nhóm).
        [HttpGet("GetDeleteCheck")]
        public async Task<IActionResult> GetDeleteCheck(Guid id)
        {
            try
            {
                return Ok(await _service.GetDeleteCheck(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDeleteCheck: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        // ADM-GRP-1: xóa hẳn nhóm tạo tay (4 điều kiện + gõ lại mã) – JSON như Retire.
        [HttpPost("DeleteGroup")]
        public async Task<IActionResult> DeleteGroup([FromBody] AppDelicare.Model.Model.UserGroupDeleteRequest request)
        {
            try
            {
                return Ok(await _service.DeleteGroup(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeleteGroup: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        // ADM-GRP-1: tạo nhóm / sao chép thành nhóm mới (chép quyền từ nhóm khác).
        [Security.Permission("adm-usergroup", AppDelicare.Services.Interface.PermissionAction.Add)]
        [HttpPost("Copy")]
        public async Task<IActionResult> Copy([FromBody] AppDelicare.Model.Model.UserGroupCopyRequest request)
        {
            try
            {
                return Ok(await _service.Copy(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Copy: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        // ADM-GRP-1: đặt lại các ô lệch về ma trận chuẩn.
        [HttpPost("ResetToStandard")]
        public async Task<IActionResult> ResetToStandard([FromBody] AppDelicare.Model.Model.UserGroupStatusRequest request)
        {
            try
            {
                return Ok(await _service.ResetToStandard(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ResetToStandard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Data.Repositories;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// Nhập Excel. <c>Save</c>: luồng cũ (TestDemo). T49: <c>GetTemplateList</c>, <c>GetTemplate</c>, <c>Import</c> – nạp danh mục ban đầu.
    /// Quyền T49 = cờ Import trên màn hình của danh mục đích (vd. Customer → #/crm-customer), kiểm theo UserRole như mọi action (D-31).
    /// </summary>
    public class ImportExcelController(IImportService service, IMasterDataImportService masterDataImportService,
        IPermissionService permissionService, ICurrentActor currentActor) : BaseController
    {
        private readonly IImportService _service = service;
        private readonly IMasterDataImportService _masterDataImportService = masterDataImportService;
        private readonly IPermissionService _permissionService = permissionService;
        private readonly ICurrentActor _currentActor = currentActor;

        /// <summary>NAP-1.8 (D-222): chỉ 2 loại này còn nhập theo từng màn (Nhân viên, Chấm công). Danh mục khác nạp ở màn Nhập dữ liệu gốc (api/MasterImport).</summary>
        private static readonly string[] ScreenImportTables = ["Employee", "AttendanceMachine"];
        private const string MovedMessage = "Loại dữ liệu này nay nạp ở màn Nhập dữ liệu gốc bằng bộ mẫu DELICARE. Tải bộ mẫu tại màn đó rồi tải tệp lên.";

        /// <summary>Loại có thật nhưng đã chuyển sang màn Nhập dữ liệu gốc (loại không tồn tại để service báo rõ).</summary>
        private bool IsMoved(string? tableName)
            => _masterDataImportService.ScreenOf(tableName) != null && !ScreenImportTables.Contains(tableName, StringComparer.OrdinalIgnoreCase);

        [HttpPost("Save")]
        public async Task<IActionResult> Save([FromForm] ImportExcelRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Save(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Save: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T49: các loại file nhập được (tableName, cột, màn hình cần quyền Import; file mẫu hay file vận hành thật). Chỉ cần đăng nhập.</summary>
        [HttpGet("GetTemplateList"), Security.SkipPermission]
        public IActionResult GetTemplateList()
        {
            try
            {
                return Ok(_masterDataImportService.GetTemplateList());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTemplateList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T49: tải file mẫu .xlsx của 1 danh mục (tiêu đề tiếng Việt, cột * bắt buộc, 1 dòng ví dụ [DEMO]).</summary>
        [HttpGet("GetTemplate"), Security.SkipPermission]
        public async Task<IActionResult> GetTemplate(string tableName)
        {
            try
            {
                if (!await CanImportAsync(tableName))
                {
                    return StatusCode(Convert.ToInt32(HttpStatusCode.Forbidden));
                }
                if (IsMoved(tableName))
                {
                    return BadRequest(MovedMessage);
                }
                var bytes = _masterDataImportService.BuildTemplate(tableName);
                if (bytes == null)
                {
                    return BadRequest(string.Format(ConstantHelper.Message.NotExist, "Mẫu " + tableName));
                }
                return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Mau_nhap_{tableName}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTemplate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>
        /// T49: nạp file (form: TableName, File .xlsx / .xlsm). Idempotent theo mã; dòng lỗi bỏ qua và trả trong <c>data.listError</c>
        /// (số dòng + lý do); dòng hợp lệ ghi trong 1 transaction. File không lưu trên server.
        /// </summary>
        [HttpPost("Import"), Security.SkipPermission]
        public async Task<IActionResult> Import([FromForm] ImportExcelRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request || request.File == null)
                {
                    return BadRequest(ConstantHelper.Message.FileRequired);
                }
                if (!await CanImportAsync(request.TableName))
                {
                    return StatusCode(Convert.ToInt32(HttpStatusCode.Forbidden));
                }
                if (IsMoved(request.TableName))
                {
                    return Ok(Result<ImportResultModel>.Fail(MovedMessage));
                }
                string extension = Path.GetExtension(request.File.FileName).ToLowerInvariant();
                if (extension is not (".xlsx" or ".xlsm"))
                {
                    return BadRequest(ConstantHelper.Message.FileCorrectFormat);
                }
                await using var stream = request.File.OpenReadStream();
                return Ok(await _masterDataImportService.Import(request.TableName, stream));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Import: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>
        /// KH-TEST-1.3 (D-199 h – T8): mẫu theo khách đang mở (Điểm giao hàng / Người liên hệ) – cột Mã khách hàng điền sẵn.
        /// Quyền: Sửa màn Khách hàng (crm-customer) – như ghi điểm giao / người liên hệ qua API (mục menu riêng đã ẩn – D-97, D-79).
        /// </summary>
        [HttpGet("GetCustomerTemplate"), Security.SkipPermission]
        public async Task<IActionResult> GetCustomerTemplate(string tableName, Guid customerId)
        {
            try
            {
                if (!await CanImportForCustomerAsync(tableName))
                {
                    return StatusCode(Convert.ToInt32(HttpStatusCode.Forbidden));
                }
                var bytes = await _masterDataImportService.BuildTemplateForCustomer(tableName, customerId);
                if (bytes == null)
                {
                    return BadRequest(string.Format(ConstantHelper.Message.NotExist, "Mẫu " + tableName));
                }
                return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Mau_nhap_{tableName}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCustomerTemplate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KH-TEST-1.3 (T8): nhập từ trang khách – chỉ dòng của khách <c>CustomerId</c>; <c>DryRun</c> = xem trước (kiểm rồi hoàn tác).</summary>
        [HttpPost("ImportCustomer"), Security.SkipPermission]
        public async Task<IActionResult> ImportCustomer([FromForm] ImportExcelRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request || request.File == null || request.CustomerId == null)
                {
                    return BadRequest(ConstantHelper.Message.FileRequired);
                }
                if (!await CanImportForCustomerAsync(request.TableName))
                {
                    return StatusCode(Convert.ToInt32(HttpStatusCode.Forbidden));
                }
                string extension = Path.GetExtension(request.File.FileName).ToLowerInvariant();
                if (extension is not (".xlsx" or ".xlsm"))
                {
                    return BadRequest(ConstantHelper.Message.FileCorrectFormat);
                }
                await using var stream = request.File.OpenReadStream();
                return Ok(await _masterDataImportService.Import(request.TableName, stream, request.CustomerId, request.DryRun));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportCustomer: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        private async Task<bool> CanImportForCustomerAsync(string? tableName)
        {
            if (!AppDelicare.Services.Implement.MasterDataImportService.IsCustomerScoped(tableName))
            {
                return false;
            }
            var permissions = await _permissionService.GetAsync(_currentActor.RequireActor().UserId, HttpContext.RequestAborted);
            // Như ghi điểm giao / người liên hệ qua API (ScreenMap.Parents – D-97, D-79): mục menu riêng đã ẩn → quyền Sửa màn Khách hàng.
            return _permissionService.IsAllowed(permissions, "crm-customer", PermissionAction.Edit);
        }

        /// <summary>Quyền Import trên màn hình của danh mục đích. Loại file không tồn tại → cho qua để service trả thông báo rõ.</summary>
        private async Task<bool> CanImportAsync(string? tableName)
        {
            string? screen = _masterDataImportService.ScreenOf(tableName);
            if (screen == null)
            {
                return true;
            }
            var permissions = await _permissionService.GetAsync(_currentActor.RequireActor().UserId, HttpContext.RequestAborted);
            return _permissionService.IsAllowed(permissions, screen, PermissionAction.Import);
        }
    }
}

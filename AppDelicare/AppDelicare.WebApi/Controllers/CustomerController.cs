using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    public class CustomerController(ICustomerService service, IMasterDataImportService importService) : BaseController
    {
        private readonly ICustomerService _service = service;
        private readonly IMasterDataImportService _importService = importService;
        private const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] CustomerSearchRequest request)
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
        public async Task<IActionResult> Insert([FromForm] CustomerRequest request)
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
        public async Task<IActionResult> Update([FromForm] CustomerRequest request)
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
                CustomerRequest request = new()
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

        /// <summary>UI-5 (D-63 r): dữ liệu cho form khách hàng – chi nhánh (chỉ loại chi nhánh), NV phụ trách đang hoạt động, danh mục Ngành / Quy mô / Giới tính / Nguồn / Trạng thái, cờ chi nhánh bắt buộc.</summary>
        [HttpGet("GetFormOptions")]
        public async Task<IActionResult> GetFormOptions()
        {
            try
            {
                return Ok(await _service.GetFormOptions());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetFormOptions: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-1.2 (D-64): số liệu 4 thẻ của danh sách khách hàng (tổng, đang hoạt động, hợp đồng hiệu lực, suất TB / ngày 7 ngày) theo chi nhánh / loại / tìm kiếm.</summary>
        [HttpGet("GetSummary")]
        public async Task<IActionResult> GetSummary(Guid? branchId, string? customerType, string? searchText)
        {
            try
            {
                return Ok(await _service.GetSummary(branchId, customerType, searchText));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSummary: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-2 (D-66 f2): suất đặt / giao / nhận / phục vụ theo ngày + cơ cấu loại suất của 1 khách (mặc định 30 ngày tới hôm nay, tối đa 366 ngày).</summary>
        [HttpGet("GetTrend")]
        public async Task<IActionResult> GetTrend(Guid id, DateTime? from, DateTime? to)
        {
            try
            {
                return Ok(await _service.GetTrend(id, from, to));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTrend: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T45R: hồ sơ khách hàng 360° – liên hệ, điểm giao, hợp đồng + suất, 15 đơn gần nhất, KPI.</summary>
        [HttpGet("GetOverview")]
        public async Task<IActionResult> GetOverview(Guid id)
        {
            try
            {
                return Ok(await _service.GetOverview(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetOverview: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>CUST-1.A (D-205 h): MST / CCCD đã có ở khách khác (bỏ khách đã xóa mềm) – form cảnh báo khi rời ô + link mở khách đó. id = khách đang sửa (bỏ qua chính nó).</summary>
        [HttpGet("CheckTaxCode")]
        [Permission("crm-customer", PermissionAction.Add, OrActions = [PermissionAction.Edit])]
        public async Task<IActionResult> CheckTaxCode(string? taxCode, string? customerType, Guid? id)
        {
            try
            {
                return Ok(await _service.CheckTaxCode(taxCode, customerType, id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CheckTaxCode: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>CUST-1.A (D-205 i): tra cứu MST – điền tên, địa chỉ, ngày cấp, người đại diện. Bản stub (TaxCodeLookup:Enabled), chưa gọi nhà cung cấp ngoài.</summary>
        [HttpGet("LookupTaxCode")]
        [Permission("crm-customer", PermissionAction.Add, OrActions = [PermissionAction.Edit])]
        public async Task<IActionResult> LookupTaxCode(string? taxCode)
        {
            try
            {
                return Ok(await _service.LookupTaxCode(taxCode));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " LookupTaxCode: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        // ================= CUST-1.B (D-205 j–m): Nhập từ Excel – quyền Thêm khách hàng (crm-customer), không mã quyền mới.
        private IActionResult Fail(string action, Exception ex)
        {
            Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
            return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
        }

        /// <summary>Mẫu nhập khách hàng sinh từ DB (danh mục + NV phụ trách hiện tại) – mau-nhap-khach-hang-vX.xlsx.</summary>
        [HttpGet("ImportTemplate")]
        [Permission("crm-customer", PermissionAction.Add)]
        public async Task<IActionResult> ImportTemplate()
        {
            try
            {
                var bytes = await _importService.BuildCustomerTemplate();
                return File(bytes, XlsxMime, "mau-nhap-khach-hang-" + AppDelicare.Services.Implement.MasterDataImportService.CustomerTemplateVersion.Replace("khach-hang-", string.Empty) + ".xlsx");
            }
            catch (Exception ex) { return Fail("ImportTemplate", ex); }
        }

        /// <summary>Tải lên & kiểm tra (.xlsx ≤ CustomerImport:MaxFileMb) → importId + số liệu + lỗi + 20 khách xem trước.</summary>
        [HttpPost("ImportValidate")]
        [Permission("crm-customer", PermissionAction.Add)]
        public async Task<IActionResult> ImportValidate([FromForm] AppDelicare.Model.Request.Custom.CustomerImportRequest request)
        {
            try
            {
                if (!ModelState.IsValid || request?.File == null)
                {
                    return BadRequest(ConstantHelper.Message.FileRequired);
                }
                if (!string.Equals(Path.GetExtension(request.File.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(ConstantHelper.Message.FileCorrectFormat);
                }
                await using var stream = request.File.OpenReadStream();
                return Ok(await _importService.ValidateCustomerImport(stream, request.File.FileName, request.File.Length));
            }
            catch (Exception ex) { return Fail("ImportValidate", ex); }
        }

        /// <summary>File lỗi: file đã tải lên + cột Lỗi mỗi sheet, tô đỏ ô sai.</summary>
        [HttpGet("ImportErrorFile")]
        [Permission("crm-customer", PermissionAction.Add)]
        public IActionResult ImportErrorFile(Guid importId)
        {
            try
            {
                var bytes = _importService.BuildCustomerErrorFile(importId);
                return bytes == null ? BadRequest(ConstantHelper.Message.CustomerImportExpired) : File(bytes, XlsxMime, "loi-nhap-khach-hang.xlsx");
            }
            catch (Exception ex) { return Fail("ImportErrorFile", ex); }
        }

        /// <summary>Xác nhận nhập (Bỏ qua / Cập nhật khách đã tồn tại; chặn 2 lần; lớn → chạy nền).</summary>
        [HttpPost("ImportCommit")]
        [Permission("crm-customer", PermissionAction.Add)]
        public async Task<IActionResult> ImportCommit([FromForm] AppDelicare.Model.Request.Custom.CustomerImportCommitRequest request)
        {
            try
            {
                if (!ModelState.IsValid || request == null || request.ImportId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _importService.CommitCustomerImport(request.ImportId, request.Mode, request.OnlyValid));
            }
            catch (Exception ex) { return Fail("ImportCommit", ex); }
        }

        /// <summary>Tiến độ / kết quả 1 lần nhập.</summary>
        [HttpGet("ImportStatus")]
        [Permission("crm-customer", PermissionAction.Add)]
        public IActionResult ImportStatus(Guid importId)
        {
            try { return Ok(_importService.GetCustomerImportStatus(importId)); }
            catch (Exception ex) { return Fail("ImportStatus", ex); }
        }

        /// <summary>Lịch sử nhập (đang chạy + 50 lần gần nhất – AuditChange CustomerImport, GAP-CUST-IMPORT).</summary>
        [HttpGet("ImportHistory")]
        [Permission("crm-customer", PermissionAction.Add)]
        public async Task<IActionResult> ImportHistory()
        {
            try { return Ok(await _importService.GetCustomerImportHistory()); }
            catch (Exception ex) { return Fail("ImportHistory", ex); }
        }

        /// <summary>Id khách tạo / cập nhật qua 1 lần nhập – lọc danh sách "Nhập lần …" (xem được khi có quyền xem khách hàng).</summary>
        [HttpGet("ImportCustomerIds")]
        [Permission("crm-customer", PermissionAction.View)]
        public async Task<IActionResult> ImportCustomerIds(Guid importId)
        {
            try { return Ok(await _importService.GetCustomerImportIds(importId)); }
            catch (Exception ex) { return Fail("ImportCustomerIds", ex); }
        }
    }
}

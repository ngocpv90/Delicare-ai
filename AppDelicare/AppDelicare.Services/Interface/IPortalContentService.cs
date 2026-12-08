// PORTAL-CONTENT-1 (2026-12-08): nội dung trang khách lẻ (#/sal-portal-content) – sửa trên màn quản trị, trang khách đọc qua RetailPortal/GetContent.
#nullable enable
using System.Text.Json.Nodes;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Request;
using AppDelicare.Model.ViewModels;

namespace AppDelicare.Services.Interface
{
    public interface IPortalContentService
    {
        /// <summary>Mọi dòng nội dung (kể cả chính sách đang ẩn) cho màn quản trị.</summary>
        public Task<IResults<PortalContentViewModel>> GetAll();
        public Task<IResult<PortalContentViewModel>> GetById(Guid id);
        /// <summary>Thêm / sửa / xóa (xóa phần 1 dòng = trang khách quay về nội dung mặc định trong file portal-data.json).</summary>
        public Task<IResult<bool>> Save(PortalContentRequest request, string typeSave);
        /// <summary>Trang khách (công khai): chỉ phần đã lưu + chính sách đang hiển thị; phần chưa lưu không có khóa → trang khách dùng file.</summary>
        public Task<IResult<JsonObject>> GetPublic();
    }
}

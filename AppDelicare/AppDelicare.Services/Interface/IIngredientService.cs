using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using System;
using System.Threading.Tasks;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    public interface IIngredientService
    {
        public Task<IResults<IngredientViewModel>> GetAll(IngredientSearchRequest request);
        public Task<IResult<bool>> Save(IngredientRequest request, string typeSave);
        public IResults<Ingredient> GetAllData();
        public Task<IResult<Ingredient>> GetById(Guid id);
        // <summary>T45R: tồn khả dụng + dưới mức tối thiểu.</summary>
        public Task<IResult<IngredientStockModel>> GetStock(Guid id);
        /// <summary>UI-6 (D-80): trang chi tiết toàn màn – tồn theo kho, lô, giá mua gần nhất, bảng giá NCC, lịch sử giá, giao dịch kho.</summary>
        public Task<IResult<IngredientOverviewModel>> GetOverview(Guid id);
        /// <summary>UI-6.20 (D-101): loại bảo quản + ngưỡng nhận hàng, quy đổi đơn vị, định mức theo kho.</summary>
        public Task<IResult<AppDelicare.Model.Model.IngredientFormOptionsModel>> GetFormOptions(Guid? id);
        /// <summary>UI-6.21 (D-102): gợi ý loại bảo quản + đơn vị kho theo nhóm.</summary>
        public Task<IResult<AppDelicare.Model.Model.IngredientCategoryDefaultsModel>> GetCategoryDefaults(Guid categoryId);
        /// <summary>SCB-1.2 (D-161 a): chuỗi dạng Thô → Đã sơ chế → Đã nấu.</summary>
        public Task<IResult<IngredientFormsModel>> GetForms(Guid id);
        /// <summary>SCB-1.2: tạo mã dạng Đã sơ chế / Đã nấu (đã có thì trả mã đang có).</summary>
        public Task<IResult<Guid>> CreateForm(IngredientCreateFormRequest request);
        /// <summary>SCB-1.2: tạo mã Đã sơ chế cho mọi nguyên liệu Cần sơ chế chưa có (chạy lại = 0).</summary>
        public Task<IResult<int>> CreatePreppedForms();
        /// <summary>SCB-2.2: lấy / tạo mã dạng (Đã sơ chế / Đã nấu) TRONG transaction của người gọi – không mở transaction riêng. Trả (id, lỗi).</summary>
        public Task<(Guid Id, string? Error)> EnsureFormAsync(Guid id, string processState);
    }
}

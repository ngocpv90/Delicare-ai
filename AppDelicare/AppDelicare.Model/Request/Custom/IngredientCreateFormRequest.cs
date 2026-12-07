namespace AppDelicare.Model.Request.Custom
{
    /// <summary>SCB-1.2 (D-161 a): tạo mã dạng Đã sơ chế (PREPPED) / Đã nấu (COOKED) từ mã gốc (RAW).</summary>
    public class IngredientCreateFormRequest
    {
        /// <summary>Mã gốc (hoặc một mã con bất kỳ của chuỗi – máy chủ lấy về mã gốc).</summary>
        public Guid? Id { get; set; }
        /// <summary>PREPPED / COOKED.</summary>
        public string? ProcessState { get; set; }
    }
}

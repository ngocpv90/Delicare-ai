namespace AppDelicare.Model.Model
{
    /// <summary>QA-1.1 (D-190 j): kết quả chuyển đổi một lần các việc đang "Chờ QA" sang luồng hậu kiểm (chạy thử / chạy thật).</summary>
    public sealed class QcReleasePendingModel
    {
        public bool DryRun { get; set; }
        /// <summary>Số việc đang chờ QA tìm thấy.</summary>
        public int Total { get; set; }
        /// <summary>Số việc đã (hoặc sẽ – chạy thử) đi tiếp.</summary>
        public int Released { get; set; }
        public List<string> ListItem { get; set; } = [];
        public List<string> ListError { get; set; } = [];
    }
}

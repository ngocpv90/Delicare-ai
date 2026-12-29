namespace AppDelicare.Services.Interface
{
    /// <summary>XNK-1.3 (làn B – D-218 i): bổ sung cho MaterialIssueService.Receive (bếp nhận cả ca, xử lý lệch).</summary>
    public partial interface IProductionBatchService
    {
        /// <summary>Id người thao tác hiện tại (ICurrentActor) – ném lỗi khi không xác định được người làm.</summary>
        public Guid RequireActorUserId();
    }
}

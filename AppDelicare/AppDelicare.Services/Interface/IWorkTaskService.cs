#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement;

namespace AppDelicare.Services.Interface
{
    /// <summary>HOME-1 (D-200 e – i): bảng việc chung WorkTask – Trang chủ khối ④, màn Giao việc, Trung tâm Agent.</summary>
    public interface IWorkTaskService
    {
        Task<IResult<WorkTaskBoardModel>> GetBoard();
        Task<IResults<WorkTaskItemModel>> GetList(WorkTaskListRequest request);
        Task<IResult<WorkTaskItemModel>> GetById(Guid id);
        Task<IResult<WorkTaskAssignOptionsModel>> GetAssignOptions();
        Task<IResult<WorkTaskItemModel>> Create(WorkTaskCreateRequest request);
        Task<IResult<WorkTaskItemModel>> Accept(WorkTaskActionRequest request);
        Task<IResult<WorkTaskItemModel>> Done(WorkTaskActionRequest request);
        Task<IResult<WorkTaskItemModel>> Cancel(WorkTaskActionRequest request);
        Task<IResult<WorkTaskItemModel>> Nudge(WorkTaskActionRequest request);

        Task<WorkTaskService.Viewer> ViewerAsync(Guid userId);
        Task<bool> CanSeeAsync(Guid taskId);
        Task<(int Mine, int MineOverdue, int SentOverdue)> CountAlertAsync(Guid userId);
        Task<List<MyTaskNewsModel>> NewsAsync(Guid userId);
        Task<int> CountNewsAsync(Guid userId);
        Task<HashSet<string>> OpenAlertCodesAsync();
        Task<Dictionary<string, Guid>> GroupIdsByCodeAsync();
        Task<List<WorkTask>> SyncAgentAsync(IReadOnlyCollection<WorkTaskAgentSeed> open, Func<string, bool> canJudge);
        Task<List<(WorkTask Task, bool Mine)>> FollowTasksAsync(bool includeDone);
        Task<IResult<WorkTaskItemModel>> DoneByKey(string key, string? note);
        Task<IResult<WorkTaskItemModel>> CreateQaAsk(string title, string? description, string? ownerGroupCode, Guid? assigneeUserId, DateTime? dueAt, string correlationId);
        Task<bool> ImportAsync(WorkTask task, bool dryRun);
    }
}

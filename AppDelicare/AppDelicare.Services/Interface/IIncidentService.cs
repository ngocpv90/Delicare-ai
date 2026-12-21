using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>BOT-2.2: sự việc liên phòng – leo thang (job IncidentEscalation). BOT-OFF-5 (D-208): bỏ Act (Nhận xử lý / Ghi chú / Đã xử lý trên tin bot) – GAP-BOTOFF-4.</summary>
    public interface IIncidentService
    {
        Task<IResult<int>> RunEscalation();
    }
}

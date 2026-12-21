#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>PUSH-1 (D-208 f): đẩy thông báo kênh WEB ra điện thoại (Firebase Cloud Messaging).</summary>
    public interface IWebPushService
    {
        /// <summary>Cấu hình công khai cho trình duyệt (Enabled = false khi chưa cấu hình / chưa có kênh FCM_WEB).</summary>
        Task<IResult<WebPushConfigModel>> GetConfig();
        /// <summary>Ghi mã máy của người đăng nhập (mỗi máy 1 dòng UserExternalIdentity kênh FCM_WEB).</summary>
        Task<IResult<bool>> Register(string? token, string? deviceName);
        /// <summary>Thu hồi mã máy của chính mình (đăng xuất / tắt thông báo).</summary>
        Task<IResult<bool>> Unregister(string? token);
        /// <summary>PUSH-2: xếp 1 tin thử cho chính người đăng nhập (bỏ qua giờ yên lặng) – vòng đẩy gửi trong ≤ 1 chu kỳ. Trả số máy đang nhận.</summary>
        Task<IResult<int>> SendTest();
        /// <summary>1 vòng đẩy (container job): tin Queued kênh WEB của người có máy đang nhận → gửi FCM.</summary>
        Task<WebPushDispatchModel> DispatchAsync(CancellationToken ct = default);
    }

    /// <summary>PUSH-1: gửi 1 tin tới 1 máy qua FCM HTTP v1.</summary>
    public interface IFcmTransportService
    {
        Task<FcmSendResult> SendAsync(string token, string title, string body, string url, string? tag, bool urgent, CancellationToken ct = default);
    }
}

using Microsoft.Data.SqlClient;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-FINAL: lượt CHỈ ĐỌC, NGOÀI transaction bị SQL Server chọn làm nạn nhân khóa chéo (1205) với người đang ghi → đọc lại tối đa 3 lần thay vì báo lỗi 500
    /// (cùng cách MH-1.5 ở phiếu mua). Không dùng cho lượt ghi: giao dịch đã bị hủy, chạy lại phải do người dùng quyết.
    /// </summary>
    public static class DeadlockRetry
    {
        public const int MaxAttempts = 3;

        public static bool IsDeadlock(Exception ex) => ex.GetBaseException() is SqlException { Number: 1205 };

        /// <param name="reset">Dọn trạng thái dở của lượt đọc hỏng (ChangeTracker) trước khi đọc lại.</param>
        /// <param name="isDeadlock">Chỉ để test thay cách nhận biết; mặc định <see cref="IsDeadlock"/>.</param>
        public static async Task<T> ReadAsync<T>(string name, Func<Task<T>> read, Action reset, Func<Exception, bool>? isDeadlock = null)
        {
            isDeadlock ??= IsDeadlock;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await read();
                }
                catch (Exception ex) when (attempt < MaxAttempts && isDeadlock(ex))
                {
                    Log.Warning("[DeadlockRetry] {Name}: khóa chéo khi đọc, thử lại lần {Attempt}", name, attempt + 1);
                    reset();
                    await Task.Delay(50 * attempt);
                }
            }
        }
    }
}

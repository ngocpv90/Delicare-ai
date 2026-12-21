using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Messaging.Core.Contracts;
using AppDelicare.Messaging.Options;
using Microsoft.Extensions.Options;

namespace AppDelicare.Messaging.Core
{
    /// <summary>Api không trả lời được (tắt / lỗi 5xx / mất mạng) – vòng gửi chờ rồi thử lại.</summary>
    public sealed class ApiUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

    /// <summary>
    /// BOT-1.3 (D-62): gọi container api theo khung cũ D-30 – <c>api/&lt;Controller&gt;/&lt;Action&gt;</c>, đọc <c>Result&lt;T&gt;</c> / <c>Results&lt;T&gt;</c>.
    /// API nội bộ (<c>BotChannel/*</c>, <c>CustomerChannel/*</c>): JSON + header <c>X-Client-Key</c>.
    /// BOT-OFF-5 (D-208): bỏ các lệnh gọi bằng JWT người dùng (chỉ bot Telegram dùng).
    /// </summary>
    public interface IDelicareApiClient
    {
        Task<ApiResult<T>> PostInternalAsync<T>(string action, object body, CancellationToken ct = default);
        /// <summary>AI-19: API nội bộ khác BotChannel (vd api/CustomerChannel/Handle) – JSON + X-Client-Key.</summary>
        Task<ApiResult<T>> PostInternalToAsync<T>(string path, object body, CancellationToken ct = default) => throw new NotSupportedException();
    }

    public sealed class DelicareApiClient(HttpClient http, IOptionsMonitor<MessagingHostOptions> options) : IDelicareApiClient
    {
        public const string ClientKeyHeader = "X-Client-Key";
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public Task<ApiResult<T>> PostInternalAsync<T>(string action, object body, CancellationToken ct = default)
            => PostInternalToAsync<T>("api/BotChannel/" + action, body, ct);

        public async Task<ApiResult<T>> PostInternalToAsync<T>(string path, object body, CancellationToken ct = default)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Url(path)) { Content = JsonContent.Create(body, options: Json) };
            request.Headers.Add(ClientKeyHeader, options.CurrentValue.ClientKey ?? string.Empty);
            return await SendAsync<T>(request, ct);
        }

        private string Url(string path) => options.CurrentValue.ApiBaseUrl.TrimEnd('/') + "/" + path.TrimStart('/');

        private async Task<ApiResult<T>> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.SendAsync(request, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                throw new ApiUnavailableException("Không gọi được api: " + ex.GetType().Name, ex);
            }
            using (response)
            {
                if ((int)response.StatusCode >= 500)
                {
                    throw new ApiUnavailableException($"api trả HTTP {(int)response.StatusCode}");
                }
                if (!response.IsSuccessStatusCode)
                {
                    // 401 (khóa client sai) / 403 / 404 – lỗi rõ ràng, không thử lại.
                    return new ApiResult<T> { ResponseCode = (int)response.StatusCode, ResponseMessage = $"HTTP {(int)response.StatusCode}" };
                }
                return await response.Content.ReadFromJsonAsync<ApiResult<T>>(Json, ct) ?? new ApiResult<T> { ResponseCode = 500, ResponseMessage = "Phản hồi rỗng" };
            }
        }
    }
}

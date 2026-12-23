#nullable enable
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.Extensions.Options;

namespace AppDelicare.Services.Implement.Messaging
{
    /// <summary>
    /// PUSH-1: gửi tin qua FCM HTTP v1 (<c>projects/{id}/messages:send</c>). Mã truy cập Google lấy bằng khóa tài khoản dịch vụ
    /// (JWT RS256 → oauth2 token, giữ trong bộ nhớ tới gần hết hạn). Không ghi khóa / mã truy cập / mã máy ra log.
    /// Gửi dạng <c>data</c> (không <c>notification</c>) – service worker của ứng dụng (sw.js) tự hiện thông báo và mở đúng màn.
    /// </summary>
    public class FcmTransportService(IOptionsMonitor<FirebaseOptions> options) : IFcmTransportService
    {
        private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
        private const string DefaultTokenUri = "https://oauth2.googleapis.com/token";

        /// <summary>Test thay bộ xử lý HTTP (không gọi mạng thật).</summary>
        public static HttpMessageHandler? TestHandler { get; set; }
        private static readonly HttpClient Shared = new() { Timeout = TimeSpan.FromSeconds(20) };
        private static readonly SemaphoreSlim TokenLock = new(1, 1);
        private static string? _accessToken;
        private static string? _accessTokenFor;
        private static DateTime _accessTokenExpiresUtc;

        private static HttpClient Client => TestHandler != null ? new HttpClient(TestHandler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(20) } : Shared;

        public async Task<FcmSendResult> SendAsync(string token, string title, string body, string url, string? tag, bool urgent, CancellationToken ct = default)
        {
            var o = options.CurrentValue;
            if (!o.SendReady)
            {
                return new FcmSendResult(false, Error: "Chưa cấu hình khóa Firebase", ConfigError: true);
            }
            string access;
            try
            {
                access = await AccessTokenAsync(o.ServiceAccountJson!, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new FcmSendResult(false, Error: "Không lấy được mã truy cập Google: " + ex.GetType().Name, ConfigError: true);
            }
            var data = new Dictionary<string, string> { ["title"] = title, ["body"] = body, ["url"] = url };
            if (!string.IsNullOrWhiteSpace(tag))
            {
                data["tag"] = tag!;
            }
            if (urgent)
            {
                data["urgent"] = "1";
            }
            var payload = new
            {
                message = new
                {
                    token,
                    data,
                    webpush = new { headers = new Dictionary<string, string> { ["Urgency"] = "high", ["TTL"] = "86400" } },
                },
            };
            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(o.ProjectId!)}/messages:send")
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            try
            {
                using var response = await Client.SendAsync(request, ct);
                string text = await response.Content.ReadAsStringAsync(ct);
                if (response.IsSuccessStatusCode)
                {
                    return new FcmSendResult(true, MessageId: Read(text, "name"));
                }
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _accessToken = null; // mã truy cập hết hạn sớm → vòng sau lấy lại
                }
                // Mã máy không còn dùng được: UNREGISTERED, SENDER_ID_MISMATCH, hoặc 400 nói về token.
                // PUSH-6: 404 KHÔNG kèm UNREGISTERED (sai mã dự án) hay 401 / 403 (khóa, quyền) là lỗi cấu hình – không được thu hồi máy, không tính lần thử của tin.
                bool invalid = text.Contains("UNREGISTERED", StringComparison.OrdinalIgnoreCase) || text.Contains("SENDER_ID_MISMATCH", StringComparison.OrdinalIgnoreCase)
                    || (response.StatusCode == HttpStatusCode.BadRequest && text.Contains("registration token", StringComparison.OrdinalIgnoreCase));
                bool config = !invalid && response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound;
                return new FcmSendResult(false, InvalidToken: invalid, Error: $"FCM {(int)response.StatusCode} {ErrorStatus(text)}".Trim(), ConfigError: config);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                return new FcmSendResult(false, Error: "Không kết nối được FCM: " + ex.GetType().Name);
            }
        }

        private static async Task<string> AccessTokenAsync(string serviceAccount, CancellationToken ct)
        {
            if (_accessToken != null && _accessTokenFor == serviceAccount && DateTime.UtcNow < _accessTokenExpiresUtc)
            {
                return _accessToken;
            }
            await TokenLock.WaitAsync(ct);
            try
            {
                if (_accessToken != null && _accessTokenFor == serviceAccount && DateTime.UtcNow < _accessTokenExpiresUtc)
                {
                    return _accessToken;
                }
                using var doc = JsonDocument.Parse(DecodeAccount(serviceAccount));
                string email = doc.RootElement.GetProperty("client_email").GetString()!;
                string key = doc.RootElement.GetProperty("private_key").GetString()!;
                string tokenUri = doc.RootElement.TryGetProperty("token_uri", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString()! : DefaultTokenUri;
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string header = B64(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
                string claims = B64(JsonSerializer.SerializeToUtf8Bytes(new { iss = email, scope = Scope, aud = tokenUri, iat = now, exp = now + 3600 }));
                using var rsa = RSA.Create();
                rsa.ImportFromPem(key);
                string signature = B64(rsa.SignData(Encoding.ASCII.GetBytes(header + "." + claims), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
                using var request = new HttpRequestMessage(HttpMethod.Post, tokenUri)
                {
                    Content = new FormUrlEncodedContent(new Dictionary<string, string>
                    {
                        ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                        ["assertion"] = header + "." + claims + "." + signature,
                    }),
                };
                using var response = await Client.SendAsync(request, ct);
                string text = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException("Google từ chối khóa tài khoản dịch vụ: " + (int)response.StatusCode);
                }
                using var result = JsonDocument.Parse(text);
                string access = result.RootElement.GetProperty("access_token").GetString()!;
                int expires = result.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out int s) ? s : 3600;
                _accessToken = access;
                _accessTokenFor = serviceAccount;
                _accessTokenExpiresUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expires - 300));
                return access;
            }
            finally
            {
                TokenLock.Release();
            }
        }

        /// <summary>Khóa để nguyên JSON hoặc base64 một dòng (tiện đặt trong .env).</summary>
        private static string DecodeAccount(string value)
        {
            string v = value.Trim();
            return v.StartsWith('{') ? v : Encoding.UTF8.GetString(Convert.FromBase64String(v));
        }

        private static string B64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string? Read(string json, string key)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string ErrorStatus(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("status", out var s) ? s.GetString() ?? string.Empty : string.Empty;
            }
            catch (JsonException)
            {
                return string.Empty;
            }
        }
    }
}

using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using Microsoft.Extensions.Configuration;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.1 (D-214 f1): lời gọi gateway không có người hỏi bị từ chối (THIEU_NGUOI_HOI) – test việc nền gửi vé <c>job:</c> ký bằng khóa test,
    /// đúng như AppDelicare.Job làm thật.
    /// </summary>
    internal static class AgentTestTicket
    {
        private static readonly IConfiguration Config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = InMemoryApiFactory.SigningKey }).Build();

        public static string Job(string task = "test", int minutes = 30) => AgentJobTicket.Issue(Config, task, DateTime.UtcNow, minutes);
    }
}

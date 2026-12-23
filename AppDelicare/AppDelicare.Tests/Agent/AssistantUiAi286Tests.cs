using AppDelicare.Services.Implement.Agent;
using FluentAssertions;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.6 (D-215): một trợ lý trên web – màn #/ai-bot-tro-ly + khung nổi dùng chung; tab Chat của Trung tâm Agent bỏ (chuyển hướng);
    /// không còn ô chọn agent; lỗi kiểu OpenAI {"error":{"message"}} của lõi trợ lý (hạn mức, quyền…) hiện đúng câu cho người hỏi.
    /// </summary>
    public class AssistantUiAi286Tests
    {
        private static string Js(string file)
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "app-delicare-client", "src", "assets", "delicare", "js", "modules", file);
                if (File.Exists(p)) return File.ReadAllText(p);
            }
            throw new InvalidOperationException("Không tìm thấy engine giao diện " + file);
        }

        [Theory]
        [InlineData("{\"error\":{\"message\":\"Đã dùng hết hạn mức tháng – chỉ còn câu hỏi nhanh\",\"code\":\"quota\"}}", "Đã dùng hết hạn mức tháng – chỉ còn câu hỏi nhanh")]
        [InlineData("{\"error\":{\"code\":\"x\"}}", null)]
        [InlineData("<html>502</html>", null)]
        [InlineData("", null)]
        [InlineData("[1,2]", null)]
        public void Error_message_of_assistant_core_is_read(string body, string? expected)
            => AgentChatService.ErrorMessage(body).Should().Be(expected);

        [Fact]
        public void Long_error_message_is_cut_to_300()
            => AgentChatService.ErrorMessage("{\"error\":{\"message\":\"" + new string('a', 500) + "\"}}")!.Length.Should().Be(300);

        [Fact]
        public void Web_has_one_assistant_screen_without_agent_picker_or_chat_tab()
        {
            string ai = Js("ai.js"), assist = Js("ai-assist.js");
            ai.Should().Contain("APP.register('ai-bot-tro-ly'").And.Contain("def('ai-bot-tro-ly'");
            ai.Should().NotContain("['chat', 'Chat với agent'", "tab Chat bỏ – chuyển sang màn Trợ lý");
            ai.Should().Contain("if (p.tab === 'chat') return toAssist(p)", "liên kết cũ ?tab=chat vẫn mở được");
            assist.Should().NotContain("id=\"asAg\"", "không còn ô chọn agent");
            assist.Should().Contain("Trợ lý có thể nhầm, hãy kiểm lại số quan trọng. Câu hỏi được lưu theo quy định công ty.");
            assist.Should().Contain("Đang xem: ");
            assist.Should().Contain("tier: ctx.tier || null", "nút Phân tích kỹ hơn gửi bậc model");
        }
    }
}

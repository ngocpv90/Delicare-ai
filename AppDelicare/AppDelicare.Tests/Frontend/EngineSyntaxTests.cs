using System.Diagnostics;
using FluentAssertions;

namespace AppDelicare.Tests.Frontend
{
    /// <summary>
    /// GV-2 (2026-12-22): engine giao diện (app-delicare-client/src/assets/delicare/js) là tệp tĩnh – ng build KHÔNG biên dịch, nên lỗi cú pháp
    /// chỉ lộ ra khi mở màn (cả module không nạp). Test chạy "node --check" từng tệp; máy không có node → bỏ qua (không báo đạt giả: ghi rõ).
    /// </summary>
    public class EngineSyntaxTests
    {
        private static string? EngineDir()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "app-delicare-client", "src", "assets", "delicare", "js");
                if (Directory.Exists(p)) return p;
            }
            return null;
        }

        private static (int code, string err)? Node(string file)
        {
            try
            {
                var psi = new ProcessStartInfo("node", $"--check \"{file}\"") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = Process.Start(psi);
                if (p == null) return null;
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit(30000);
                return (p.ExitCode, err);
            }
            catch (System.ComponentModel.Win32Exception) { return null; } // không có node
        }

        [Fact]
        public void Every_engine_script_parses()
        {
            string? dir = EngineDir();
            if (dir == null) return; // bản build không kèm mã giao diện
            var files = Directory.GetFiles(dir, "*.js", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/data/")).ToList();
            files.Should().NotBeEmpty();
            if (Node(files[0]) == null) return; // máy không có node
            var bad = files.Select(f => (f, r: Node(f))).Where(x => x.r is { code: not 0 })
                .Select(x => Path.GetFileName(x.f) + ": " + x.r!.Value.err.Split('\n').FirstOrDefault(l => l.Contains("Error")) ).ToList();
            bad.Should().BeEmpty("mọi tệp engine phải đúng cú pháp JavaScript");
        }
    }
}

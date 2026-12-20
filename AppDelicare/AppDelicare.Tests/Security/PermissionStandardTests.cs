using System.Text.RegularExpressions;
using AppDelicare.Services.Implement;
using FluentAssertions;

namespace AppDelicare.Tests.Security
{
    /// <summary>
    /// ADM-GRP-1 (D-206 l): tệp hằng số PermissionStandard.Generated.cs (màn Nhóm quyền đọc lúc chạy – "lệch chuẩn", "Đặt lại theo chuẩn")
    /// phải khớp từng ô với script DB/scripts/D79_permission_matrix.sql – cả hai sinh từ Seeds.Menu5.cs. Lệch → chạy lại CodeGen --layers security.
    /// </summary>
    public class PermissionStandardTests
    {
        private static string RepoPath(params string[] parts)
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
            {
                dir = Path.GetDirectoryName(dir);
            }
            return Path.Combine([dir!, .. parts]);
        }

        [Fact]
        public void Generated_standard_matrix_matches_the_d79_script_cell_by_cell()
        {
            var script = Regex.Matches(File.ReadAllText(RepoPath("DB", "scripts", "D79_permission_matrix.sql")),
                    @"\(N'([A-Z-]+)', N'(#/[^']+)', ([01]), ([01]), ([01]), ([01]), ([01]), ([01]), ([01])\)")
                .Select(m => (Role: m.Groups[1].Value, Link: m.Groups[2].Value, Bits: string.Concat(Enumerable.Range(3, 7).Select(i => m.Groups[i].Value))))
                .Where(x => x.Bits != "0000000")
                .ToDictionary(x => (x.Role, x.Link), x => x.Bits);
            var generated = PermissionStandard.Matrix.SelectMany(r => r.Value.Select(c => (Key: (r.Key, c.Key), c.Value))).ToDictionary(x => x.Key, x => x.Value);
            script.Should().NotBeEmpty();
            generated.Should().BeEquivalentTo(script);
            PermissionStandard.Matrix.Keys.Should().BeSubsetOf(PermissionStandard.StandardRoles);
            PermissionStandard.LegacyRoles.Should().BeSubsetOf(PermissionStandard.StandardRoles);
            PermissionStandard.HeadBase.Keys.Concat(PermissionStandard.HeadBase.Values).Should().BeSubsetOf(PermissionStandard.StandardRoles);
            generated.Keys.Select(k => k.Item2).Should().BeSubsetOf(PermissionStandard.Links);
        }
    }
}

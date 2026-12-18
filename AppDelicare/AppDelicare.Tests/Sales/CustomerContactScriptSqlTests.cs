using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// CUST-1.A (D-205 e): DB/scripts/CUST1_migrate_contacts.sql trên SQL Server thật (DB dev), trong 1 transaction rồi ROLLBACK:
    /// khách DN – người đại diện + người liên hệ cũ thành 2 liên hệ có vai trò (trùng tên → 1 người 2 vai trò), điểm giao đầu được đặt mặc định;
    /// khách cá nhân bỏ qua; chạy lại lần 2 = 0 việc. DB chưa có cột Roles (migration 20261218_02) thì Skip.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class CustomerContactScriptSqlTests(ApiFactory factory)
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

        private static async Task<object?> ScalarAsync(SqlConnection cn, SqlTransaction tx, string sql)
        {
            await using var cmd = new SqlCommand(sql, cn, tx) { CommandTimeout = 300 };
            return await cmd.ExecuteScalarAsync();
        }

        private static async Task RunAsync(SqlConnection cn, SqlTransaction tx, string sql)
        {
            await using var cmd = new SqlCommand(sql, cn, tx) { CommandTimeout = 300 };
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.NextResultAsync()) { }
        }

        [SkippableFact]
        public async Task Script_moves_legacy_contacts_into_roles_and_rerun_changes_nothing()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            string connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("MainConnectionString")!;
            await using var cn = new SqlConnection(connectionString);
            await cn.OpenAsync();
            await using (var check = new SqlCommand("SELECT COL_LENGTH(N'dbo.CustomerContact', N'Roles')", cn))
            {
                Skip.If(await check.ExecuteScalarAsync() is DBNull or null, "DB chưa chạy migration 20261218_02 (CustomerContact.Roles)");
            }
            await using var tx = (SqlTransaction)await cn.BeginTransactionAsync();
            try
            {
                Guid by = (Guid)(await ScalarAsync(cn, tx, "SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0"))!;
                Guid c1 = Guid.NewGuid(), c2 = Guid.NewGuid(), c3 = Guid.NewGuid(), l1 = Guid.NewGuid(), l2 = Guid.NewGuid();
                string k = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
                await RunAsync(cn, tx, $@"
SET QUOTED_IDENTIFIER ON;
INSERT INTO dbo.Customer (Id, Code, CIF, CustomerType, Status, Name, LegalName, DisplayName, LegalRepresentativeName, ContactPersonName, ContactPersonPhone, ContactPersonEmail, CreatedDate, CreatedBy, IsDeleted) VALUES
  ('{c1}', N'KHSQL-{k}-1', N'KHSQL-{k}-1', N'BUSINESS', N'Active', N'[TEST] DN 2 người {k}', N'[TEST] DN 2 người {k}', N'[TEST] DN 2 người {k}', N'Nguyễn Đại Diện {k}', N'Trần Liên Hệ {k}', N'0901234567', N'lh{k}@x.vn', GETDATE(), '{by}', 0),
  ('{c2}', N'KHSQL-{k}-2', N'KHSQL-{k}-2', N'BUSINESS', N'Active', N'[TEST] DN trùng tên {k}', N'[TEST] DN trùng tên {k}', N'[TEST] DN trùng tên {k}', N'Lê Một Người {k}', N'lê một người {k}', N'0907654321', NULL, GETDATE(), '{by}', 0),
  ('{c3}', N'KHSQL-{k}-3', N'KHSQL-{k}-3', N'INDIVIDUAL', N'Active', N'[TEST] Cá nhân {k}', N'[TEST] Cá nhân {k}', N'[TEST] Cá nhân {k}', NULL, N'Người cũ {k}', NULL, NULL, GETDATE(), '{by}', 0);
INSERT INTO dbo.CustomerDeliveryLocation (Id, CustomerId, Code, Name, Address, Status, CreatedDate, CreatedBy, IsDeleted) VALUES
  ('{l1}', '{c1}', N'DPSQL-{k}-1', N'[TEST] Cổng 1', N'Địa chỉ 1', N'Active', GETDATE(), '{by}', 0),
  ('{l2}', '{c1}', N'DPSQL-{k}-2', N'[TEST] Cổng 2', N'Địa chỉ 2', N'Active', GETDATE(), '{by}', 0);");

                string script = File.ReadAllText(RepoPath("DB", "scripts", "CUST1_migrate_contacts.sql")).Replace("$(DryRun)", "0");
                await RunAsync(cn, tx, script);

                string rolesSql = $"SELECT STRING_AGG(CONCAT(FullName, N'=', Roles, N'/', CAST(IsPrimary AS INT), N'/', SortOrder), N';') WITHIN GROUP (ORDER BY SortOrder) FROM dbo.CustomerContact WHERE CustomerId = '{c1}' AND ISNULL(IsDeleted, 0) = 0";
                ((string)(await ScalarAsync(cn, tx, rolesSql))!).Should().Be($"Trần Liên Hệ {k}=CONTACT/1/1;Nguyễn Đại Diện {k}=LEGAL_REP/0/2",
                    "người liên hệ cũ thành liên hệ chính (SortOrder 1), người đại diện thành vai trò LEGAL_REP");
                ((string)(await ScalarAsync(cn, tx, $"SELECT Phone FROM dbo.CustomerContact WHERE CustomerId = '{c1}' AND Roles = N'CONTACT'"))!).Should().Be("0901234567");
                ((string)(await ScalarAsync(cn, tx, $"SELECT STRING_AGG(Roles, N';') FROM dbo.CustomerContact WHERE CustomerId = '{c2}' AND ISNULL(IsDeleted, 0) = 0"))!)
                    .Should().Be("LEGAL_REP,CONTACT", "trùng tên (không phân biệt hoa thường) → 1 người 2 vai trò");
                ((int)(await ScalarAsync(cn, tx, $"SELECT COUNT(*) FROM dbo.CustomerContact WHERE CustomerId = '{c3}'"))!).Should().Be(0, "khách cá nhân không chuyển liên hệ");
                ((int)(await ScalarAsync(cn, tx, $"SELECT CAST(IsDefault AS INT) * 10 + SortOrder FROM dbo.CustomerDeliveryLocation WHERE Id = '{l1}'"))!).Should().Be(11, "điểm giao đầu = mặc định");
                ((int)(await ScalarAsync(cn, tx, $"SELECT CAST(IsDefault AS INT) * 10 + SortOrder FROM dbo.CustomerDeliveryLocation WHERE Id = '{l2}'"))!).Should().Be(2);

                string countSql = $@"SELECT (SELECT COUNT(*) FROM dbo.CustomerContact WHERE CustomerId IN ('{c1}', '{c2}', '{c3}')) * 1000
                    + (SELECT COUNT(*) FROM dbo.AuditChange WHERE Changes LIKE N'%CUST-1 chuyển dữ liệu%' AND (IdChange IN ('{l1}', '{l2}') OR IdChange IN (SELECT Id FROM dbo.CustomerContact WHERE CustomerId IN ('{c1}', '{c2}'))))";
                int before = (int)(await ScalarAsync(cn, tx, countSql))!;
                before.Should().Be(3 * 1000 + 4, "3 liên hệ tạo mới + 1 điểm mặc định ghi nhật ký");

                await RunAsync(cn, tx, script);
                ((int)(await ScalarAsync(cn, tx, countSql))!).Should().Be(before, "chạy lại lần 2 = 0 việc");
                ((string)(await ScalarAsync(cn, tx, rolesSql))!).Should().Be($"Trần Liên Hệ {k}=CONTACT/1/1;Nguyễn Đại Diện {k}=LEGAL_REP/0/2");
            }
            finally
            {
                await tx.RollbackAsync();
            }
        }
    }
}

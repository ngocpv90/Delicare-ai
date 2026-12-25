#nullable enable
using System.Collections.Concurrent;
using System.Reflection;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1.3: phần chung của các bộ ghi. Mỗi dòng gọi đúng hàm Save của màn nhập tay (một luật, một chỗ); dòng SAME bỏ qua; ô trống trong tệp giữ giá trị đang có.
    /// Service con trả lỗi bằng ResponseCode mà không ném → phải chuyển thành câu lỗi có số dòng để hoàn tác cả đợt.
    /// </summary>
    public abstract class MasterImportWriterBase : IMasterImportWriter
    {
        public abstract string Table { get; }
        public abstract int Order { get; }
        public abstract Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows);

        /// <summary>Ghi lần lượt từng dòng thay đổi; thả bộ theo dõi EF định kỳ để đợt vài nghìn dòng không chậm dần.</summary>
        protected static async Task<string?> EachAsync(MasterImportContext context, IEnumerable<MasterImportRow> rows, string table, Func<MasterImportRow, Task<string?>> write)
        {
            int n = 0;
            foreach (var r in rows.Where(r => r.Change != "SAME"))
            {
                if (await write(r) is { } error) return At(table, r, error);
                if (++n % 20 == 0) context.Db.ChangeTracker.Clear();
            }
            context.Db.ChangeTracker.Clear();
            return null;
        }

        protected static string At(string table, MasterImportRow r, string error) => $"Bảng {table} – {MasterImportSchema.ByCode[table].Name}, dòng {r.Row}: {error}";

        protected static string? Error<T>(IResult<T> result) => result.ResponseCode == 200 ? null : string.IsNullOrWhiteSpace(result.ResponseMessage) ? "Không lưu được." : result.ResponseMessage;

        protected static string Type(object? exist) => exist == null ? ConstantHelper.TypeSave.Insert : ConstantHelper.TypeSave.Update;

        /// <summary>Lưu bản ghi mới với đúng mã trong tệp.</summary>
        protected static async Task<string?> SaveAsync<T>(DocumentKind kind, string? code, object? exist, Func<Task<IResult<T>>> save)
        {
            using var scope = exist == null && code != null ? ImportCodeScope.Use(kind, code) : null;
            return Error(await save());
        }

        /// <summary>Mã → Id trong hệ thống (gồm bản ghi vừa ghi ở bảng trước của cùng đợt).</summary>
        protected static async Task<Dictionary<string, Guid>> IdsAsync<T>(IQueryable<T> source, System.Linq.Expressions.Expression<Func<T, KeyValuePair<string?, Guid>>> select)
        {
            var d = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            foreach (var (code, id) in await source.Select(select).ToListAsync()) if (!string.IsNullOrWhiteSpace(code)) d.TryAdd(code.Trim(), id);
            return d;
        }

        protected static Guid? Find(IReadOnlyDictionary<string, Guid> ids, string? code) => code != null && ids.TryGetValue(code.Trim(), out var id) ? id : null;

        protected static async Task<Guid?> CompanyAsync(MasterImportContext c) => await c.Db.Company.AsNoTracking().Where(x => !x.IsDeleted).OrderBy(x => x.Code).Select(x => (Guid?)x.Id).FirstOrDefaultAsync();

        private static readonly ConcurrentDictionary<(Type, Type), (PropertyInfo From, PropertyInfo To)[]> Maps = new();

        /// <summary>Yêu cầu lưu dựng từ bản ghi đang có (cùng tên cột) → chỉ ô có trong tệp mới đổi, vì Save ghi đè cả ô trống.</summary>
        protected static TRequest From<TRequest>(object? entity) where TRequest : new()
        {
            var request = new TRequest();
            if (entity == null) return request;
            foreach (var (from, to) in Maps.GetOrAdd((entity.GetType(), typeof(TRequest)), k => [.. from t in k.Item2.GetProperties() where t.CanWrite && t.GetIndexParameters().Length == 0
                         let f = k.Item1.GetProperty(t.Name) where f != null && f.CanRead && (Nullable.GetUnderlyingType(t.PropertyType) ?? t.PropertyType) == (Nullable.GetUnderlyingType(f.PropertyType) ?? f.PropertyType)
                         select (f, t)]))
            {
                if (from.GetValue(entity) is { } value) to.SetValue(request, value);
            }
            return request;
        }
    }
}

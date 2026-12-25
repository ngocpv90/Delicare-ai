#nullable enable
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1 (D-223): ngoại lệ D-63 / D-205 CHỈ cho lần nhập dữ liệu gốc – bản ghi mới giữ đúng mã trong tệp (mã AMIS) thay vì mã máy chủ cấp.
    /// Bộ ghi mở phạm vi quanh đúng một lần Save; <see cref="DocumentNumberService.NextCodeAsync"/> lấy mã này một lần rồi thôi (mã con tự tạo trong cùng lần lưu vẫn do máy cấp).
    /// </summary>
    internal static class ImportCodeScope
    {
        private sealed class Holder { public DocumentKind Kind; public string? Code; }
        private static readonly AsyncLocal<Holder?> Current = new();

        public static IDisposable Use(DocumentKind kind, string code)
        {
            var previous = Current.Value;
            Current.Value = new Holder { Kind = kind, Code = code };
            return new Scope(previous);
        }

        public static string? Take(DocumentKind kind)
        {
            if (Current.Value is not { Code: { } code } h || h.Kind != kind) return null;
            h.Code = null;
            return code;
        }

        private sealed class Scope(Holder? previous) : IDisposable
        {
            public void Dispose() => Current.Value = previous;
        }
    }
}

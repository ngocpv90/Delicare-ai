using AppDelicare.Data.Connection;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-2.1 (D-164 l): phạm vi nhà máy của kho – MỘT hàm dùng chung cho mọi API kho. Nhà máy = đơn vị tổ chức (không bảng phân công):
    /// nhân viên thấy kho có <c>Warehouse.OrganizationUnitId</c> thuộc nhà máy của mình (đơn vị Bếp / Chi nhánh gần nhất phía trên đơn vị
    /// của nhân viên, gồm mọi đơn vị con) + kho chưa gắn đơn vị (dùng chung). Lãnh đạo / quản trị thấy tất cả: tài khoản quản trị, người
    /// không có hồ sơ nhân viên (job / bot / agent), nhân viên thuộc Ban điều hành / Công ty hoặc không nằm dưới nhà máy nào.
    /// Trả <c>null</c> = không lọc. Hiện 1 nhà máy → mọi người thấy như nhau; khi có thêm nhà máy chỉ cần gắn đơn vị cho kho + nhân viên.
    /// </summary>
    public static class WarehouseScope
    {
        /// <summary>Loại đơn vị là "nhà máy" (ReferenceLists:OrganizationUnitType).</summary>
        public static readonly string[] PlantUnitTypes = ["KITCHEN", "BRANCH"];

        /// <summary>Loại đơn vị lãnh đạo – thấy mọi kho.</summary>
        public static readonly string[] LeaderUnitTypes = ["BOARD", "COMPANY"];

        /// <summary>Nhà máy của người dùng: (Id, tên) đơn vị Bếp / Chi nhánh gần nhất; <c>Leader</c> = thấy mọi kho (quản trị, lãnh đạo, không hồ sơ nhân viên, ngoài nhà máy).</summary>
        public static async Task<(Guid? PlantId, string? PlantName, bool Leader)> PlantOfAsync(DatabaseContext db, Guid userId)
        {
            if (userId == Guid.Empty || await db.User.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsAdmin == true))
            {
                return (null, null, true);
            }
            var employee = await HrRules.ResolveEmployeeAsync(db, userId);
            if (employee?.OrganizationUnitId is not { } unitId)
            {
                return (null, null, true);
            }
            var units = await db.OrganizationUnit.AsNoTracking().Where(o => !o.IsDeleted).Select(o => new { o.Id, o.ParentId, o.UnitType, o.Name }).ToListAsync();
            var byId = units.ToDictionary(u => u.Id);
            for (Guid? cur = unitId; cur is { } id && byId.TryGetValue(id, out var u); cur = u.ParentId)
            {
                string type = (u.UnitType ?? string.Empty).ToUpperInvariant();
                if (LeaderUnitTypes.Contains(type))
                {
                    return (null, null, true);
                }
                if (PlantUnitTypes.Contains(type))
                {
                    return (u.Id, u.Name, false);
                }
            }
            return (null, null, true);
        }

        /// <summary>Id kho người dùng được thấy; <c>null</c> = tất cả.</summary>
        public static async Task<HashSet<Guid>?> AllowedWarehouseIdsAsync(DatabaseContext db, Guid userId)
        {
            var (plant, _, leader) = await PlantOfAsync(db, userId);
            if (leader || plant == null)
            {
                return null;
            }
            var scope = await HrRules.OrganizationScopeAsync(db, plant) ?? [];
            var ids = await db.Warehouse.AsNoTracking()
                .Where(w => !w.IsDeleted && (w.OrganizationUnitId == null || scope.Contains(w.OrganizationUnitId.Value)))
                .Select(w => w.Id).ToListAsync();
            return [.. ids];
        }

        /// <summary>Lọc truy vấn theo kho được phép (<paramref name="allowed"/> null = không lọc).</summary>
        public static IQueryable<T> Apply<T>(IQueryable<T> query, HashSet<Guid>? allowed, System.Linq.Expressions.Expression<Func<T, Guid?>> warehouseOf)
        {
            if (allowed == null)
            {
                return query;
            }
            var param = warehouseOf.Parameters[0];
            var body = System.Linq.Expressions.Expression.Call(
                typeof(Enumerable), nameof(Enumerable.Contains), [typeof(Guid?)],
                System.Linq.Expressions.Expression.Constant(allowed.Select(g => (Guid?)g).ToList()), warehouseOf.Body);
            return query.Where(System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(body, param));
        }
    }
}

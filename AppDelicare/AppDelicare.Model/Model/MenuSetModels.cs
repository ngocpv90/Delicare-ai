#nullable enable
using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Model
{
    /// <summary>
    /// MENU-SET (D-207 a, b, i): quy ước Danh sách menu – menu = dòng <c>Menu</c> có <c>MenuType = 'SET'</c>, bữa gắn ở <c>Menu.MealTypes</c>
    /// (mã bữa ReferenceLists:MealType ngăn cách dấu phẩy, VD "SANG,DEM"), món ở <c>MenuLine</c> (không ngày, không lựa chọn).
    /// Trạng thái: Active (Đang dùng) · Inactive (Ngừng) · OverCap (Vượt trần – hệ thống gắn khi giá đổi làm vượt trần).
    /// </summary>
    public static class MenuSetRules
    {
        public const string Type = "SET";
        public const string Active = "Active";
        public const string Inactive = "Inactive";
        public const string OverCap = "OverCap";
        /// <summary>Thứ tự bữa (giống MenuService.MealOrder).</summary>
        public static readonly string[] Meals = ["SANG", "TRUA", "TOI", "DEM"];

        public static string StatusLabel(string? status) => status switch
        {
            Active => "Đang dùng",
            Inactive => "Ngừng",
            OverCap => "Vượt trần",
            _ => status ?? string.Empty,
        };

        /// <summary>"sang, Trua ,X" → ["SANG","TRUA"] (bỏ mã lạ, giữ thứ tự bữa).</summary>
        public static List<string> ParseMeals(string? mealTypes)
        {
            var set = (mealTypes ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.ToUpperInvariant()).ToHashSet();
            return Meals.Where(set.Contains).ToList();
        }

        public static string JoinMeals(IEnumerable<string> meals) => string.Join(",", ParseMeals(string.Join(",", meals)));
    }

    /// <summary>Lọc Danh sách menu (GET Menu/GetSetList).</summary>
    public class MenuSetSearchRequest
    {
        /// <summary>Tìm theo tên, mã menu, tên món (không dấu).</summary>
        public string? SearchText { get; set; }
        /// <summary>Mã bữa (SANG / TRUA / TOI / DEM); trống = mọi bữa.</summary>
        public string? MealType { get; set; }
        /// <summary>Active / Inactive / OverCap; "ALL" = mọi trạng thái; trống = Đang dùng + Vượt trần (chưa ngừng).</summary>
        public string? Status { get; set; }
        /// <summary>Chỉ menu vượt trần ít nhất một bữa gắn.</summary>
        public bool OverOnly { get; set; }
    }

    /// <summary>Một món của menu khi lưu.</summary>
    public class MenuSetLineRequest
    {
        public Guid DishId { get; set; }
        /// <summary>Khẩu phần (mặc định 1).</summary>
        public decimal? PortionQty { get; set; }
    }

    /// <summary>Tạo / sửa menu (POST Menu/InsertSet | PUT Menu/UpdateSet – JSON vì có danh sách món lồng).</summary>
    public class MenuSetSaveRequest
    {
        public Guid? Id { get; set; }
        [MaxLength(500)]
        public string? Name { get; set; }
        /// <summary>Bữa gắn – mã bữa ngăn cách dấu phẩy (VD "TRUA,TOI").</summary>
        [MaxLength(50)]
        public string? MealTypes { get; set; }
        /// <summary>true = Đang dùng (chặn nếu vượt trần), false = Ngừng.</summary>
        public bool Active { get; set; } = true;
        public string? Note { get; set; }
        public List<MenuSetLineRequest> Lines { get; set; } = [];
    }

    /// <summary>Trần / FC của menu theo một bữa gắn.</summary>
    public class MenuSetMealFcModel
    {
        public string MealType { get; set; } = string.Empty;
        public string MealName { get; set; } = string.Empty;
        /// <summary>Giá suất chuẩn của bữa (BusinessRules:Menu:StandardPrice…); null = chưa đặt.</summary>
        public decimal? StandardPrice { get; set; }
        /// <summary>Trần = giá suất chuẩn × FC mục tiêu; null = chưa đặt giá chuẩn.</summary>
        public decimal? Cap { get; set; }
        /// <summary>FC % = giá NL / giá suất chuẩn × 100; null = chưa đặt giá chuẩn.</summary>
        public decimal? FcPct { get; set; }
        public bool Over { get; set; }
    }

    public class MenuSetDishModel
    {
        public Guid DishId { get; set; }
        public string? DishCode { get; set; }
        public string? DishName { get; set; }
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public decimal PortionQty { get; set; } = 1m;
        /// <summary>Giá NL / suất của món × khẩu phần; null = chưa có giá thành chuẩn.</summary>
        public decimal? Cost { get; set; }
        public bool HasLockedRecipe { get; set; }
    }

    public class MenuSetRowModel
    {
        public int STT { get; set; }
        public Guid Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public List<string> MealTypes { get; set; } = [];
        public decimal Cost { get; set; }
        /// <summary>Có món chưa có giá thành chuẩn → giá NL chưa đủ.</summary>
        public bool CostIncomplete { get; set; }
        public List<MenuSetMealFcModel> ListFc { get; set; } = [];
        public bool Over { get; set; }
        /// <summary>Trạng thái hiển thị (Active / Inactive / OverCap) – Active mà giá hiện tại vượt trần → OverCap.</summary>
        public string Status { get; set; } = MenuSetRules.Active;
        public string StatusName { get; set; } = string.Empty;
        /// <summary>Ngày gần nhất menu được dùng trong thực đơn tuần (MenuLine.SourceMenuId); null = chưa dùng.</summary>
        public DateTime? LastUsed { get; set; }
        public int? DaysSinceUsed { get; set; }
        public int DishMissingRecipe { get; set; }
        public string? Note { get; set; }
        public List<MenuSetDishModel> ListDish { get; set; } = [];
    }

    public class MenuSetListModel
    {
        public List<MenuSetRowModel> ListData { get; set; } = [];
        public int ActiveCount { get; set; }
        /// <summary>Số menu đang dùng, trong trần, gắn Trưa hoặc Tối (cần ≥ 14 cho 1 tuần không lặp).</summary>
        public int PairLunchDinner { get; set; }
        /// <summary>Số menu đang dùng, trong trần, gắn Sáng hoặc Đêm.</summary>
        public int PairBreakfastNight { get; set; }
        public int OverCount { get; set; }
        /// <summary>Số menu cần cho một cặp bữa để 1 tuần không lặp (7 ngày × 2 bữa).</summary>
        public int NeedPerPair { get; set; } = 14;
        public decimal FcTargetPct { get; set; }
        public List<MenuSetMealFcModel> ListCap { get; set; } = [];
    }

    /// <summary>Một lần dùng của menu (xem chi tiết / lịch dùng).</summary>
    public class MenuSetUsageModel
    {
        public Guid MenuId { get; set; }
        public string? MenuCode { get; set; }
        public DateTime Date { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public int OptionNo { get; set; }
    }

    public class MenuSetDetailModel
    {
        public MenuSetRowModel Set { get; set; } = new();
        public List<MenuSetUsageModel> ListUsage { get; set; } = [];
    }

    /// <summary>Tính thử giá / FC khi đang nhập form (POST Menu/PreviewSet).</summary>
    public class MenuSetPreviewModel
    {
        public decimal Cost { get; set; }
        public bool CostIncomplete { get; set; }
        public List<MenuSetMealFcModel> ListFc { get; set; } = [];
        public List<MenuSetDishModel> ListDish { get; set; } = [];
        public List<string> ListError { get; set; } = [];
        /// <summary>TDM-2 (D-224 f): cảnh báo không chặn lưu (vượt trần / FC).</summary>
        public List<string> ListWarning { get; set; } = [];
    }

    /// <summary>Món chọn được cho menu (chỉ món có công thức khóa) – GET Menu/GetSetDishes.</summary>
    public class MenuSetDishOptionModel
    {
        public Guid DishId { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public decimal? Cost { get; set; }
        public bool HasLockedRecipe { get; set; }
    }
}

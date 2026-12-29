#nullable enable
using System.ComponentModel.DataAnnotations;

namespace AppDelicare.Model.Model
{
    /// <summary>HR-ACC-1.6 (D-82 f, g): nội dung đề xuất của yêu cầu tài khoản (PayloadJson.proposal). IT đổi <see cref="Groups"/> được trước khi Duyệt.</summary>
    public class AccountProposalModel
    {
        /// <summary>Tên nhóm quyền (UserGroup.Name) sẽ cấp – ghi đè toàn bộ nhóm hiện tại khi duyệt.</summary>
        public List<string> Groups { get; set; } = [];
        /// <summary>UI-6.55 (D-150 c): tên đăng nhập sẽ tạo (yêu cầu cấp tài khoản) – gợi ý tên + chữ đầu họ / đệm, IT sửa được khi duyệt.</summary>
        public string? UserName { get; set; }
        /// <summary>Nhóm hiện tại lúc gửi (Đổi nhóm quyền) – chỉ để hiển thị.</summary>
        public List<string> PreviousGroups { get; set; } = [];
        public string? PositionCode { get; set; }
        public string? PositionName { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>HR-ACC-1.8 (D-82 j): khối Tài khoản trên Nhân viên 360.</summary>
    public class EmployeeAccountModel
    {
        /// <summary>None · Pending · Active · Locked (AccountLifecycleCodes).</summary>
        public string Status { get; set; } = "None";
        public string? StatusName { get; set; }
        public Guid? UserId { get; set; }
        public string? UserName { get; set; }
        public bool? UserIsActive { get; set; }
        public string? AccountType { get; set; }
        public List<string> Groups { get; set; } = [];
        /// <summary>Nhóm gợi ý theo chức danh (BusinessRules:PositionDefaultGroups).</summary>
        public List<string> SuggestedGroups { get; set; } = [];
        /// <summary>Lần đăng nhập cuối – chưa có chỗ lưu (GAP-ACC-01) → luôn null.</summary>
        public DateTime? LastLoginAt { get; set; }
        /// <summary>Đã gắn qua Employee.PersonId (false = còn đoán cũ / chưa có).</summary>
        public bool Linked { get; set; }
        public Guid? PendingRequestId { get; set; }
        public string? PendingRequestNo { get; set; }
        public string? PendingType { get; set; }
        public string? PendingTypeName { get; set; }
        /// <summary>Nút theo quyền của người xem: request (NS – Đề nghị cấp), create / lock / reset (IT).</summary>
        public List<string> Actions { get; set; } = [];
    }

    /// <summary>HR-ACC-1.8: 1 dòng màn Tài khoản – nhân viên gắn với tài khoản + nhãn loại + cảnh báo đã nghỉ còn mở.</summary>
    public class AccountLinkRowModel
    {
        public Guid UserId { get; set; }
        public string? UserName { get; set; }
        public bool IsActive { get; set; }
        public string AccountType { get; set; } = "INTERNAL";
        public string? KindName { get; set; }
        public Guid? EmployeeId { get; set; }
        public string? EmployeeCode { get; set; }
        public string? EmployeeName { get; set; }
        public string? OrganizationUnitName { get; set; }
        public string? EmployeeStatus { get; set; }
        public string? EmployeeStatusName { get; set; }
        /// <summary>Đã gắn qua PersonId (false + có nhân viên = đoán cũ).</summary>
        public bool Linked { get; set; }
        /// <summary>Nhân viên đã nghỉ nhưng tài khoản còn mở (D-82 j – chỉ tiêu = 0).</summary>
        public bool ResignedButActive { get; set; }
    }

    public class AccountLinkSummaryModel
    {
        public List<AccountLinkRowModel> ListRow { get; set; } = [];
        public int ResignedButActiveCount { get; set; }
        public int UnlinkedCount { get; set; }
        /// <summary>Nhân viên đang làm chưa có tài khoản.</summary>
        public int EmployeeWithoutAccountCount { get; set; }
    }

    /// <summary>HR-ACC-1.8: tab Đối chiếu – nhân viên chưa gắn Person + ứng viên (cùng 3 cách của script D82).</summary>
    public class LinkReviewRowModel
    {
        public Guid EmployeeId { get; set; }
        public string? EmployeeCode { get; set; }
        public string? EmployeeName { get; set; }
        public string? Phone { get; set; }
        public string? OrganizationUnitName { get; set; }
        public string? Status { get; set; }
        /// <summary>SURE (khớp chắc) · MULTI (nhiều ứng viên) · NONE (không khớp).</summary>
        public string Group { get; set; } = "NONE";
        public string? GroupName { get; set; }
        public List<LinkCandidateModel> ListCandidate { get; set; } = [];
    }

    public class LinkCandidateModel
    {
        public Guid PersonId { get; set; }
        public string? FullName { get; set; }
        public string? PhoneNumber { get; set; }
        public List<string> Sources { get; set; } = [];
        public string? SourceText { get; set; }
        public Guid? UserId { get; set; }
        public string? UserName { get; set; }
        public bool? UserIsActive { get; set; }
        public string? LinkedEmployee { get; set; }
    }

    public class LinkReviewModel
    {
        public List<LinkReviewRowModel> ListRow { get; set; } = [];
        public int SureCount { get; set; }
        public int MultiCount { get; set; }
        public int NoneCount { get; set; }
        public int LinkedCount { get; set; }
    }

    /// <summary>Employee/RequestAccount – NS đề nghị cấp tài khoản (hoặc Employee/RequestReopen).</summary>
    public class EmployeeAccountRequest
    {
        [Required]
        public Guid EmployeeId { get; set; }
        /// <summary>Nhóm đề xuất (tên nhóm, cách nhau dấu phẩy) – trống = gợi ý theo chức danh.</summary>
        [MaxLength(1000)]
        public string? Groups { get; set; }
        [MaxLength(500)]
        public string? Reason { get; set; }
        /// <summary>UI-6.55: tên đăng nhập đề xuất (Cấp tài khoản) – trống = hệ thống gợi ý.</summary>
        [MaxLength(30)]
        public string? UserName { get; set; }
    }

    /// <summary>Employee/LinkPerson – gắn nhân viên với 1 Person (hoặc với Person của 1 tài khoản). Cả 2 trống = gỡ liên kết.</summary>
    public class EmployeeLinkPersonRequest
    {
        [Required]
        public Guid EmployeeId { get; set; }
        public Guid? PersonId { get; set; }
        public Guid? UserId { get; set; }
        public bool Unlink { get; set; }
    }

    /// <summary>User/CreateForEmployee – IT (Thêm adm-user) tạo thẳng tài khoản cho nhân viên, không qua duyệt.</summary>
    public class UserCreateForEmployeeRequest
    {
        [Required]
        public Guid EmployeeId { get; set; }
        [MaxLength(1000)]
        public string? Groups { get; set; }
        /// <summary>UI-6.55 (D-150 c): tên đăng nhập – trống = gợi ý "tenhodem" (không còn mặc định = mã NV).</summary>
        [MaxLength(30)]
        public string? UserName { get; set; }
    }

    /// <summary>ACC-OTHER (anh 20/12/2026): User/CreateForPerson – tài khoản đăng nhập cho người KHÔNG phải nhân viên (cộng tác viên, tư vấn, người của đối tác…):
    /// Person + User INTERNAL không gắn Employee, nhóm nghiệp vụ (không nhóm hệ thống / nhóm cũ). Người có quyền Thêm adm-user tạo thẳng, không qua duyệt.</summary>
    public class UserCreateForPersonRequest
    {
        [MaxLength(200)]
        public string? FullName { get; set; }
        [MaxLength(30)]
        public string? PhoneNumber { get; set; }
        [MaxLength(30)]
        public string? UserName { get; set; }
        [MaxLength(1000)]
        public string? Groups { get; set; }
    }

    /// <summary>UI-6.55 (D-150 a): tạo tài khoản cho nhiều nhân viên – kiểm hết trước (trùng giữa các dòng), lỗi dòng nào báo dòng đó, không lỗi mới tạo cả lô trong một giao dịch.</summary>
    public class UserCreateForEmployeesRequest
    {
        public List<UserCreateForEmployeeRequest> ListItem { get; set; } = [];
    }

    public class AccountCreateManyModel
    {
        public List<AccountCreatedModel> ListCreated { get; set; } = [];
        public List<AccountRowErrorModel> ListError { get; set; } = [];
        /// <summary>ACC-XLSX-1: tên đăng nhập / nhóm quyền sẽ dùng cho từng nhân viên (đã kiểm xong – có ở cả lần chỉ kiểm tra).</summary>
        public List<AccountPlannedModel> ListPlanned { get; set; } = [];
    }

    public class AccountPlannedModel
    {
        public Guid EmployeeId { get; set; }
        public string? UserName { get; set; }
        public List<string> Groups { get; set; } = [];
    }

    /// <summary>ACC-XLSX-1: kết quả kiểm tra / tạo tài khoản từ tệp Excel – mỗi dòng của tệp một kết quả.</summary>
    public class AccountImportModel
    {
        public string? FileName { get; set; }
        public int RowCount { get; set; }
        public int ValidCount { get; set; }
        public int ErrorCount { get; set; }
        /// <summary>true = đã tạo tài khoản (lần gửi create=true và mọi dòng hợp lệ).</summary>
        public bool Created { get; set; }
        public List<AccountImportRowModel> ListRow { get; set; } = [];
        public List<AccountCreatedModel> ListCreated { get; set; } = [];
    }

    public class AccountImportRowModel
    {
        /// <summary>Số dòng trong sheet Tài khoản (như Excel hiển thị).</summary>
        public int RowNo { get; set; }
        public string? EmployeeCode { get; set; }
        public string? FullName { get; set; }
        public Guid? EmployeeId { get; set; }
        public string? EmployeeName { get; set; }
        /// <summary>Tên đăng nhập sẽ dùng (gõ trong tệp, hoặc hệ thống gợi ý khi để trống).</summary>
        public string? UserName { get; set; }
        public bool UserNameSuggested { get; set; }
        public List<string> Groups { get; set; } = [];
        public bool GroupsByPosition { get; set; }
        public bool Valid { get; set; }
        public List<string> ListError { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
        /// <summary>Tên gợi ý khi tên đăng nhập bị trùng.</summary>
        public string? Suggestion { get; set; }
    }

    public class AccountRowErrorModel
    {
        public Guid EmployeeId { get; set; }
        public string? Field { get; set; }
        public string? Message { get; set; }
        /// <summary>Tên gợi ý mới khi tên bị trùng.</summary>
        public string? Suggestion { get; set; }
    }

    /// <summary>UI-6.55 (D-150 c): User/SuggestUserName – theo nhân viên hoặc họ tên, trừ các tên đang giữ ở dòng khác (tạo hàng loạt).</summary>
    public class UserNameSuggestRequest
    {
        public Guid? EmployeeId { get; set; }
        public string? FullName { get; set; }
        public List<string> Exclude { get; set; } = [];
    }

    public class UserNameSuggestModel
    {
        public string? UserName { get; set; }
        /// <summary>Phần gốc (chưa thêm số).</summary>
        public string? Base { get; set; }
    }

    public class UserNameCheckModel
    {
        public string? UserName { get; set; }
        public bool Ok { get; set; }
        public string? Message { get; set; }
        /// <summary>Gợi ý thay thế khi trùng.</summary>
        public string? Suggestion { get; set; }
    }

    /// <summary>UI-6.55 (D-150 d, e, f): nhóm quyền cho bộ chọn theo khối – không có nhóm cũ (LEGACY); nhóm hệ thống (SYSTEM) chỉ khi xin và là quản trị.</summary>
    public class UserGroupOptionModel
    {
        public Guid Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Block { get; set; }
        public string? BlockName { get; set; }
    }

    /// <summary>Kết quả tạo tài khoản: mật khẩu tạm trả 1 lần khi không gửi được qua bot.</summary>
    public class AccountCreatedModel
    {
        public Guid UserId { get; set; }
        public string? UserName { get; set; }
        public List<string> Groups { get; set; } = [];
        /// <summary>Có = IT xem 1 lần trên màn (nhân viên chưa liên kết bot). null = đã gửi qua bot.</summary>
        public string? TemporaryPassword { get; set; }
        public bool SentByBot { get; set; }
        /// <summary>UI-6.55: tạo hàng loạt – nhân viên của dòng.</summary>
        public Guid? EmployeeId { get; set; }
        public string? FullName { get; set; }
    }

    /// <summary>HR-ACC-1.8 (D-82 j): "Việc của tôi" – tài khoản đang đăng nhập đã gắn nhân viên chưa.</summary>
    public class MyEmployeeLinkModel
    {
        public bool Linked { get; set; }
        /// <summary>Chưa gắn nhưng đang dùng tạm cách đoán cũ (tên đăng nhập = mã NV / liên kết bot / SĐT) – vẫn chấm công được, NS cần đối chiếu.</summary>
        public bool Guessed { get; set; }
        public Guid? EmployeeId { get; set; }
        public string? EmployeeCode { get; set; }
        public string? EmployeeName { get; set; }
    }

    /// <summary>Khóa tài khoản theo nghỉ việc (D-82 h) – kết quả cho job / test.</summary>
    public class AccountLockResultModel
    {
        public int LockedUsers { get; set; }
        public int RevokedIdentities { get; set; }
        public int EscalatedRequests { get; set; }
        public int NotifiedRequests { get; set; }
    }
}

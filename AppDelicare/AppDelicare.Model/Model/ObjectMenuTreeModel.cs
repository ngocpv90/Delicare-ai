namespace AppDelicare.Model.Model
{
    /// <summary>T45R: một nút của cây menu chức năng (spec 3.4).</summary>
    public class ObjectMenuTreeModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
        public string? MetaLink { get; set; }
        public Guid? ParentId { get; set; }
        public int? LevelShow { get; set; }
        public int? OrderShow { get; set; }
        public string? IconName { get; set; }
        public bool IsActive { get; set; }
        public List<ObjectMenuTreeModel> Children { get; set; } = [];
        /// <summary>UI-6.53.2: nhóm quyền đang được Xem mục này (UserRole.AllowAccess); với nhóm menu = được xem ít nhất 1 mục trong nhóm.</summary>
        public List<ObjectMenuGroupRef> ViewGroups { get; set; } = [];
    }

    public class ObjectMenuGroupRef
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
    }

    /// <summary>UI-6.53.4: một lần đổi mục menu (AuditChange EntityName = ObjectMenu).</summary>
    public class ObjectMenuHistoryModel
    {
        public Guid Id { get; set; }
        public DateTime At { get; set; }
        public string? UserName { get; set; }
        public string? FullName { get; set; }
        public Guid MenuId { get; set; }
        public string? MenuName { get; set; }
        public string? MetaLink { get; set; }
        /// <summary>Added / Modified.</summary>
        public string? Action { get; set; }
        public List<ObjectMenuHistoryChange> Changes { get; set; } = [];
    }

    public class ObjectMenuHistoryChange
    {
        public string Field { get; set; } = string.Empty;
        public string? Old { get; set; }
        public string? New { get; set; }
    }
}

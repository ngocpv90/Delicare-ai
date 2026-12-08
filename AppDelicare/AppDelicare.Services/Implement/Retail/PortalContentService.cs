using System.Net;
using System.Text.Json.Nodes;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.ViewModels;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement.Retail
{
    /// <summary>
    /// PORTAL-CONTENT-1 (2026-12-08, anh duyệt): nội dung trang khách lẻ – mẫu WarehouseService (Save Insert / Update / Delete trong transaction).
    /// Mỗi phần COMPANY / HERO / HIGHLIGHTS / STEPS / ABOUT / MENU_NOTE / TEXTS có tối đa 1 dòng; POLICY nhiều dòng (Slug không trùng).
    /// ContentJson kiểm + chuẩn hóa ở PortalContentRules. Lịch sử sửa: AuditChange tự động trong DbContext.
    /// </summary>
    public class PortalContentService(IUnitOfWork unitOfWork) : IPortalContentService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;

        public async Task<IResults<PortalContentViewModel>> GetAll()
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var list = await (from c in db.PortalContent.AsNoTracking()
                                  where !c.IsDeleted
                                  join u in db.User.AsNoTracking() on (c.ModifiedBy ?? c.CreatedBy) equals (Guid?)u.Id into users
                                  from u in users.DefaultIfEmpty()
                                  orderby c.SectionKey, c.SortOrder, c.Title
                                  select new PortalContentViewModel
                                  {
                                      Id = c.Id, SectionKey = c.SectionKey, Slug = c.Slug, Title = c.Title, ContentJson = c.ContentJson, SortOrder = c.SortOrder,
                                      Status = c.Status, CreatedDate = c.CreatedDate, ModifiedDate = c.ModifiedDate ?? c.CreatedDate, ModifiedByName = u != null ? u.UserName : null,
                                  }).ToListAsync();
                int i = 0;
                list.ForEach(x => x.STT = ++i);
                return new Results<PortalContentViewModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.Count,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<PortalContentViewModel>> GetById(Guid id)
        {
            try
            {
                var all = await GetAll();
                var row = all.ListData?.FirstOrDefault(x => x.Id == id);
                return row == null ? Result<PortalContentViewModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage)
                    : Result<PortalContentViewModel>.Success(row, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<bool>> Save(PortalContentRequest request, string typeSave)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                string result = typeSave switch
                {
                    ConstantHelper.TypeSave.Insert => await Insert(request, typeSave),
                    ConstantHelper.TypeSave.Update => await Update(request, typeSave),
                    ConstantHelper.TypeSave.Delete => await Delete(request.Id, typeSave),
                    _ => "Loại thao tác lưu dữ liệu không hợp lệ.",
                };
                if (!string.IsNullOrEmpty(result))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(result, false);
                }
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, typeSave == ConstantHelper.TypeSave.Delete ? ConstantHelper.Message.DeleteSuccess : ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Save: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        private async Task<string> Insert(PortalContentRequest request, string typeSave)
        {
            string? error = await Normalize(request, null);
            if (error != null)
            {
                return error;
            }
            var insert = new PortalContent { Id = Guid.NewGuid() };
            Apply(request, insert);
            _unitOfWork.PortalContentRepository.Add(insert);
            await _unitOfWork.PortalContentRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        private async Task<string> Update(PortalContentRequest request, string typeSave)
        {
            var exist = request.Id == null ? null : _unitOfWork.PortalContentRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            string? error = await Normalize(request, exist);
            if (error != null)
            {
                return error;
            }
            Apply(request, exist);
            _unitOfWork.PortalContentRepository.Update(exist);
            await _unitOfWork.PortalContentRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        private async Task<string> Delete(Guid? id, string typeSave)
        {
            var delete = id == null ? null : _unitOfWork.PortalContentRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            _unitOfWork.PortalContentRepository.Update(delete);
            await _unitOfWork.PortalContentRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        private static void Apply(PortalContentRequest r, PortalContent e)
        {
            e.SectionKey = r.SectionKey;
            e.Slug = r.Slug;
            e.Title = r.Title;
            e.ContentJson = r.ContentJson;
            e.SortOrder = r.SortOrder ?? 0;
            e.Status = r.Status;
        }

        /// <summary>Kiểm + chuẩn hóa dữ liệu nhập; trả lỗi hoặc null.</summary>
        private async Task<string?> Normalize(PortalContentRequest r, PortalContent? exist)
        {
            string? section = PortalContentRules.ResolveSection(r.SectionKey);
            if (section == null)
            {
                return PortalContentMessage.SectionInvalid;
            }
            if (exist != null && exist.SectionKey != section)
            {
                return PortalContentMessage.SectionChanged;
            }
            r.SectionKey = section;
            r.Status = string.IsNullOrWhiteSpace(r.Status) ? PortalSections.Active
                : PortalSections.Statuses.FirstOrDefault(s => string.Equals(s, r.Status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (r.Status == null)
            {
                return PortalContentMessage.StatusInvalid;
            }
            r.SortOrder = Math.Max(0, r.SortOrder ?? 0);
            var (error, json) = PortalContentRules.Normalize(section, r.ContentJson);
            if (error != null)
            {
                return error;
            }
            r.ContentJson = json;
            var others = _unitOfWork.DbContext.PortalContent.AsNoTracking().Where(x => !x.IsDeleted && x.SectionKey == section && (exist == null || x.Id != exist.Id));
            if (section != PortalSections.Policy)
            {
                // Phần 1 dòng: tên lấy theo phần, luôn hiển thị (ẩn = xóa để dùng nội dung mặc định).
                r.Title = PortalContentRules.SectionName(section);
                r.Slug = null;
                r.Status = PortalSections.Active;
                return await others.AnyAsync() ? string.Format(PortalContentMessage.SectionExists, r.Title) : null;
            }
            r.Title = PortalContentRules.Clean(r.Title, 255)?.Replace("\n", " ");
            if (r.Title == null)
            {
                return PortalContentMessage.PolicyTitleRequired;
            }
            r.Slug = PortalContentRules.Slug(r.Slug, r.Title);
            if (r.Slug == null)
            {
                return PortalContentMessage.SlugInvalid;
            }
            string slug = r.Slug;
            return await others.AnyAsync(x => x.Slug == slug) ? string.Format(PortalContentMessage.SlugTaken, slug) : null;
        }

        public async Task<IResult<JsonObject>> GetPublic()
        {
            try
            {
                var rows = await _unitOfWork.DbContext.PortalContent.AsNoTracking()
                    .Where(x => !x.IsDeleted)
                    .OrderBy(x => x.SortOrder).ThenBy(x => x.Title)
                    .Select(x => new { x.SectionKey, x.Slug, x.Title, x.ContentJson, x.Status })
                    .ToListAsync();
                var result = new JsonObject();
                foreach (var (section, key) in new[]
                {
                    (PortalSections.Company, "company"), (PortalSections.Hero, "hero"), (PortalSections.Highlights, "highlights"),
                    (PortalSections.Steps, "steps"), (PortalSections.About, "about"), (PortalSections.Texts, "texts"),
                })
                {
                    var row = rows.FirstOrDefault(x => x.SectionKey == section);
                    if (row != null && Parse(row.ContentJson) is { } node)
                    {
                        result[key] = node;
                    }
                }
                var note = rows.FirstOrDefault(x => x.SectionKey == PortalSections.MenuNote);
                if (note != null && Parse(note.ContentJson)?["note"] is JsonValue n)
                {
                    result["menuNote"] = n.GetValue<string>();
                }
                // Đã có ít nhất 1 chính sách lưu trên hệ thống → danh sách chính sách lấy hoàn toàn từ hệ thống (kể cả khi đang ẩn hết).
                var policies = rows.Where(x => x.SectionKey == PortalSections.Policy).ToList();
                if (policies.Count > 0)
                {
                    var list = new JsonArray();
                    foreach (var p in policies.Where(x => x.Status == PortalSections.Active))
                    {
                        if (Parse(p.ContentJson) is JsonObject o)
                        {
                            list.Add(new JsonObject
                            {
                                ["slug"] = p.Slug, ["title"] = p.Title, ["icon"] = o["icon"]?.GetValue<string>() ?? "description",
                                ["sections"] = o["sections"]?.DeepClone(),
                            });
                        }
                    }
                    result["policies"] = list;
                }
                return Result<JsonObject>.Success(result, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetPublic: ", ex.ToString()));
                throw;
            }
        }

        private static JsonNode? Parse(string? json)
        {
            try
            {
                return string.IsNullOrWhiteSpace(json) ? null : JsonNode.Parse(json);
            }
            catch (System.Text.Json.JsonException)
            {
                return null;
            }
        }
    }
}

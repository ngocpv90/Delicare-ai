#nullable enable
using AutoMapper;
using Dapper;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using System.Net;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-4.1 / 4.2 (D-161 j, D-162 d, GAP-SCB-05): chuẩn hao hụt được duyệt theo nguyên liệu × NCC × khâu (sơ chế / giao).
    /// Sinh từ CodeGen (đọc / danh sách), bỏ Thêm / Sửa / Xóa tay: chuẩn chỉ ghi khi lãnh đạo duyệt đề xuất (<see cref="WasteStandardStatus.BusinessType"/>).
    /// Mua hàng xem số liệu đề xuất (<see cref="GetProposal"/>: trung vị + MAD của <c>Waste:StandardDays</c> ngày, đủ <c>Waste:MinSamples</c> phiếu) → gửi đề xuất
    /// (<see cref="Propose"/>) → người có quyền <c>#/wf-inbox?type=dash-waste-std</c> duyệt → <see cref="ApplyAsync"/> đóng chuẩn cũ cùng khóa (EffectiveTo = ngày trước
    /// ngày hiệu lực mới) và ghi dòng mới có ApprovedBy / ApprovedAt.
    /// </summary>
    public class WasteStandardService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper, ICurrentActor currentActor, IClock clock,
        IApprovalRequestService approvalRequestService, IOptions<BusinessRulesOptions> rules) : IWasteStandardService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly WasteRulesOptions _waste = rules.Value.Waste;

        private Data.Connection.DatabaseContext Db => _unitOfWork.DbContext;

        public async Task<IResults<WasteStandardViewModel>> GetAll(WasteStandardSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add("@IngredientId", request.IngredientId);
                dynamicParameters.Add("@SupplierId", request.SupplierId);
                dynamicParameters.Add(ConstantHelper.Page, request.Page);
                dynamicParameters.Add(ConstantHelper.PageSize, request.PageSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = (await _dapperRepository.QueryMultipleUsingStoreProcAsync<WasteStandardViewModel>("uspWasteStandard_GetAll", dynamicParameters)).ToList();
                int i = 0;
                list.ForEach(x =>
                {
                    i++;
                    x.STT = (request.Page - 1) * request.PageSize + i;
                });
                return new Results<WasteStandardViewModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.FirstOrDefault()?.TotalRow ?? 0
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                throw;
            }
        }

        public IResults<WasteStandard> GetAllData()
        {
            try
            {
                var list = _unitOfWork.WasteStandardRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<WasteStandard>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.Count
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAllData: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<WasteStandard>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.WasteStandardRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<WasteStandard>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = null,
                    };
                }
                return new Result<WasteStandard>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    Data = data,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Số liệu đề xuất: mọi khóa có mẫu trong <c>Waste:StandardDays</c> ngày tới hôm qua + chuẩn đang áp dụng + dải; khóa chỉ có chuẩn (không mẫu) cũng hiện.</summary>
        public async Task<IResult<WasteStandardProposalModel>> GetProposal(string? stage, Guid? ingredientId)
        {
            try
            {
                DateTime to = clock.Now.Date, from = to.AddDays(-Math.Max(_waste.StandardDays, 1));
                var samples = (await WasteStats.SamplesAsync(Db, from, to)).Where(s => s.Stage != WasteStandardStatus.Thaw && (stage == null || s.Stage == stage) && (ingredientId == null || s.IngredientId == ingredientId)).ToList();
                var standards = (await WasteStats.StandardsAsync(Db, to, to.AddDays(1))).Where(s => (stage == null || s.StageCode == stage) && (ingredientId == null || s.IngredientId == ingredientId)).ToList();
                var keys = samples.Select(s => (s.IngredientId, s.SupplierId, s.Stage)).Concat(standards.Select(s => (s.IngredientId, s.SupplierId, Stage: s.StageCode ?? WasteStandardStatus.Prep))).Distinct().ToList();
                var pending = await PendingKeysAsync();
                var ingIds = keys.Select(k => k.IngredientId).Distinct().ToList();
                var supIds = keys.Where(k => k.SupplierId != null).Select(k => k.SupplierId!.Value).Distinct().ToList();
                var ingNames = await Db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
                var supNames = await Db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
                int min = Math.Max(_waste.MinSamples, 1);
                var rows = keys.Select(k =>
                {
                    var st = WasteStats.Compute(samples.Where(s => s.IngredientId == k.IngredientId && s.SupplierId == k.SupplierId && s.Stage == k.Stage));
                    var cur = standards.Where(s => s.IngredientId == k.IngredientId && s.SupplierId == k.SupplierId && s.StageCode == k.Stage).OrderByDescending(s => s.EffectiveFrom).FirstOrDefault();
                    var band = WasteStats.Band(cur?.StandardPercent, st, _waste, st.Weighted);
                    return new WasteStandardStatsModel
                    {
                        IngredientId = k.IngredientId, IngredientName = ingNames.GetValueOrDefault(k.IngredientId), SupplierId = k.SupplierId,
                        SupplierName = k.SupplierId is { } sid ? supNames.GetValueOrDefault(sid) : null, StageCode = k.Stage, StageName = WasteStandardStatus.StageName(k.Stage),
                        SampleCount = st.Count, WeightedPercent = R(st.Weighted), MedianPercent = R(st.Median), MadPercent = R(st.Mad),
                        SuggestedPercent = st.Count >= min ? R(st.Median) : null, CurrentPercent = cur?.StandardPercent, CurrentFrom = cur?.EffectiveFrom,
                        BandLow = R(band?.Low), BandHigh = R(band?.High), Eligible = st.Count >= min, Pending = pending.Contains((k.IngredientId, k.SupplierId, k.Stage)),
                    };
                }).OrderBy(r => r.IngredientName).ThenBy(r => r.StageCode == WasteStandardStatus.Delivery).ThenBy(r => r.SupplierId != null).ThenBy(r => r.SupplierName).ToList();
                return Result<WasteStandardProposalModel>.Success(new WasteStandardProposalModel
                {
                    FromDate = from, ToDate = to.AddDays(-1), MinSamples = min, AlertK = _waste.AlertK, ListRow = rows,
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetProposal: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Gửi đề xuất chuẩn (1 yêu cầu duyệt cho nhiều dòng). Kiểm: % trong [0, 100), khâu hợp lệ, nguyên liệu / NCC có thật, không trùng khóa, khóa chưa có đề xuất chờ duyệt, đủ mẫu.</summary>
        public async Task<IResult<string>> Propose(WasteStandardProposeRequest request)
        {
            DateTime today = clock.Now.Date;
            DateTime effective = (request.EffectiveFrom ?? today).Date;
            var lines = request.ListLine ?? [];
            string? error = lines.Count == 0 ? ConstantHelper.Message.WasteStandardNoLines
                : effective < today ? ConstantHelper.Message.WasteStandardPastDate
                : lines.Any(l => l.StandardPercent < 0 || l.StandardPercent >= 100) ? ConstantHelper.Message.WasteStandardPercentRange
                : lines.Any(l => l.StageCode != WasteStandardStatus.Prep && l.StageCode != WasteStandardStatus.Delivery) ? ConstantHelper.Message.WasteStandardStageInvalid
                : lines.GroupBy(l => (l.IngredientId, l.SupplierId, l.StageCode)).Any(g => g.Count() > 1) ? ConstantHelper.Message.WasteStandardDuplicate
                : (request.Note?.Length ?? 0) > 400 ? ConstantHelper.Message.WasteStandardNoteTooLong
                : null;
            if (error != null)
            {
                return Result<string>.Fail(error);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                currentActor.RequireActor();
                var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                var supIds = lines.Where(l => l.SupplierId != null).Select(l => l.SupplierId!.Value).Distinct().ToList();
                if (await Db.Ingredient.CountAsync(i => ingIds.Contains(i.Id) && !i.IsDeleted) != ingIds.Count
                    || await Db.Supplier.CountAsync(s => supIds.Contains(s.Id) && !s.IsDeleted) != supIds.Count)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<string>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var pending = await PendingKeysAsync();
                if (lines.Any(l => pending.Contains((l.IngredientId, l.SupplierId, l.StageCode!))))
                {
                    unitOfWork.RollbackTransaction();
                    return Result<string>.Fail(ConstantHelper.Message.WasteStandardPending);
                }
                DateTime from = today.AddDays(-Math.Max(_waste.StandardDays, 1));
                var samples = await WasteStats.SamplesAsync(Db, from, today);
                var standards = await WasteStats.StandardsAsync(Db, today, today.AddDays(1));
                int min = Math.Max(_waste.MinSamples, 1);
                var proposal = new WasteStandardProposal { EffectiveFrom = effective, Note = request.Note?.Trim(), FromDate = from, ToDate = today.AddDays(-1) };
                foreach (var l in lines)
                {
                    var st = WasteStats.Compute(samples.Where(s => s.IngredientId == l.IngredientId && s.SupplierId == l.SupplierId && s.Stage == l.StageCode));
                    if (st.Count < min)
                    {
                        unitOfWork.RollbackTransaction();
                        return Result<string>.Fail(string.Format(ConstantHelper.Message.WasteStandardFewSamples, min));
                    }
                    proposal.ListLine.Add(new WasteStandardProposalLine
                    {
                        IngredientId = l.IngredientId, SupplierId = l.SupplierId, StageCode = l.StageCode!, StandardPercent = Math.Round(l.StandardPercent, 2),
                        SampleCount = st.Count, MedianPercent = R(st.Median), MadPercent = R(st.Mad),
                        CurrentPercent = standards.Where(s => s.IngredientId == l.IngredientId && s.SupplierId == l.SupplierId && s.StageCode == l.StageCode)
                            .OrderByDescending(s => s.EffectiveFrom).FirstOrDefault()?.StandardPercent,
                    });
                }
                var (approval, approvalError) = await approvalRequestService.CreateAsync(WasteStandardStatus.BusinessType, Guid.NewGuid(), Newtonsoft.Json.JsonConvert.SerializeObject(proposal));
                if (approvalError != null)
                {
                    unitOfWork.RollbackTransaction();
                    return Result<string>.Fail(approvalError);
                }
                unitOfWork.CommitTransaction();
                return Result<string>.Success(approval!.RequestNo ?? string.Empty, string.Format(ConstantHelper.Message.WasteStandardSubmitted, approval.RequestNo));
            }
            catch (BusinessRuleException ex)
            {
                unitOfWork.RollbackTransaction();
                return Result<string>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Propose: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Gọi từ engine duyệt (trong transaction của engine): đóng chuẩn cũ cùng khóa, ghi chuẩn mới.</summary>
        public async Task<string?> ApplyAsync(Guid businessId, Guid actorUserId, string? proposalJson)
        {
            var p = string.IsNullOrWhiteSpace(proposalJson) ? null : Newtonsoft.Json.JsonConvert.DeserializeObject<WasteStandardProposal>(proposalJson);
            if (p == null || p.ListLine.Count == 0)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            DateTime now = clock.Now;
            DateTime effective = p.EffectiveFrom.Date < now.Date ? now.Date : p.EffectiveFrom.Date;
            string requestNo = await Db.ApprovalRequest.AsNoTracking().Where(a => a.BusinessType == WasteStandardStatus.BusinessType && a.BusinessId == businessId)
                .OrderByDescending(a => a.RequestedAt).Select(a => a.RequestNo).FirstOrDefaultAsync() ?? string.Empty;
            foreach (var l in p.ListLine)
            {
                var open = await Db.WasteStandard.Where(s => !s.IsDeleted && s.IngredientId == l.IngredientId && s.SupplierId == l.SupplierId && s.StageCode == l.StageCode
                    && (s.EffectiveTo == null || s.EffectiveTo >= effective)).ToListAsync();
                foreach (var o in open)
                {
                    // Chuẩn bắt đầu cùng / sau ngày hiệu lực mới (chưa dùng ngày nào) → xóa mềm; còn lại đóng ở ngày trước đó.
                    if (o.EffectiveFrom.Date >= effective)
                    {
                        o.IsDeleted = true;
                    }
                    else
                    {
                        o.EffectiveTo = effective.AddDays(-1);
                    }
                    o.ModifiedDate = now;
                    o.ModifiedBy = actorUserId;
                }
                string stats = $"{l.SampleCount} phiếu, trung vị {(l.MedianPercent is { } m ? WasteStats.F(m) : "–")}%, MAD {(l.MadPercent is { } d ? WasteStats.F(d) : "–")}";
                string note = $"{requestNo} · {stats}" + (string.IsNullOrWhiteSpace(p.Note) ? string.Empty : " · " + p.Note);
                Db.WasteStandard.Add(new WasteStandard
                {
                    Id = Guid.NewGuid(), IngredientId = l.IngredientId, SupplierId = l.SupplierId, StageCode = l.StageCode, StandardPercent = l.StandardPercent,
                    EffectiveFrom = effective, ApprovedBy = actorUserId, ApprovedAt = now, Note = note.Length > 500 ? note[..500] : note,
                    CreatedDate = now, CreatedBy = actorUserId, IsDeleted = false,
                });
            }
            await Db.SaveChangesAsync();
            return null;
        }

        /// <summary>Mô tả cho hộp duyệt: "Chuẩn hao hụt 3 dòng từ dd/MM: Cải ngọt – Sơ chế 12% (hiện 15%, 20 phiếu, trung vị 12,3%) …".</summary>
        public async Task<string?> DescribeAsync(Guid businessId)
        {
            var approval = await Db.ApprovalRequest.AsNoTracking().Where(a => !a.IsDeleted && a.BusinessType == WasteStandardStatus.BusinessType && a.BusinessId == businessId)
                .OrderByDescending(a => a.RequestedAt).FirstOrDefaultAsync();
            string? json = approval == null ? null : ApprovalRequestService.UnwrapPayload(approval.PayloadJson).Proposal;
            var p = json == null ? null : Newtonsoft.Json.JsonConvert.DeserializeObject<WasteStandardProposal>(json);
            if (p == null)
            {
                return null;
            }
            var ingIds = p.ListLine.Select(l => l.IngredientId).Distinct().ToList();
            var supIds = p.ListLine.Where(l => l.SupplierId != null).Select(l => l.SupplierId!.Value).Distinct().ToList();
            var ing = await Db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            var sup = await Db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            var parts = p.ListLine.Select(l => $"{ing.GetValueOrDefault(l.IngredientId)}{(l.SupplierId is { } s ? " – " + sup.GetValueOrDefault(s) : string.Empty)} – "
                + $"{WasteStandardStatus.StageName(l.StageCode)} {WasteStats.F(l.StandardPercent)}% ("
                + (l.CurrentPercent is { } c ? $"hiện {WasteStats.F(c)}%, " : "chưa có chuẩn, ")
                + $"{l.SampleCount} phiếu, trung vị {(l.MedianPercent is { } m ? WasteStats.F(m) : "–")}%)");
            return $"Chuẩn hao hụt {p.ListLine.Count} dòng, áp dụng từ {p.EffectiveFrom:dd/MM/yyyy}: " + string.Join("; ", parts)
                + (string.IsNullOrWhiteSpace(p.Note) ? string.Empty : " – " + p.Note);
        }

        /// <summary>Khóa (nguyên liệu, NCC, khâu) đang có đề xuất chờ duyệt.</summary>
        private async Task<HashSet<(Guid, Guid?, string)>> PendingKeysAsync()
        {
            var payloads = await Db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == WasteStandardStatus.BusinessType && a.RequestStatus == ApprovalRequestService.Pending)
                .Select(a => a.PayloadJson).ToListAsync();
            var set = new HashSet<(Guid, Guid?, string)>();
            foreach (var json in payloads)
            {
                string? proposal = ApprovalRequestService.UnwrapPayload(json).Proposal;
                var p = proposal == null ? null : Newtonsoft.Json.JsonConvert.DeserializeObject<WasteStandardProposal>(proposal);
                foreach (var l in p?.ListLine ?? [])
                {
                    set.Add((l.IngredientId, l.SupplierId, l.StageCode));
                }
            }
            return set;
        }

        private static decimal? R(decimal? v) => v == null ? null : Math.Round(v.Value, 2);
    }
}

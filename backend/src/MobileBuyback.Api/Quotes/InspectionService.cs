using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Requests;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Quotes;

public class InspectionOptions
{
    public const string SectionName = "Inspection";
    /// <summary>true (default): a final offer can only be made after the inspection is completed.</summary>
    public bool RequiredBeforeOffer { get; set; } = true;
}

/// <summary>
/// Physical inspection: the pickup agent (or the owner) fills in or corrects the customer's answers, every change is logged
/// (previous answer, who had given it, new answer, who changed it, why), and the price is recalculated from the corrected answers.
/// The customer's original answers and estimate in the QuoteSnapshot are never touched.
/// </summary>
public class InspectionService(AppDbContext db, QuoteService quotes, TimeProvider time, PhotoStorage storage, IOptions<UploadOptions> uploads, SaleCheckService checks)
{
    private record Actor(int Id, string Name, ChangeSource Source);

    private static ApiException Refused(string field, params string[] messages) =>
        new(409, "Action not allowed", "This action is not allowed for the request in its current state.",
            new Dictionary<string, string[]> { [field] = messages });

    private static string Cap(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    private async Task<Actor> ActorAsync(int adminId, CancellationToken ct)
    {
        var a = await db.AdminUsers.AsNoTracking().FirstAsync(x => x.Id == adminId, ct);
        return new Actor(a.Id, a.DisplayName, a.Role == StaffRole.PickupAgent ? ChangeSource.PickupAgent : ChangeSource.Admin);
    }

    private async Task<BuybackRequest> LoadAsync(int id, CancellationToken ct) =>
        await db.BuybackRequests.Include(r => r.QuoteSnapshot).Include(r => r.Answers).Include(r => r.AnswerChanges).Include(r => r.InspectionPhotos)
            .FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw ApiException.NotFound("Request");

    /// <summary>All questions (also hidden ones, so old answers can still be matched) with their options.</summary>
    private Task<List<ConditionQuestion>> QuestionsAsync(CancellationToken ct) =>
        db.ConditionQuestions.AsNoTracking().Include(q => q.Options).OrderBy(q => q.SortOrder).ToListAsync(ct);

    // ---------------- the owner's requirements for an inspection ----------------
    private async Task<InspectionSettings> SettingsRowAsync(CancellationToken ct)
    {
        var s = await db.InspectionSettings.FirstOrDefaultAsync(ct);
        if (s is null) { s = new InspectionSettings(); db.InspectionSettings.Add(s); await db.SaveChangesAsync(ct); }
        return s;
    }

    private static InspectionRequirementsDto ToRequirements(InspectionSettings s) =>
        new(s.RequirePhonePhotos, s.MinPhonePhotos, s.MaxPhonePhotos, s.RequireIdType, s.RequireIdNumber, s.RequireIdPhoto, s.MaxIdPhotos, IdProofRules.ParseTypes(s.IdTypes), s.AgentCanBuy, s.AgentMaxOffer, s.AgentReopenHours);

    /// <summary>When true the agent also sees prices and can make the offer and take the payment at the door.</summary>
    public async Task<bool> AgentCanBuyAsync(CancellationToken ct) => (await SettingsRowAsync(ct)).AgentCanBuy;

    public async Task<InspectionRequirementsDto> GetSettingsAsync(CancellationToken ct) => ToRequirements(await SettingsRowAsync(ct));

    public async Task<InspectionRequirementsDto> SaveSettingsAsync(SaveInspectionSettingsRequest req, CancellationToken ct)
    {
        var errors = IdProofRules.ValidateSettings(req);
        if (errors.Count > 0) throw ApiException.Validation("settings", errors.ToArray());
        var s = await SettingsRowAsync(ct);
        s.RequirePhonePhotos = req.PhonePhotosRequired; s.MinPhonePhotos = req.MinPhonePhotos; s.MaxPhonePhotos = req.MaxPhonePhotos;
        s.RequireIdType = req.IdTypeRequired; s.RequireIdNumber = req.IdNumberRequired; s.RequireIdPhoto = req.IdPhotoRequired; s.MaxIdPhotos = req.MaxIdPhotos;
        s.IdTypes = IdProofRules.JoinTypes(req.IdTypes);
        s.AgentCanBuy = req.AgentCanBuy; s.AgentMaxOffer = req.AgentMaxOffer is > 0 ? req.AgentMaxOffer : null; s.AgentReopenHours = req.AgentReopenHours;
        await db.SaveChangesAsync(ct);
        return ToRequirements(s);
    }

    /// <summary>Any change to the evidence (answers, photos, ID) means the inspection has to be confirmed again.</summary>
    private static void ReopenInspection(BuybackRequest r)
    {
        r.InspectionCompletedAt = null; r.InspectionByAdminId = null; r.InspectionByName = null;
        r.InspectedAmount = null; r.InspectionOutcome = null; r.InspectionAnswersJson = null; r.InspectionRulesJson = null;
    }

    private static List<QuestionDef> Defs(IEnumerable<ConditionQuestion> all) =>
        all.Where(q => q.IsActive).Select(q => new { q, opts = q.Options.Where(o => o.IsActive).ToList() }).Where(x => x.opts.Count > 0)
            .Select(x => new QuestionDef(x.q.Id, x.q.Code, x.q.Text, x.q.SelectionType, x.q.IsRequired, x.opts.Select(o => o.Id).ToList(), x.q.ShowWhenOptionId)).ToList();

    private static List<QuestionDef> Missing(List<QuestionDef> defs, Dictionary<int, IReadOnlyList<int>> current)
    {
        var visible = AnswerValidator.VisibleQuestions(defs, current.Values.SelectMany(v => v));
        return InspectionRules.MissingMandatory(defs.Where(d => visible.Contains(d.Id)).ToList(), current);
    }

    /// <summary>The customer's own answers from the frozen snapshot, matched to today's question/option ids by their codes.</summary>
    private static Dictionary<int, List<int>> CustomerOriginal(BuybackRequest r, IEnumerable<ConditionQuestion> all)
    {
        var map = new Dictionary<int, List<int>>();
        foreach (var a in QuoteSnapshotReader.Read(r.QuoteSnapshot!).Answers)
        {
            var q = all.FirstOrDefault(x => x.Code == a.QuestionCode);
            var o = q?.Options.FirstOrDefault(x => x.Code == a.OptionCode);
            if (q is null || o is null) continue;
            if (!map.TryGetValue(q.Id, out var list)) map[q.Id] = list = new List<int>();
            list.Add(o.Id);
        }
        return map;
    }

    /// <summary>First time only: copy the customer's answers into the editable list. (Safe to repeat: does nothing once started.)</summary>
    private async Task SeedAsync(BuybackRequest r, List<ConditionQuestion> all, CancellationToken ct)
    {
        if (r.InspectionStartedAt is not null) return;
        foreach (var (qid, optionIds) in CustomerOriginal(r, all))
        {
            var q = all.First(x => x.Id == qid);
            foreach (var oid in optionIds)
                r.Answers.Add(new RequestAnswer
                {
                    ConditionQuestionId = qid, ConditionOptionId = oid, QuestionText = q.Text,
                    OptionLabel = q.Options.First(o => o.Id == oid).Label, SetBy = ChangeSource.Customer, SetByName = r.CustomerName,
                });
        }
        r.InspectionStartedAt = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
    }

    private static Dictionary<int, IReadOnlyList<int>> CurrentMap(BuybackRequest r) =>
        r.Answers.GroupBy(a => a.ConditionQuestionId).ToDictionary(g => g.Key, g => (IReadOnlyList<int>)g.Select(a => a.ConditionOptionId).ToList());

    private async Task<InspectionDto> BuildAsync(BuybackRequest r, List<ConditionQuestion> all, bool showPrice, CancellationToken ct)
    {
        var defs = Defs(all);
        var current = CurrentMap(r);
        var original = CustomerOriginal(r, all);
        var questions = all.Where(q => defs.Any(d => d.Id == q.Id)).Select(q =>
        {
            var rows = r.Answers.Where(a => a.ConditionQuestionId == q.Id).ToList();
            return new InspectionQuestionDto(q.Id, q.Text, q.HelpText, q.SelectionType, q.IsRequired,
                q.Options.Where(o => o.IsActive).OrderBy(o => o.SortOrder).Select(o => new InspectionOptionDto(o.Id, o.Label)).ToList(),
                rows.Select(a => a.ConditionOptionId).ToList(), rows.FirstOrDefault()?.SetBy, rows.FirstOrDefault()?.SetByName,
                original.TryGetValue(q.Id, out var orig) ? orig : new List<int>(), q.ShowWhenOptionId);
        }).ToList();

        InspectionPreviewDto? preview = null;
        var confirmed = r.InspectionCompletedAt is not null;
        if (showPrice && confirmed)
        {
            try
            {
                var activeIds = defs.SelectMany(d => d.OptionIds).ToHashSet();
                var ids = r.Answers.Select(a => a.ConditionOptionId).Where(activeIds.Contains).ToList();
                var c = await quotes.ComputeAsync(r.DeviceVariantId, ids, ct);
                preview = new InspectionPreviewDto(c.Result.FinalEstimate, c.Result.Outcome, c.Result.BaseValue, c.Result.TotalDeductions, c.Result.TotalBonuses, r.EstimatedAmount, c.Result.Warnings);
            }
            catch (ApiException) { /* e.g. the phone was switched off since: the screen still works, just without a price preview */ }
        }

        var changes = r.AnswerChanges.Where(_ => confirmed).OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new AnswerChangeDto(c.Id, c.QuestionText, c.PreviousAnswer, c.PreviousSetBy, c.PreviousSetByName, c.NewAnswer, c.ChangedBy, c.ChangedByName, c.Reason, c.CreatedAt)).ToList();

        var req = ToRequirements(await SettingsRowAsync(ct));
        EvidencePhotoDto Map(InspectionPhoto p) => new(p.Id, p.Kind, p.OriginalFileName, p.SizeBytes, p.UploadedBy, p.UploadedByName, p.CreatedAt);
        var phonePhotos = r.InspectionPhotos.Where(p => p.Kind == EvidenceKind.PhonePhoto).OrderBy(p => p.Id).Select(Map).ToList();
        var idPhotos = r.InspectionPhotos.Where(p => p.Kind == EvidenceKind.IdProof).OrderBy(p => p.Id).Select(Map).ToList();
        var evidence = new InspectionEvidenceDto(req, phonePhotos, idPhotos, r.IdType, r.IdNumber, r.IdRecordedByName, r.IdRecordedAt);

        var todo = Missing(defs, current).Select(q => "Answer: " + q.Text).ToList();
        todo.AddRange(IdProofRules.MissingEvidence(SaleCheckService.PhoneOnly(req), phonePhotos.Count, idPhotos.Count, r.IdType, r.IdNumber));
        return new InspectionDto(r.Id, r.Reference, r.Status, InspectionRules.StatusAllows(r.Status), questions,
            todo, r.InspectionCompletedAt, r.InspectionByName, changes, preview, evidence, r.Status == RequestStatus.Accepted);
    }

    public async Task<InspectionDto> GetAsync(int requestId, bool showPrice, CancellationToken ct)
    {
        var r = await LoadAsync(requestId, ct);
        var all = await QuestionsAsync(ct);
        all = all.Where(q => AnswerValidator.AppliesToModel(q.ModelKeywords, r.QuoteSnapshot!.ModelName)).ToList();
        await SeedAsync(r, all, ct);          // idempotent: copies the customer's answers the first time the inspection is opened
        return await BuildAsync(r, all, showPrice, ct);
    }

    public async Task<InspectionDto> SaveAsync(int requestId, int adminId, SaveInspectionRequest req, bool showPrice, CancellationToken ct)
    {
        var actor = await ActorAsync(adminId, ct);
        var r = await LoadAsync(requestId, ct);
        var all = await QuestionsAsync(ct);
        all = all.Where(q => AnswerValidator.AppliesToModel(q.ModelKeywords, r.QuoteSnapshot!.ModelName)).ToList();
        await SeedAsync(r, all, ct);
        if (!InspectionRules.StatusAllows(r.Status))
            throw Refused("status", $"Answers cannot be changed while the request is {r.Status}. Move it back to Under review first if the offer must be revised.");

        var defs = Defs(all);
        var proposed = new Dictionary<int, IReadOnlyList<int>>();
        foreach (var a in req.Answers) proposed[a.QuestionId] = a.OptionIds.Distinct().ToList();
        var problems = InspectionRules.ValidateProposed(defs, proposed);
        if (problems.Count > 0) throw ApiException.Validation("answers", problems.ToArray());

        var changed = InspectionRules.ChangedQuestions(CurrentMap(r), proposed);
        var reason = string.IsNullOrWhiteSpace(req.Reason) ? null : req.Reason.Trim();
        var touchesCustomer = changed.Any(q => r.Answers.Any(a => a.ConditionQuestionId == q && a.SetBy == ChangeSource.Customer));
        var reasonProblems = InspectionRules.ValidateReason(touchesCustomer, reason);
        if (reasonProblems.Count > 0) throw ApiException.Validation("reason", reasonProblems.ToArray());
        if (changed.Count == 0) return await BuildAsync(r, all, showPrice, ct);

        var lines = new List<string>();
        foreach (var qid in changed)
        {
            var q = all.First(x => x.Id == qid);
            var newIds = proposed[qid];
            var old = r.Answers.Where(a => a.ConditionQuestionId == qid).ToList();
            var prevText = old.Count == 0 ? "Not answered" : string.Join(", ", old.Select(a => a.OptionLabel));
            var newOptions = q.Options.Where(o => newIds.Contains(o.Id)).ToList();
            var newText = newOptions.Count == 0 ? "Not answered" : string.Join(", ", newOptions.Select(o => o.Label));

            r.AnswerChanges.Add(new AnswerChangeLog
            {
                ConditionQuestionId = qid, QuestionText = q.Text, PreviousAnswer = prevText,
                PreviousSetBy = old.FirstOrDefault()?.SetBy, PreviousSetByName = old.FirstOrDefault()?.SetByName,
                NewAnswer = newText, ChangedBy = actor.Source, ChangedByAdminId = actor.Id, ChangedByName = actor.Name, Reason = reason,
            });
            // Keep rows for options that stay (they keep their original "set by"), remove dropped ones, add new ones.
            foreach (var a in old.Where(a => !newIds.Contains(a.ConditionOptionId))) { r.Answers.Remove(a); db.RequestAnswers.Remove(a); }
            foreach (var o in newOptions.Where(o => old.All(a => a.ConditionOptionId != o.Id)))
                r.Answers.Add(new RequestAnswer { ConditionQuestionId = qid, ConditionOptionId = o.Id, QuestionText = q.Text, OptionLabel = o.Label,
                    SetBy = actor.Source, SetByAdminId = actor.Id, SetByName = actor.Name });
            lines.Add($"{q.Text}: {prevText} → {newText}");
        }

        var visibleNow = AnswerValidator.VisibleQuestions(defs, r.Answers.Select(a => a.ConditionOptionId));
        foreach (var a in r.Answers.Where(a => defs.Any(d => d.Id == a.ConditionQuestionId) && !visibleNow.Contains(a.ConditionQuestionId)).ToList())
        {
            r.Answers.Remove(a); db.RequestAnswers.Remove(a);
            lines.Add($"{a.QuestionText}: removed (no longer asked)");
        }

        // Any change means the inspection must be confirmed again.
        r.InspectionCompletedAt = null; r.InspectionByAdminId = null; r.InspectionByName = null;
        r.InspectedAmount = null; r.InspectionOutcome = null; r.InspectionAnswersJson = null; r.InspectionRulesJson = null;
        r.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = actor.Id,
            Note = Cap($"Inspection answers changed by {actor.Name} ({actor.Source}): {string.Join("; ", lines)}" + (reason is null ? "" : $". Reason: {reason}"), 1000),
        });
        await db.SaveChangesAsync(ct);
        return await BuildAsync(r, all, showPrice, ct);
    }

    public async Task<InspectionDto> CompleteAsync(int requestId, int adminId, bool showPrice, CancellationToken ct)
    {
        var actor = await ActorAsync(adminId, ct);
        var r = await LoadAsync(requestId, ct);
        var all = await QuestionsAsync(ct);
        all = all.Where(q => AnswerValidator.AppliesToModel(q.ModelKeywords, r.QuoteSnapshot!.ModelName)).ToList();
        await SeedAsync(r, all, ct);
        if (!InspectionRules.StatusAllows(r.Status))
            throw Refused("status", $"The inspection cannot be completed while the request is {r.Status}.");

        var defs = Defs(all);
        var req = ToRequirements(await SettingsRowAsync(ct));
        if (actor.Source == ChangeSource.PickupAgent) await checks.EnsureArrivalAsync(r.Id, actor.Id, ct);
        var todo = Missing(defs, CurrentMap(r)).Select(q => "Answer: " + q.Text).ToList();
        todo.AddRange(IdProofRules.MissingEvidence(SaleCheckService.PhoneOnly(req), r.InspectionPhotos.Count(p => p.Kind == EvidenceKind.PhonePhoto),
            r.InspectionPhotos.Count(p => p.Kind == EvidenceKind.IdProof), r.IdType, r.IdNumber));
        if (todo.Count > 0) throw Refused("inspection", "Still to do: " + string.Join("; ", todo));

        var activeIds = defs.SelectMany(d => d.OptionIds).ToHashSet();
        var c = await quotes.ComputeAsync(r.DeviceVariantId, r.Answers.Select(a => a.ConditionOptionId).Where(activeIds.Contains).ToList(), ct);
        var snap = QuoteSnapshotBuilder.Build(c.Brand, c.Model, c.RamGb, c.StorageGb, c.Request, c.Result);

        var now = time.GetUtcNow().UtcDateTime;
        r.FirstInspectedAt ??= now;
        r.InspectionCompletedAt = now; r.InspectionByAdminId = actor.Id; r.InspectionByName = actor.Name;
        r.InspectedAmount = c.Result.FinalEstimate; r.InspectionOutcome = c.Result.Outcome;
        r.InspectionAnswersJson = snap.AnswersJson; r.InspectionRulesJson = snap.AppliedRulesJson;

        var from = r.Status;
        if (r.Status == RequestStatus.New) r.Status = RequestStatus.UnderReview;   // inspection has started, so the request is under review
        var value = c.Result.FinalEstimate is { } v ? "Rs " + v.ToString("0.##", CultureInfo.InvariantCulture) : "no price (" + c.Result.Outcome + ")";
        r.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = from, ToStatus = r.Status, ChangedByAdminId = actor.Id,
            Note = $"Inspection completed by {actor.Name} ({actor.Source}). Value from inspected answers: {value} (online estimate was Rs {r.EstimatedAmount.ToString("0.##", CultureInfo.InvariantCulture)})",
        });
        await db.SaveChangesAsync(ct);
        return await BuildAsync(r, all, showPrice, ct);
    }

    // ---------------- photos of the phone and of the seller's ID ----------------
    private static void EnsureCanChange(BuybackRequest r, EvidenceKind kind)
    {
        if (kind == EvidenceKind.PhonePhoto && !InspectionRules.StatusAllows(r.Status))
            throw Refused("status", $"Photos of the phone cannot be changed while the request is {r.Status}.");
        if (kind == EvidenceKind.IdProof && r.Status != RequestStatus.Accepted)
            throw Refused("status", "ID proof is taken only after the customer has accepted the final price.");
    }

    private static string Label(EvidenceKind k) => k == EvidenceKind.PhonePhoto ? "Phone photo" : "ID proof photo";

    public async Task<InspectionDto> AddPhotoAsync(int requestId, int adminId, EvidenceKind kind, IFormFile file, bool showPrice, CancellationToken ct)
    {
        var actor = await ActorAsync(adminId, ct);
        var r = await LoadAsync(requestId, ct);
        var all = await QuestionsAsync(ct);
        all = all.Where(q => AnswerValidator.AppliesToModel(q.ModelKeywords, r.QuoteSnapshot!.ModelName)).ToList();
        await SeedAsync(r, all, ct);
        EnsureCanChange(r, kind);

        var settings = await SettingsRowAsync(ct);
        var max = kind == EvidenceKind.PhonePhoto ? settings.MaxPhonePhotos : settings.MaxIdPhotos;
        if (r.InspectionPhotos.Count(p => p.Kind == kind) >= max)
            throw ApiException.Validation("file", $"You can add at most {max} {(kind == EvidenceKind.PhonePhoto ? "photos of the phone" : "photos of the ID")}. Delete one first.");

        var header = new byte[12];
        await using (var stream = file.OpenReadStream()) { var n = await stream.ReadAsync(header.AsMemory(0, header.Length), ct); header = header[..n]; }
        var errors = PhotoValidator.Validate(new[] { new PhotoCheck(file.FileName, file.ContentType, file.Length, header) }, 1, uploads.Value.MaxFileSizeBytes);
        if (errors.Count > 0) throw ApiException.Validation("file", errors.ToArray());

        var stored = await storage.SaveAsync(file, ct);
        r.InspectionPhotos.Add(new InspectionPhoto
        {
            Kind = kind, StoredFileName = stored.StoredFileName, OriginalFileName = Cap(stored.OriginalFileName, 260), ContentType = stored.ContentType, SizeBytes = stored.SizeBytes,
            UploadedBy = actor.Source, UploadedByAdminId = actor.Id, UploadedByName = actor.Name,
        });
        // Adding a photo only adds evidence, so a completed inspection stays completed.
        r.StatusHistory.Add(new RequestStatusHistory { FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = actor.Id, Note = $"{Label(kind)} added by {actor.Name} ({actor.Source})" });
        try { await db.SaveChangesAsync(ct); }
        catch { storage.DeleteQuietly(new[] { stored }); throw; }       // never leave an orphan file behind
        return await BuildAsync(r, all, showPrice, ct);
    }

    public async Task<InspectionDto> DeletePhotoAsync(int requestId, int adminId, int photoId, bool showPrice, CancellationToken ct)
    {
        var actor = await ActorAsync(adminId, ct);
        var r = await LoadAsync(requestId, ct);
        var all = await QuestionsAsync(ct);
        all = all.Where(q => AnswerValidator.AppliesToModel(q.ModelKeywords, r.QuoteSnapshot!.ModelName)).ToList();
        var photo = r.InspectionPhotos.FirstOrDefault(p => p.Id == photoId) ?? throw ApiException.NotFound("Photo");
        EnsureCanChange(r, photo.Kind);

        r.InspectionPhotos.Remove(photo); db.InspectionPhotos.Remove(photo);
        if (photo.Kind == EvidenceKind.PhonePhoto) ReopenInspection(r);
        r.StatusHistory.Add(new RequestStatusHistory { FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = actor.Id, Note = $"{Label(photo.Kind)} removed by {actor.Name} ({actor.Source})" });
        await db.SaveChangesAsync(ct);
        storage.DeleteQuietly(new[] { new StoredPhoto(photo.StoredFileName, photo.OriginalFileName, photo.ContentType, photo.SizeBytes) });
        return await BuildAsync(r, all, showPrice, ct);
    }

    /// <summary>The ID type and number of the seller. The number is validated for its type and Aadhaar numbers are stored as the last 4 digits only.</summary>
    public async Task<InspectionDto> SaveIdentityAsync(int requestId, int adminId, SaveIdentityRequest req, bool showPrice, CancellationToken ct)
    {
        var actor = await ActorAsync(adminId, ct);
        var r = await LoadAsync(requestId, ct);
        var all = await QuestionsAsync(ct);
        all = all.Where(q => AnswerValidator.AppliesToModel(q.ModelKeywords, r.QuoteSnapshot!.ModelName)).ToList();
        await SeedAsync(r, all, ct);
        EnsureCanChange(r, EvidenceKind.IdProof);

        var allowed = IdProofRules.ParseTypes((await SettingsRowAsync(ct)).IdTypes);
        var errors = IdProofRules.ValidateIdentity(req.IdType, req.IdNumber, allowed);
        if (errors.Count > 0) throw ApiException.Validation("identity", errors.ToArray());

        var type = (req.IdType ?? "").Trim(); var number = (req.IdNumber ?? "").Trim();
        if (type.Length == 0) { r.IdType = null; r.IdNumber = null; r.IdRecordedByAdminId = null; r.IdRecordedByName = null; r.IdRecordedAt = null; }
        else
        {
            r.IdType = allowed.First(t => t.Equals(type, StringComparison.OrdinalIgnoreCase));
            r.IdNumber = number.Length == 0 ? null : IdProofRules.Store(r.IdType, number);
            r.IdRecordedByAdminId = actor.Id; r.IdRecordedByName = actor.Name; r.IdRecordedAt = time.GetUtcNow().UtcDateTime;
        }
        // the history never contains the ID number itself
        r.StatusHistory.Add(new RequestStatusHistory { FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = actor.Id,
            Note = r.IdType is null ? $"ID details cleared by {actor.Name} ({actor.Source})" : $"ID details recorded by {actor.Name} ({actor.Source}): type {r.IdType}" });
        await db.SaveChangesAsync(ct);
        return await BuildAsync(r, all, showPrice, ct);
    }

    /// <summary>The file of one inspection photo (private: callers must already have checked who may see this request).</summary>
    public async Task<(string Path, string ContentType)> OpenPhotoAsync(int requestId, int photoId, CancellationToken ct)
    {
        var p = await db.InspectionPhotos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == photoId && x.BuybackRequestId == requestId, ct) ?? throw ApiException.NotFound("Photo");
        if (!storage.TryResolve(p.StoredFileName, out var path)) throw ApiException.NotFound("Photo file");
        return (path, p.ContentType);
    }
}

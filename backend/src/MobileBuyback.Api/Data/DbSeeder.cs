using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Auth;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Data;

/// <summary>
/// Idempotent startup seeding. Safe to run on every start: it only inserts what is missing.
/// ALL PRICES AND PERCENTAGES HERE ARE ILLUSTRATIVE SAMPLES, NOT REAL MARKET PRICES.
/// The store owner must review and replace them in the admin dashboard before going live.
/// </summary>
public static class DbSeeder
{
    private record Opt(string Code, string Label, RuleKind? Kind = null, ValueKind Vk = ValueKind.Percentage,
        decimal Value = 0, string? Group = null, string? Message = null, string? Requires = null);

    public static async Task SeedAsync(AppDbContext db, AdminPasswordHasher hasher, IConfiguration cfg, ILogger logger, CancellationToken ct = default)
    {
        await SeedAdminAsync(db, hasher, cfg, logger, ct);
        if (!await db.PricingSettings.AnyAsync(ct)) db.PricingSettings.Add(new PricingSettings());
        if (!await db.PickupSettings.AnyAsync(ct)) db.PickupSettings.Add(new PickupSettings());
        if (!await db.ConditionQuestions.AnyAsync(ct)) await SeedQuestionsAndRulesAsync(db, ct);
        await EnsureModelQuestionsAsync(db, ct);
        if (cfg.GetValue<bool>("Seed:SampleCatalogue") && !await db.Brands.AnyAsync(ct)) SeedSampleCatalogue(db);
        if (cfg.GetValue<bool>("Seed:SampleCatalogue") && !await db.ServiceablePincodes.AnyAsync(ct))
        {
            // ILLUSTRATIVE sample service area. The store owner replaces this list in the admin dashboard.
            db.ServiceablePincodes.AddRange(new ServiceablePincode { Pincode = "244901", Area = "Rampur (sample)" },
                new ServiceablePincode { Pincode = "110001", Area = "New Delhi (sample)" }, new ServiceablePincode { Pincode = "226001", Area = "Lucknow (sample)" });
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedAdminAsync(AppDbContext db, AdminPasswordHasher hasher, IConfiguration cfg, ILogger logger, CancellationToken ct)
    {
        if (await db.AdminUsers.AnyAsync(ct)) return;
        var email = cfg["AdminSeed:Email"];
        var password = cfg["AdminSeed:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No admin user exists and AdminSeed:Email / AdminSeed:Password are not set. Nobody can log in to /admin.");
            return;
        }
        if (password.Length < 10) throw new InvalidOperationException("AdminSeed:Password must be at least 10 characters.");
        var admin = new AdminUser { Email = email.Trim(), NormalizedEmail = email.Trim().ToLowerInvariant(), DisplayName = "Store Owner" };
        admin.PasswordHash = hasher.Hash(admin, password);
        db.AdminUsers.Add(admin);
        logger.LogInformation("Created initial admin user {Email}. Change the password after first login.", admin.Email);
    }

    /// <summary>Added switched off, with no price rules: the owner sets prices and turns them on.</summary>
    private static async Task EnsureModelQuestionsAsync(AppDbContext db, CancellationToken ct)
    {
        if (!await db.ConditionQuestions.AnyAsync(ct)) return;
        var wanted = new[]
        {
            (Code: "fold_inner_screen", Text: "What is the condition of the inner (folding) screen?", Models: "Fold, Flip",
                Options: new[] { "No marks or defects", "Visible crease or light scratches", "Lines, spots or dead pixels", "Cracked or not working" }),
            (Code: "s_pen", Text: "What is the condition of the S Pen?", Models: "Ultra, Note",
                Options: new[] { "Present and working", "Present but not working", "Missing" }),
        };
        var order = await db.ConditionQuestions.MaxAsync(q => q.SortOrder, ct);
        foreach (var w in wanted)
        {
            if (await db.ConditionQuestions.AnyAsync(q => q.Code == w.Code, ct)) continue;
            var q = new ConditionQuestion { Code = w.Code, Text = w.Text, Category = QuestionCategory.Other, SelectionType = SelectionType.Single,
                IsRequired = false, IsActive = false, SortOrder = ++order, ModelKeywords = w.Models };
            for (var n = 0; n < w.Options.Length; n++) q.Options.Add(new ConditionOption { Code = "o" + (n + 1), Label = w.Options[n], SortOrder = n + 1 });
            db.ConditionQuestions.Add(q);
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedQuestionsAndRulesAsync(AppDbContext db, CancellationToken ct)
    {
        var P = ValueKind.Percentage; var F = ValueKind.Fixed;
        var qs = new List<(string Code, string Text, string? Help, QuestionCategory Cat, SelectionType Sel, bool Req, Opt[] Opts)>
        {
            ("screen", "What is the condition of the screen?", "Look at the screen with the display on.", QuestionCategory.Screen, SelectionType.Multiple, true, new[]
            {
                new Opt("excellent", "Excellent - no scratches"),
                new Opt("minor_scratches", "Minor scratches", RuleKind.Deduction, P, 3),
                new Opt("deep_scratches", "Deep scratches", RuleKind.Deduction, P, 8),
                new Opt("cracked_working", "Cracked glass, display works", RuleKind.Deduction, P, 20, "display"),
                new Opt("lines_spots", "Display lines or spots", RuleKind.Deduction, P, 25, "display"),
                new Opt("touch_issue", "Touch not working properly", RuleKind.Deduction, P, 25, "display"),
                new Opt("not_working", "Display not working", RuleKind.Deduction, P, 40, "display"),
            }),
            ("body", "What is the condition of the body and frame?", null, QuestionCategory.Body, SelectionType.Multiple, true, new[]
            {
                new Opt("excellent", "Excellent"),
                new Opt("minor_scratches", "Minor scratches", RuleKind.Deduction, P, 2),
                new Opt("visible_scratches", "Visible scratches", RuleKind.Deduction, P, 4),
                new Opt("minor_dents", "Minor dents", RuleKind.Deduction, P, 5),
                new Opt("major_dents", "Major dents", RuleKind.Deduction, P, 10),
                new Opt("bent_frame", "Bent frame", RuleKind.Deduction, P, 25),
            }),
            ("battery", "How is the battery?", "If unsure, choose 'I don't know'. Battery health percentage is not required.", QuestionCategory.Battery, SelectionType.Single, true, new[]
            {
                new Opt("good", "Good - lasts a full day"),
                new Opt("moderate", "Moderate degradation", RuleKind.Deduction, P, 5),
                new Opt("poor", "Poor backup", RuleKind.Deduction, P, 10),
                new Opt("swollen", "Swollen battery", RuleKind.ManualReview, Message: "A swollen battery is a safety risk. The store must inspect the phone before quoting."),
                new Opt("unknown", "I don't know", RuleKind.Deduction, P, 3),
            }),
            ("functional_issues", "Which of these do NOT work properly?", "Select all that apply. Leave empty if everything works.", QuestionCategory.Functionality, SelectionType.Multiple, false, new[]
            {
                new Opt("power_boot", "Phone does not power on / boot", RuleKind.ManualReview, Message: "A phone that does not power on needs store inspection."),
                new Opt("touchscreen", "Touchscreen", RuleKind.Deduction, P, 25, "display"),
                new Opt("front_camera", "Front camera", RuleKind.Deduction, P, 3),
                new Opt("rear_camera", "Rear camera", RuleKind.Deduction, P, 5),
                new Opt("speaker", "Speaker", RuleKind.Deduction, P, 2),
                new Opt("microphone", "Microphone", RuleKind.Deduction, P, 2),
                new Opt("charging_port", "Charging port", RuleKind.Deduction, P, 4),
                new Opt("wifi", "Wi-Fi", RuleKind.Deduction, P, 3),
                new Opt("bluetooth", "Bluetooth", RuleKind.Deduction, P, 2),
                new Opt("sim_network", "SIM / mobile network", RuleKind.Deduction, P, 6),
                new Opt("biometric", "Fingerprint / Face ID", RuleKind.Deduction, P, 4),
                new Opt("buttons", "Physical buttons", RuleKind.Deduction, P, 2),
            }),
            ("repair_history", "Has the phone been repaired?", null, QuestionCategory.Repair, SelectionType.Single, true, new[]
            {
                new Opt("never", "Never repaired"),
                new Opt("authorized", "Repaired at an authorised service centre", RuleKind.Deduction, P, 1),
                new Opt("third_party", "Repaired at a local / third-party shop", RuleKind.Deduction, P, 5),
            }),
            ("display_part", "Is the display original?", null, QuestionCategory.Repair, SelectionType.Single, true, new[]
            {
                new Opt("original", "Original"),
                new Opt("replaced", "Replaced", RuleKind.Deduction, P, 6),
            }),
            ("battery_part", "Is the battery original?", null, QuestionCategory.Repair, SelectionType.Single, true, new[]
            {
                new Opt("original", "Original"),
                new Opt("replaced", "Replaced", RuleKind.Deduction, P, 2),
            }),
            ("water_damage", "Has the phone had water or liquid damage?", null, QuestionCategory.WaterDamage, SelectionType.Single, true, new[]
            {
                new Opt("none", "No"),
                new Opt("minor", "Minor exposure, works normally", RuleKind.ManualReview, Message: "Possible water exposure must be checked in person."),
                new Opt("severe", "Yes, severe damage", RuleKind.Ineligible, Message: "The store cannot buy phones with severe water damage."),
            }),
            ("warranty_status", "What is the warranty status?", null, QuestionCategory.Warranty, SelectionType.Single, true, new[]
            {
                new Opt("none", "No warranty / expired"),
                new Opt("active", "Under manufacturer warranty", RuleKind.Bonus, F, 500, Requires: "warranty_proof.available"),
            }),
            ("warranty_proof", "Do you have proof of warranty (invoice or warranty card)?", null, QuestionCategory.Warranty, SelectionType.Single, true, new[]
            {
                new Opt("available", "Yes"),
                new Opt("not_available", "No"),
            }),
            ("accessories", "Which accessories do you have?", "Select all that you will bring.", QuestionCategory.Accessories, SelectionType.Multiple, false, new[]
            {
                new Opt("original_box", "Original box", RuleKind.Bonus, F, 300),
                new Opt("original_charger", "Original charger", RuleKind.Bonus, F, 200),
            }),
            ("eligibility", "Do any of these apply to the phone?", "The store needs to be sure it can legally buy the phone.", QuestionCategory.Eligibility, SelectionType.Multiple, false, new[]
            {
                new Opt("icloud_lock", "iCloud / Activation Lock is on", RuleKind.Ineligible, Message: "The store cannot buy a phone with an active iCloud lock. Remove the lock and try again."),
                new Opt("frp_lock", "Google account (FRP) lock is on", RuleKind.Ineligible, Message: "The store cannot buy a phone with an active Google lock. Remove the account and try again."),
                new Opt("mdm_lock", "Company / MDM managed phone", RuleKind.Ineligible, Message: "Company-managed phones cannot be bought."),
                new Opt("ownership_unclear", "I am not the original owner / no bill", RuleKind.ManualReview, Message: "The store must verify ownership before making an offer."),
                new Opt("imei_mismatch", "IMEI on phone and box do not match", RuleKind.ManualReview, Message: "An IMEI mismatch must be checked in person."),
                new Opt("suspected_stolen", "Phone may be lost or stolen", RuleKind.Ineligible, Message: "The store cannot buy a phone that may be lost or stolen."),
            }),
        };

        int qOrder = 1;
        foreach (var q in qs)
        {
            var question = new ConditionQuestion { Code = q.Code, Text = q.Text, HelpText = q.Help, Category = q.Cat, SelectionType = q.Sel, IsRequired = q.Req, SortOrder = qOrder++ };
            int oOrder = 1;
            foreach (var o in q.Opts) question.Options.Add(new ConditionOption { Code = o.Code, Label = o.Label, SortOrder = oOrder++ });
            db.ConditionQuestions.Add(question);
        }
        await db.SaveChangesAsync(ct);

        var optionIds = await db.ConditionOptions.Include(o => o.Question)
            .ToDictionaryAsync(o => $"{o.Question!.Code}.{o.Code}", o => o.Id, ct);
        var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var q in qs)
            foreach (var o in q.Opts.Where(x => x.Kind is not null))
            {
                db.PricingRules.Add(new PricingRule
                {
                    ConditionOptionId = optionIds[$"{q.Code}.{o.Code}"],
                    Name = $"{q.Text.TrimEnd('?')} - {o.Label}",
                    Kind = o.Kind!.Value,
                    ValueKind = o.Vk,
                    Value = o.Value,
                    OverlapGroup = o.Group,
                    CustomerMessage = o.Message,
                    RequiresConditionOptionId = o.Requires is null ? null : optionIds[o.Requires],
                    EffectiveFrom = from,
                    IsActive = true
                });
            }
    }

    private static void SeedSampleCatalogue(AppDbContext db)
    {
        // ILLUSTRATIVE SAMPLE DATA ONLY - not real market or shop prices.
        var now = DateTime.UtcNow;
        Brand MakeBrand(string name, int order) => new() { Name = name, Slug = Slugify(name), SortOrder = order };
        DeviceModel MakeModel(string name, int year, params (int ram, int storage, decimal value)[] variants)
        {
            var m = new DeviceModel { Name = name, Slug = Slugify(name), ReleaseYear = year, Description = "Sample device (illustrative data)" };
            foreach (var v in variants) m.Variants.Add(new DeviceVariant { RamGb = v.ram, StorageGb = v.storage, BaseBuybackValue = v.value, BaseValueUpdatedAt = now });
            return m;
        }
        var apple = MakeBrand("Apple", 1); var samsung = MakeBrand("Samsung", 2); var xiaomi = MakeBrand("Xiaomi", 3);
        apple.Models.Add(MakeModel("iPhone 13", 2021, (4, 128, 30000m), (4, 256, 34000m)));
        samsung.Models.Add(MakeModel("Galaxy S23", 2023, (8, 128, 28000m), (8, 256, 31000m)));
        xiaomi.Models.Add(MakeModel("Redmi Note 12", 2023, (6, 128, 9000m), (8, 256, 11000m)));
        db.Brands.AddRange(apple, samsung, xiaomi);
    }

    public static string Slugify(string text) => MobileBuyback.Api.Common.Slug.Make(text);
}

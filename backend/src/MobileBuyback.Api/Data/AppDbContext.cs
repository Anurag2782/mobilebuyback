using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<DeviceModel> DeviceModels => Set<DeviceModel>();
    public DbSet<DeviceVariant> DeviceVariants => Set<DeviceVariant>();
    public DbSet<ConditionQuestion> ConditionQuestions => Set<ConditionQuestion>();
    public DbSet<ConditionOption> ConditionOptions => Set<ConditionOption>();
    public DbSet<PricingRule> PricingRules => Set<PricingRule>();
    public DbSet<PricingSettings> PricingSettings => Set<PricingSettings>();
    public DbSet<PricingRuleAudit> PricingRuleAudits => Set<PricingRuleAudit>();
    public DbSet<BuybackRequest> BuybackRequests => Set<BuybackRequest>();
    public DbSet<QuoteSnapshot> QuoteSnapshots => Set<QuoteSnapshot>();
    public DbSet<RequestPhoto> RequestPhotos => Set<RequestPhoto>();
    public DbSet<RequestStatusHistory> RequestStatusHistory => Set<RequestStatusHistory>();
    public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();
    public DbSet<ServiceablePincode> ServiceablePincodes => Set<ServiceablePincode>();
    public DbSet<PickupSettings> PickupSettings => Set<PickupSettings>();
    public DbSet<PickupBooking> PickupBookings => Set<PickupBooking>();

    protected override void ConfigureConventions(ModelConfigurationBuilder cb)
    {
        // All money/percentage values: up to 9,999,999,999.99 with 2 decimals.
        cb.Properties<decimal>().HavePrecision(12, 2);
        // Enums are stored as readable text, e.g. "UnderReview".
        cb.Properties<RequestStatus>().HaveConversion<string>().HaveMaxLength(30);
        cb.Properties<QuestionCategory>().HaveConversion<string>().HaveMaxLength(30);
        cb.Properties<SelectionType>().HaveConversion<string>().HaveMaxLength(30);
        cb.Properties<RuleKind>().HaveConversion<string>().HaveMaxLength(30);
        cb.Properties<ValueKind>().HaveConversion<string>().HaveMaxLength(30);
        cb.Properties<QuoteOutcome>().HaveConversion<string>().HaveMaxLength(30);
        cb.Properties<PaymentMethod>().HaveConversion<string>().HaveMaxLength(30);
        cb.Properties<PickupStatus>().HaveConversion<string>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AdminUser>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(200).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
        });

        b.Entity<Brand>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(120).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasIndex(x => x.Slug).IsUnique();
        });

        b.Entity<DeviceModel>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.HasOne(x => x.Brand).WithMany(x => x.Models).HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.BrandId, x.Slug }).IsUnique();
            e.HasIndex(x => new { x.BrandId, x.IsActive });
        });

        b.Entity<DeviceVariant>(e =>
        {
            e.HasOne(x => x.DeviceModel).WithMany(x => x.Variants).HasForeignKey(x => x.DeviceModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.DeviceModelId, x.RamGb, x.StorageGb }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("ck_variant_base_value_nonneg", "\"BaseBuybackValue\" >= 0"));
        });

        b.Entity<ConditionQuestion>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Text).HasMaxLength(300).IsRequired();
            e.Property(x => x.HelpText).HasMaxLength(500);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.SortOrder });
        });

        b.Entity<ConditionOption>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Label).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasOne(x => x.Question).WithMany(x => x.Options).HasForeignKey(x => x.ConditionQuestionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ConditionQuestionId, x.Code }).IsUnique();
        });

        b.Entity<PricingRule>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.OverlapGroup).HasMaxLength(50);
            e.Property(x => x.CustomerMessage).HasMaxLength(500);
            e.HasOne(x => x.ConditionOption).WithMany().HasForeignKey(x => x.ConditionOptionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DeviceModel).WithMany().HasForeignKey(x => x.DeviceModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RequiresConditionOption).WithMany().HasForeignKey(x => x.RequiresConditionOptionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ConditionOptionId, x.IsActive });
            e.ToTable(t => t.HasCheckConstraint("ck_rule_value_nonneg", "\"Value\" >= 0"));
        });

        b.Entity<PricingSettings>(e =>
        {
            e.Property(x => x.MaxDeductionAmount).HasPrecision(12, 2);
            e.Property(x => x.MaxBonusAmount).HasPrecision(12, 2);
            e.Property(x => x.Disclaimer).HasMaxLength(1000).IsRequired();
        });

        b.Entity<PricingRuleAudit>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(30).IsRequired();
            e.Property(x => x.BeforeJson).HasColumnType("jsonb");
            e.Property(x => x.AfterJson).HasColumnType("jsonb");
            e.HasIndex(x => x.CreatedAt);
        });

        b.Entity<BuybackRequest>(e =>
        {
            e.Property(x => x.Reference).HasMaxLength(20).IsRequired();
            e.Property(x => x.CustomerName).HasMaxLength(100).IsRequired();
            e.Property(x => x.CustomerMobile).HasMaxLength(15).IsRequired();
            e.Property(x => x.City).HasMaxLength(100).IsRequired();
            e.Property(x => x.ConsentVersion).HasMaxLength(20).IsRequired();
            e.Property(x => x.StatusTokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.InternalNotes).HasMaxLength(4000);
            e.Property(x => x.FinalOfferReason).HasMaxLength(1000);
            e.Property(x => x.FinalOfferAmount).HasPrecision(12, 2);
            e.HasOne(x => x.DeviceVariant).WithMany().HasForeignKey(x => x.DeviceVariantId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Reference).IsUnique();
            e.HasIndex(x => x.CustomerMobile);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        b.Entity<QuoteSnapshot>(e =>
        {
            e.Property(x => x.BrandName).HasMaxLength(100).IsRequired();
            e.Property(x => x.ModelName).HasMaxLength(150).IsRequired();
            e.Property(x => x.AnswersJson).HasColumnType("jsonb");
            e.Property(x => x.AppliedRulesJson).HasColumnType("jsonb");
            e.Property(x => x.WarningsJson).HasColumnType("jsonb");
            e.HasOne(x => x.BuybackRequest).WithOne(x => x.QuoteSnapshot)
                .HasForeignKey<QuoteSnapshot>(x => x.BuybackRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.BuybackRequestId).IsUnique();
        });

        b.Entity<RequestPhoto>(e =>
        {
            e.Property(x => x.StoredFileName).HasMaxLength(100).IsRequired();
            e.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.BuybackRequest).WithMany(x => x.Photos).HasForeignKey(x => x.BuybackRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.BuybackRequestId);
            e.HasIndex(x => x.StoredFileName).IsUnique();
        });

        b.Entity<RequestStatusHistory>(e =>
        {
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(30);   // nullable enum, stored as text like the others
            e.HasOne(x => x.BuybackRequest).WithMany(x => x.StatusHistory).HasForeignKey(x => x.BuybackRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.BuybackRequestId, x.CreatedAt });
        });

        b.Entity<ServiceablePincode>(e =>
        {
            e.Property(x => x.Pincode).HasMaxLength(6).IsRequired();
            e.Property(x => x.Area).HasMaxLength(100);
            e.HasIndex(x => x.Pincode).IsUnique();
        });

        b.Entity<PickupSettings>(e => e.Property(x => x.Slots).HasMaxLength(200).IsRequired());

        b.Entity<PickupBooking>(e =>
        {
            e.Property(x => x.AddressLine).HasMaxLength(300).IsRequired();
            e.Property(x => x.Landmark).HasMaxLength(100);
            e.Property(x => x.Pincode).HasMaxLength(6).IsRequired();
            e.Property(x => x.PreferredSlot).HasMaxLength(20).IsRequired();
            e.Property(x => x.ConfirmedSlot).HasMaxLength(20);
            e.Property(x => x.AdminNote).HasMaxLength(1000);
            e.HasOne(x => x.BuybackRequest).WithOne(x => x.PickupBooking)
                .HasForeignKey<PickupBooking>(x => x.BuybackRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.BuybackRequestId).IsUnique();
            e.HasIndex(x => new { x.Status, x.PreferredDate });
        });

        b.Entity<PaymentRecord>(e =>
        {
            e.Property(x => x.PaymentReference).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasOne(x => x.BuybackRequest).WithMany(x => x.Payments).HasForeignKey(x => x.BuybackRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.BuybackRequestId);
            e.ToTable(t => t.HasCheckConstraint("ck_payment_amount_positive", "\"Amount\" > 0"));
        });
    }

    // Fill CreatedAt / UpdatedAt automatically (always UTC).
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyTimestamps()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(x => x.CreatedAt).IsModified = false;
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}

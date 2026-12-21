using PersonalAssistant.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace PersonalAssistant.Api.Data;

public class PersonalAssistantDbContext(DbContextOptions<PersonalAssistantDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<RecurringTransaction> RecurringTransactions => Set<RecurringTransaction>();
    public DbSet<AppSettings> AppSettings => Set<AppSettings>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<AccountHistory> AccountHistories => Set<AccountHistory>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookProgress> BookProgresses => Set<BookProgress>();
    public DbSet<BookTask> BookTasks => Set<BookTask>();
    public DbSet<LoanPayment> LoanPayments => Set<LoanPayment>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleMaintenance> VehicleMaintenances => Set<VehicleMaintenance>();
    public DbSet<VehicleTodo> VehicleTodos => Set<VehicleTodo>();
    public DbSet<VehicleReminder> VehicleReminders => Set<VehicleReminder>();
    public DbSet<VehicleMileageHistory> VehicleMileageHistories => Set<VehicleMileageHistory>();
    public DbSet<VehicleFuel> VehicleFuels => Set<VehicleFuel>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();
    public DbSet<CreditCard> CreditCards => Set<CreditCard>();
    public DbSet<CreditCardStatement> CreditCardStatements => Set<CreditCardStatement>();
    public DbSet<CreditCardTransaction> CreditCardTransactions => Set<CreditCardTransaction>();
    public DbSet<CreditCardCategory> CreditCardCategories => Set<CreditCardCategory>();
    public DbSet<CreditCardCategoryLimit> CreditCardCategoryLimits => Set<CreditCardCategoryLimit>();
    public DbSet<Technology> Technologies => Set<Technology>();
    public DbSet<TechnologyCategory> TechnologyCategories => Set<TechnologyCategory>();
    public DbSet<TechnologyPracticeSection> TechnologyPracticeSections => Set<TechnologyPracticeSection>();
    public DbSet<TechnologyPracticeItem> TechnologyPracticeItems => Set<TechnologyPracticeItem>();
    public DbSet<TechnologyTheorySection> TechnologyTheorySections => Set<TechnologyTheorySection>();
    public DbSet<TechnologyTheoryQuestion> TechnologyTheoryQuestions => Set<TechnologyTheoryQuestion>();
    public DbSet<StudyAudioSession> StudyAudioSessions => Set<StudyAudioSession>();
    public DbSet<TechnologyCompletionHistory> TechnologyCompletionHistories => Set<TechnologyCompletionHistory>();
    public DbSet<CycleDayLog> CycleDayLogs => Set<CycleDayLog>();
    public DbSet<KnowledgeNode> KnowledgeNodes => Set<KnowledgeNode>();
    public DbSet<KnowledgeLink> KnowledgeLinks => Set<KnowledgeLink>();
    public DbSet<KnowledgeItem> KnowledgeItems => Set<KnowledgeItem>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<DailyCheckIn> DailyCheckIns => Set<DailyCheckIn>();
    public DbSet<WorkoutSet> WorkoutSets => Set<WorkoutSet>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<SecurityEvent>(entity =>
        {
            entity.Property(e => e.Type).HasMaxLength(40);
            entity.Property(e => e.UserName).HasMaxLength(256);
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.IpAddress).HasMaxLength(45);
            entity.Property(e => e.UserAgent).HasMaxLength(300);
            // SQL Server drops the kind; restore it so the API serializes the time as UTC.
            entity.Property(e => e.OccurredAt).HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            entity.HasIndex(e => new { e.UserId, e.OccurredAt });
        });
        modelBuilder.Entity<CycleDayLog>(entity =>
        {
            entity.Property(e => e.BasalTemp).HasPrecision(4, 2);
            entity.Property(e => e.Flow).HasMaxLength(20);
            entity.Property(e => e.CervicalMucus).HasMaxLength(20);
            entity.Property(e => e.LhTest).HasMaxLength(20);
            entity.Property(e => e.Intercourse).HasMaxLength(20);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.HasIndex(e => new { e.UserId, e.Date }).IsUnique();
        });
        modelBuilder.Entity<WorkoutSession>(entity =>
        {
            entity.Property(e => e.Type).HasMaxLength(20);
            entity.Property(e => e.MuscleGroups).HasMaxLength(100);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.HasIndex(e => new { e.UserId, e.Date });
        });
        modelBuilder.Entity<WorkoutSet>(entity =>
        {
            entity.Property(e => e.Exercise).HasMaxLength(80);
            entity.Property(e => e.Unit).HasMaxLength(2);
            entity.Property(e => e.Weight).HasPrecision(7, 2);
        });
        modelBuilder.Entity<DailyCheckIn>(entity =>
        {
            entity.Property(e => e.SleepHours).HasPrecision(4, 2);
            entity.HasIndex(e => new { e.UserId, e.Date }).IsUnique();
        });
        modelBuilder.Entity<Transaction>().Property(t => t.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<Budget>().Property(b => b.TargetAmount).HasPrecision(18, 2);
        modelBuilder.Entity<Goal>().Property(g => g.TargetAmount).HasPrecision(18, 2);
        modelBuilder.Entity<Goal>().Property(g => g.CurrentAmount).HasPrecision(18, 2);
        modelBuilder.Entity<RecurringTransaction>().Property(r => r.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<Account>().Property(a => a.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<AccountHistory>().Property(h => h.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<Loan>().Property(l => l.LoanAmount).HasPrecision(18, 2);
        modelBuilder.Entity<Loan>().Property(l => l.MonthlyPayment).HasPrecision(18, 2);
        modelBuilder.Entity<Loan>().Property(l => l.InterestRate).HasPrecision(18, 4);
        modelBuilder.Entity<Loan>().Property(l => l.InsuranceAmount).HasPrecision(18, 2);
        modelBuilder.Entity<Loan>().Property(l => l.CurrentBalance).HasPrecision(18, 2);
        modelBuilder.Entity<Loan>().Property(l => l.GoalAmount).HasPrecision(18, 2);
        modelBuilder.Entity<LoanPayment>().Property(p => p.PrincipalAmount).HasPrecision(18, 2);
        modelBuilder.Entity<LoanPayment>().Property(p => p.InterestAmount).HasPrecision(18, 2);
        modelBuilder.Entity<LoanPayment>().Property(p => p.InsuranceAmount).HasPrecision(18, 2);
        modelBuilder.Entity<LoanPayment>().Property(p => p.AdditionalPrincipal).HasPrecision(18, 2);
        modelBuilder.Entity<LoanPayment>()
            .HasOne(p => p.Loan)
            .WithMany()
            .HasForeignKey(p => p.LoanId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BookProgress>()
            .HasOne<Book>()
            .WithMany()
            .HasForeignKey(p => p.BookId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BookTask>()
            .HasOne<Book>()
            .WithMany()
            .HasForeignKey(t => t.BookId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Book>()
            .Property(b => b.BookType)
            .HasMaxLength(20);
        modelBuilder.Entity<VehicleMaintenance>()
            .Property(m => m.Price).HasPrecision(18, 2);
        modelBuilder.Entity<VehicleMaintenance>()
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(m => m.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<VehicleTodo>()
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(t => t.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<VehicleReminder>()
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(r => r.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<VehicleMileageHistory>()
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(h => h.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<VehicleFuel>()
            .Property(f => f.PricePerGallon).HasPrecision(18, 4);
        modelBuilder.Entity<VehicleFuel>()
            .Property(f => f.TotalAmount).HasPrecision(18, 2);
        modelBuilder.Entity<VehicleFuel>()
            .Property(f => f.Gallons).HasPrecision(18, 3);
        modelBuilder.Entity<VehicleFuel>()
            .HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(f => f.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);

        // Credit Cards
        modelBuilder.Entity<CreditCardStatement>()
            .Property(s => s.TotalAmount).HasPrecision(18, 2);
        modelBuilder.Entity<CreditCardTransaction>()
            .Property(t => t.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<CreditCardStatement>()
            .HasOne<CreditCard>().WithMany()
            .HasForeignKey(s => s.CreditCardId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<CreditCardTransaction>()
            .HasOne<CreditCardStatement>().WithMany()
            .HasForeignKey(t => t.StatementId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<CreditCardTransaction>()
            .HasOne(t => t.CreditCardCategory).WithMany()
            .HasForeignKey(t => t.CreditCardCategoryId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<CreditCardCategoryLimit>()
            .Property(l => l.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<CreditCardCategoryLimit>()
            .HasOne(l => l.CreditCardCategory).WithMany()
            .HasForeignKey(l => l.CreditCardCategoryId).OnDelete(DeleteBehavior.Cascade);

        // Technology mastery tracker
        modelBuilder.Entity<Technology>()
            .HasOne<TechnologyCategory>().WithMany()
            .HasForeignKey(t => t.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<TechnologyPracticeSection>()
            .HasOne<Technology>().WithMany()
            .HasForeignKey(s => s.TechnologyId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TechnologyPracticeItem>()
            .HasOne<TechnologyPracticeSection>().WithMany()
            .HasForeignKey(p => p.SectionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TechnologyTheorySection>()
            .HasOne<Technology>().WithMany()
            .HasForeignKey(s => s.TechnologyId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TechnologyTheoryQuestion>()
            .HasOne<TechnologyTheorySection>().WithMany()
            .HasForeignKey(q => q.SectionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Study audio: cascade from Technology only. TheorySectionId is left as a plain column
        // (no FK) to avoid multiple cascade paths to Technology on SQL Server.
        modelBuilder.Entity<StudyAudioSession>()
            .HasOne<Technology>().WithMany()
            .HasForeignKey(a => a.TechnologyId)
            .OnDelete(DeleteBehavior.Cascade);

        // Completion history: cascade from Technology only, same reasoning as StudyAudioSession
        // above (ItemId points at a practice item or theory question without a real FK).
        modelBuilder.Entity<TechnologyCompletionHistory>()
            .HasOne<Technology>().WithMany()
            .HasForeignKey(h => h.TechnologyId)
            .OnDelete(DeleteBehavior.Cascade);

        // Knowledge map: SQL Server rejects multiple cascade paths, so the self reference and the
        // links use NoAction and KnowledgeMapController cleans them up.
        modelBuilder.Entity<KnowledgeNode>(entity =>
        {
            entity.Property(n => n.Name).HasMaxLength(150);
            entity.Property(n => n.Color).HasMaxLength(20);
            entity.Property(n => n.Icon).HasMaxLength(60);
            entity.HasIndex(n => n.UserId);
            entity.HasOne<KnowledgeNode>().WithMany()
                .HasForeignKey(n => n.ParentId)
                .OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<KnowledgeLink>(entity =>
        {
            entity.Property(l => l.Type).HasMaxLength(20);
            entity.HasIndex(l => l.UserId);
            entity.HasIndex(l => new { l.FromNodeId, l.ToNodeId, l.Type }).IsUnique();
            entity.HasOne<KnowledgeNode>().WithMany()
                .HasForeignKey(l => l.FromNodeId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<KnowledgeNode>().WithMany()
                .HasForeignKey(l => l.ToNodeId)
                .OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<KnowledgeItem>(entity =>
        {
            entity.Property(i => i.Title).HasMaxLength(300);
            entity.Property(i => i.Kind).HasMaxLength(20);
            entity.Property(i => i.Url).HasMaxLength(500);
            entity.HasOne<KnowledgeNode>().WithMany()
                .HasForeignKey(i => i.NodeId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

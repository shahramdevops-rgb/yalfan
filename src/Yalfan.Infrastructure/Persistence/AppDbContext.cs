using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Assistant;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Inventory;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Notifications;
using Yalfan.Domain.Parties;
using Yalfan.Domain.Production;
using Yalfan.Domain.Sales;
using Yalfan.Infrastructure.Catalog;
using Yalfan.Infrastructure.Ledger;
using Yalfan.Infrastructure.Production;
using Yalfan.Infrastructure.Persistence.Encryption;
using Yalfan.Infrastructure.Sales;

namespace Yalfan.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IbanCipher ibanCipher) : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<CustomerSession> CustomerSessions => Set<CustomerSession>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Fabric> Fabrics => Set<Fabric>();

    public DbSet<Print> Prints => Set<Print>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductPattern> ProductPatterns => Set<ProductPattern>();

    public DbSet<ProductPhoto> ProductPhotos => Set<ProductPhoto>();

    public DbSet<StorePagePhoto> StorePagePhotos => Set<StorePagePhoto>();

    public DbSet<StoreNote> StoreNotes => Set<StoreNote>();

    public DbSet<Stage> Stages => Set<Stage>();

    public DbSet<PieceRate> PieceRates => Set<PieceRate>();

    public DbSet<ProductPart> ProductParts => Set<ProductPart>();

    public DbSet<ProductionOrder> ProductionOrders => Set<ProductionOrder>();

    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();

    public DbSet<Contractor> Contractors => Set<Contractor>();

    public DbSet<Worker> Workers => Set<Worker>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();

    public DbSet<PostCharge> PostCharges => Set<PostCharge>();

    public DbSet<Material> Materials => Set<Material>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    public DbSet<BankTransfer> BankTransfers => Set<BankTransfer>();

    public DbSet<Settlement> Settlements => Set<Settlement>();

    public DbSet<MoneyAccount> MoneyAccounts => Set<MoneyAccount>();

    public DbSet<MoneyMovement> MoneyMovements => Set<MoneyMovement>();

    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();

    public DbSet<SentSms> SentSms => Set<SentSms>();

    public DbSet<SmsSwitch> SmsSwitches => Set<SmsSwitch>();

    public DbSet<LateNotice> LateNotices => Set<LateNotice>();

    public DbSet<LateNoticeDay> LateNoticeDays => Set<LateNoticeDay>();

    public DbSet<AssistantQuestion> AssistantQuestions => Set<AssistantQuestion>();

    /// <summary>Written only by the audit interceptor; read by a history screen later (1.6).</summary>
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    IQueryable<AuditEntry> IAppDbContext.AuditEntries => AuditEntries.AsNoTracking();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Each entity is mapped by its own IEntityTypeConfiguration in Persistence/Configurations.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Model numbers (ADR 0016). A sequence, not MAX + 1, so two saves at the same moment
        // never get the same number.
        modelBuilder.HasSequence<int>(ProductNumberSequence.Name).StartsAt(Product.FirstNumber);

        // The groups' and the prints' numbers in the store's addresses, for the same reason (ADR 0090).
        modelBuilder.HasSequence<int>(StoreNumberSequences.Categories);
        modelBuilder.HasSequence<int>(StoreNumberSequences.Prints);

        // Production order numbers, for the same reason (ADR 0034).
        modelBuilder.HasSequence<int>(ProductionOrderNumberSequence.Name).StartsAt(ProductionOrder.FirstNumber);

        // Work order numbers, for the same reason (ADR 0003).
        modelBuilder.HasSequence<int>(WorkOrderNumberSequence.Name).StartsAt(WorkOrder.FirstNumber);

        // Settlement numbers, for the same reason (ADR 0040).
        modelBuilder.HasSequence<int>(SettlementNumberSequence.Name).StartsAt(Settlement.FirstNumber);

        // The sales orders' numbers, for the same reason (ADR 0100).
        modelBuilder.HasSequence<int>(SalesOrderNumberSequence.Name).StartsAt(SalesOrder.FirstNumber);

        // After the configurations, so it sees every IBAN property they named (ADR 0019).
        modelBuilder.EncryptIbans(ibanCipher);
    }
}

using Microsoft.EntityFrameworkCore;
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

namespace Yalfan.Application.Common;

/// <summary>
/// The database as the use cases see it. Each module adds its own sets here; a module changes
/// another module's data only through that module's handlers (ARCHITECTURE.md 5).
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<OtpCode> OtpCodes { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    /// <summary>The logins of the store's customers, one per browser (ADR 0099).</summary>
    DbSet<CustomerSession> CustomerSessions { get; }

    DbSet<Category> Categories { get; }

    DbSet<Fabric> Fabrics { get; }

    /// <summary>What a buyer finds the store's bags by, «پلنگی», «گلیم» (ADR 0085).</summary>
    DbSet<Print> Prints { get; }

    /// <summary>Models; their sizes are reached through the model.</summary>
    DbSet<Product> Products { get; }

    /// <summary>The models' bags in the store, made by their photos, those gone included (task 11.4i).</summary>
    DbSet<ProductPattern> ProductPatterns { get; }

    /// <summary>The photos of each bag in the store, those taken off included (ADR 0067).</summary>
    DbSet<ProductPhoto> ProductPhotos { get; }

    /// <summary>The workshop's own photos on the store's first page, those taken off included (ADR 0087).</summary>
    DbSet<StorePagePhoto> StorePagePhotos { get; }

    /// <summary>The workshop's texts on every bag's page, washing, delivery and returns, a row per language (ADR 0095).</summary>
    DbSet<StoreNote> StoreNotes { get; }

    /// <summary>The shared list of stages (ADR 0018).</summary>
    DbSet<Stage> Stages { get; }

    /// <summary>The rate card: append-only piece rates per outside part of a model (ADR 0021, ADR 0033).</summary>
    DbSet<PieceRate> PieceRates { get; }

    /// <summary>Each model's own parts, done outside or inside (ADR 0033).</summary>
    DbSet<ProductPart> ProductParts { get; }

    /// <summary>Production orders; their lines are reached through the order (ADR 0034).</summary>
    DbSet<ProductionOrder> ProductionOrders { get; }

    /// <summary>Work orders: a part of a production order given to a contractor, at a copied rate (ADR 0003).</summary>
    DbSet<WorkOrder> WorkOrders { get; }

    /// <summary>Outside contractors; the stages each one does are reached through him (ADR 0019).</summary>
    DbSet<Contractor> Contractors { get; }

    /// <summary>In-house workers; the stages each one does are reached through the worker (ADR 0020).</summary>
    DbSet<Worker> Workers { get; }

    /// <summary>The store's customers, each known by his mobile (ADR 0099).</summary>
    DbSet<Customer> Customers { get; }

    /// <summary>Orders to buy bags, those left at the store; their lines are reached through the order (ADR 0100).</summary>
    DbSet<SalesOrder> SalesOrders { get; }

    /// <summary>What the post costs a buyer of the store: one row (ADR 0100).</summary>
    DbSet<PostCharge> PostCharges { get; }

    /// <summary>What the workshop buys and uses up: cloth, zips, hardware, thread (ADR 0004).</summary>
    DbSet<Material> Materials { get; }

    /// <summary>What was bought and counted of each: append-only rows, a mistake taken back by a row of its own (ADR 0004).</summary>
    DbSet<StockMovement> StockMovements { get; }

    /// <summary>Contractors' accounts: append-only entries, a mistake taken back by a reversal (ADR 0037).</summary>
    DbSet<LedgerEntry> LedgerEntries { get; }

    /// <summary>The money sent to contractors' IBANs, each named by its advance or payment (ADR 0039).</summary>
    DbSet<BankTransfer> BankTransfers { get; }

    /// <summary>Settlements: a contractor's finished work orders closed under one number (ADR 0040).</summary>
    DbSet<Settlement> Settlements { get; }

    /// <summary>Where the workshop's own money is, its bank accounts and its cash (ADR 0093).</summary>
    DbSet<MoneyAccount> MoneyAccounts { get; }

    /// <summary>What came into each and went out of it: append-only rows, a mistake taken back by a row of its own (ADR 0093).</summary>
    DbSet<MoneyMovement> MoneyMovements { get; }

    /// <summary>What money that went out was for: the rent, the bills, cloth (ADR 0096).</summary>
    DbSet<ExpenseCategory> ExpenseCategories { get; }

    /// <summary>Every SMS handed to the provider and what it said, never the text (ADR 0044).</summary>
    DbSet<SentSms> SentSms { get; }

    /// <summary>One on/off switch per group of messages, turned by the owner (ADR 0055).</summary>
    DbSet<SmsSwitch> SmsSwitches { get; }

    /// <summary>The work orders the day's run found late, one row each, ever (ADR 0057).</summary>
    DbSet<LateNotice> LateNotices { get; }

    /// <summary>The days the late messages ran, one row each (ADR 0057).</summary>
    DbSet<LateNoticeDay> LateNoticeDays { get; }

    /// <summary>The questions that reached the assistant's model, without who asked, for 90 days (ADR 0092).</summary>
    DbSet<AssistantQuestion> AssistantQuestions { get; }

    /// <summary>
    /// The audit, to read only: not a DbSet, so a use case can neither add nor change an entry
    /// (ADR 0013); the interceptor alone writes it. Read without tracking.
    /// </summary>
    IQueryable<AuditEntry> AuditEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

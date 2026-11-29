using MatSplit.Web.Data;
using MatSplit.Web.Services.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MatSplit.Web.Services;

/// <summary>
/// Figures and checks of the whole installation for the platform API (tiles, widgets and <c>/api/health</c>), so the platform code
/// never touches the <see cref="AppDbContext"/> itself.
/// </summary>
public sealed class InstanceStatusService(AppDbContext db, BalanceService balances, IMemoryCache cache, ILogger<InstanceStatusService> logger)
{
    /// <summary>How long the figures of <see cref="GetSnapshotAsync"/> are kept: the widgets of MatOS ask <c>/api/state</c> often, and the open settlements cost one balance per group.</summary>
    public static readonly TimeSpan SnapshotLifetime = TimeSpan.FromSeconds(30);

    private const string SnapshotCacheKey = "matsplit:instance-snapshot";

    /// <summary>The counts behind the tiles, at most <see cref="SnapshotLifetime"/> old. Open settlements are the suggested transfers of every active group.</summary>
    public async Task<InstanceSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        if (cache.TryGetValue(SnapshotCacheKey, out InstanceSnapshot? cached) && cached is not null)
        {
            return cached;
        }

        var snapshot = await CountAsync(cancellationToken);
        cache.Set(SnapshotCacheKey, snapshot, SnapshotLifetime);
        return snapshot;
    }

    /// <summary>
    /// The newest expenses of the whole installation (not deleted, in groups that are not deleted), newest entry first, with the name of
    /// their group: the rows of the platform's list widget "Letzte Ausgaben".
    /// </summary>
    public async Task<IReadOnlyList<RecentExpense>> ListRecentExpensesAsync(int take, CancellationToken cancellationToken = default)
    {
        if (take <= 0)
        {
            return [];
        }

        return await db.Expenses.AsNoTracking()
            .Where(x => x.UpdateState != UpdateState.Deleted && x.Group != null && x.Group.UpdateState != UpdateState.Deleted)
            .OrderByDescending(x => x.CreateDate)
            .ThenByDescending(x => x.Id)
            .Take(take)
            .Select(x => new RecentExpense(x.Id, x.GroupId, x.Group!.Name, x.Description, x.AmountCents, x.Currency, x.CreateDate))
            .ToListAsync(cancellationToken);
    }

    private async Task<InstanceSnapshot> CountAsync(CancellationToken cancellationToken)
    {
        var activeUsers = db.Users.AsNoTracking()
            .Where(x => x.UpdateState != UpdateState.Deleted && x.MergedIntoUserId == null);

        var people = await activeUsers.CountAsync(x => !x.IsAnonymous, cancellationToken);
        var guests = await activeUsers.CountAsync(x => x.IsAnonymous, cancellationToken);

        var groupIds = await db.Groups.AsNoTracking()
            .Where(x => x.UpdateState != UpdateState.Deleted)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var since = DateTime.UtcNow.Date.AddDays(-30);
        var expenses = db.Expenses.AsNoTracking()
            .Where(x => x.UpdateState != UpdateState.Deleted && x.Group != null && x.Group.UpdateState != UpdateState.Deleted);
        var recentExpenses = await expenses.CountAsync(x => x.ExpenseDate >= since, cancellationToken);

        var openSettlements = 0;
        foreach (var groupId in groupIds)
        {
            var balance = await balances.CalculateBalancesAsync(groupId, cancellationToken);
            openSettlements += balance.Settlements.Count;
        }

        var receiptBytes = await db.Receipts.AsNoTracking()
            .Where(x => x.UpdateState != UpdateState.Deleted)
            .SumAsync(x => (long?)x.FileSizeBytes, cancellationToken) ?? 0L;

        var lastExpense = await expenses.MaxAsync(x => (DateTime?)x.CreateDate, cancellationToken);
        var lastPayment = await db.Payments.AsNoTracking()
            .Where(x => x.UpdateState != UpdateState.Deleted)
            .MaxAsync(x => (DateTime?)x.CreateDate, cancellationToken);
        var lastActivity = lastExpense > lastPayment || lastPayment is null ? lastExpense : lastPayment;

        return new InstanceSnapshot(groupIds.Count, people, guests, recentExpenses, openSettlements, receiptBytes, lastActivity);
    }

    /// <summary>True when the database answers a simple query.</summary>
    public async Task<bool> CanReadDatabaseAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _ = await db.Users.AsNoTracking().AnyAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Health check: the database cannot be read");
            return false;
        }
    }

    /// <summary>Active administrators (not deleted, not merged).</summary>
    public async Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default)
        => await db.Users.AsNoTracking().CountAsync(
            x => x.Role == UserRole.Admin && x.UpdateState != UpdateState.Deleted && x.MergedIntoUserId == null,
            cancellationToken);
}

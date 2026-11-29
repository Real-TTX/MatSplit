namespace MatSplit.Web.Services.Models;

/// <summary>One of the newest expenses of the whole installation, as the list widget "Letzte Ausgaben" of the platform shows it (<c>GET /api/widgets/recentExpenses</c>).</summary>
/// <param name="Id">The expense.</param>
/// <param name="GroupId">Its group.</param>
/// <param name="GroupName">The name of its group.</param>
/// <param name="Description">What was paid for.</param>
/// <param name="AmountCents">The amount in cents.</param>
/// <param name="Currency">The currency of the amount.</param>
/// <param name="CreateDateUtc">When it was entered (UTC).</param>
public sealed record RecentExpense(
    long Id,
    long GroupId,
    string GroupName,
    string Description,
    long AmountCents,
    string Currency,
    DateTime CreateDateUtc);

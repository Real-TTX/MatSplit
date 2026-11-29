using System.Globalization;
using MatSplit.Web.Data.Entities;
using MatSplit.Web.Services.Models;

namespace MatSplit.Web.Pages.Groups;

/// <summary>
/// What the partial <c>_TransactionList</c> shows: the expenses and payments of a group as rows grouped by day. The
/// group hub links every row to its edit page; the public read-only view (<see cref="ReadOnly"/>) shows plain rows.
/// </summary>
/// <param name="Id">Id of the list.</param>
/// <param name="Rows">The rows, newest first.</param>
/// <param name="Currency">Currency of the group.</param>
/// <param name="ReadOnly">Rows without a link and without the arrow.</param>
public sealed record TransactionListView(string Id, IReadOnlyList<TransactionRow> Rows, string Currency, bool ReadOnly);

/// <summary>One person in a list of balances (partial <c>_MemberBalances</c>).</summary>
/// <param name="UserId">User id of the member.</param>
/// <param name="Name">Display name.</param>
/// <param name="IsYou">The signed in user: a ring around the avatar and "(du)" after the name.</param>
/// <param name="IsAdmin">Administrator of the group (pill "Admin").</param>
/// <param name="IsGuest">Joined through the link without an account (pill "Gast").</param>
/// <param name="ShareFactor">How many people the member stands for ("3 Personen"); 0 for someone who left.</param>
/// <param name="BalanceCents">Saldo: positive gets money back, negative owes.</param>
/// <param name="ExpensesPaidCents">Expenses the member paid.</param>
/// <param name="ShareCents">The member's share of all expenses.</param>
/// <param name="Url">Edit page of the member; null when the row is not a link.</param>
public sealed record MemberBalanceView(
    long UserId,
    string Name,
    bool IsYou,
    bool IsAdmin,
    bool IsGuest,
    int ShareFactor,
    long BalanceCents,
    long ExpensesPaidCents,
    long ShareCents,
    string? Url);

/// <summary>What the partial <c>_MemberBalances</c> shows.</summary>
/// <param name="Id">Id of the list.</param>
/// <param name="Label">Accessible name of the list.</param>
/// <param name="Rows">The members.</param>
/// <param name="Currency">Currency of the group.</param>
/// <param name="ShowRoles">Pills for the administrators and the guests.</param>
/// <param name="ShowFigures">A line with what the member paid and what their share is.</param>
/// <param name="Inset">The list is a card of its own (not inside a ms-card).</param>
public sealed record MemberBalanceListView(
    string Id,
    string Label,
    IReadOnlyList<MemberBalanceView> Rows,
    string Currency,
    bool ShowRoles,
    bool ShowFigures,
    bool Inset);

/// <summary>How the signed in user takes part in a settlement.</summary>
public enum SettlementRole
{
    /// <summary>Between two other members.</summary>
    None,

    /// <summary>The user transfers the money.</summary>
    Pays,

    /// <summary>The user receives the money.</summary>
    Receives
}

/// <summary>One suggested transfer (partial <c>_Settlements</c>).</summary>
/// <param name="FromUserId">Who pays.</param>
/// <param name="FromName">Name of who pays.</param>
/// <param name="ToUserId">Who receives.</param>
/// <param name="ToName">Name of who receives.</param>
/// <param name="AmountCents">Amount in cents.</param>
/// <param name="PayPalUrl">paypal.me link of the receiver, null when there is none.</param>
/// <param name="Hint">Why there is no PayPal link; null when there is one.</param>
/// <param name="CanAddPayPal">The receiver is the signed in user and has no PayPal link yet.</param>
/// <param name="Role">How the signed in user takes part.</param>
public sealed record SettlementView(
    long FromUserId,
    string FromName,
    long ToUserId,
    string ToName,
    long AmountCents,
    string? PayPalUrl,
    string? Hint,
    bool CanAddPayPal,
    SettlementRole Role);

/// <summary>What the partial <c>_Settlements</c> shows.</summary>
/// <param name="Id">Id of the list.</param>
/// <param name="GroupId">Group the transfers belong to (posted with "Als bezahlt verbuchen").</param>
/// <param name="Rows">The transfers.</param>
/// <param name="Currency">Currency of the group.</param>
/// <param name="ReadOnly">No PayPal and no booking: the public read-only view.</param>
public sealed record SettlementListView(string Id, long GroupId, IReadOnlyList<SettlementView> Rows, string Currency, bool ReadOnly);

/// <summary>One day of a transaction list: the heading and the rows of that day.</summary>
/// <param name="Day">The date.</param>
/// <param name="Label">"Heute", "Gestern", "Montag, 23. November".</param>
/// <param name="Rows">The rows of that day, in the order of the list.</param>
public sealed record TransactionDay(DateTime Day, string Label, IReadOnlyList<TransactionRow> Rows);

/// <summary>
/// The words and figures the group pages (Meine Gruppen, the hub, Kontostand, the read-only view) share, so that the same
/// thing is said the same way everywhere.
/// </summary>
public static class GroupText
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>
    /// The initials of a group for its tile: like the initials of a person, but only from the words that start with a
    /// letter, so that "Vereinsfest Sommer 2027" is "VS" and not "V2".
    /// </summary>
    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "?";
        }

        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(word => char.IsLetter(word[0]))
            .ToList();

        return Ui.MsAvatar.Initials(words.Count > 0 ? string.Join(' ', words) : name);
    }

    /// <summary>"1 Ausgabe", "3 Ausgaben".</summary>
    public static string Count(long count, string one, string many)
        => count.ToString("N0", German) + " " + (count == 1 ? one : many);

    /// <summary>
    /// The heading of a day in a transaction list: "Heute", "Gestern", the weekday and the date in this year
    /// ("Montag, 23. November"), the date with the year before that ("23. November 2025").
    /// </summary>
    public static string DayLabel(DateTime day, DateTime today)
    {
        var date = day.Date;
        var now = today.Date;

        if (date == now)
        {
            return "Heute";
        }

        if (date == now.AddDays(-1))
        {
            return "Gestern";
        }

        return date.Year == now.Year
            ? date.ToString("dddd, d. MMMM", German)
            : date.ToString("d. MMMM yyyy", German);
    }

    /// <summary>The rows of a transaction list grouped by their day, in the order of the list (newest first).</summary>
    public static IReadOnlyList<TransactionDay> ByDay(IEnumerable<TransactionRow> rows, DateTime today)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var days = new List<TransactionDay>();
        DateTime? current = null;
        List<TransactionRow>? bucket = null;

        foreach (var row in rows)
        {
            if (current != row.Date.Date || bucket is null)
            {
                current = row.Date.Date;
                bucket = [];
                days.Add(new TransactionDay(current.Value, DayLabel(current.Value, today), bucket));
            }

            bucket.Add(row);
        }

        return days;
    }

    /// <summary>
    /// When something last happened, said the way a person says it: "gerade eben", "vor 5 Minuten", "vor 3 Stunden",
    /// "gestern", "vor 4 Tagen", "vor 2 Wochen", "am 12.03.2026". Both times are UTC.
    /// </summary>
    public static string Activity(DateTime utc, DateTime nowUtc)
    {
        if (utc == default)
        {
            return "noch nie";
        }

        var then = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        var now = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        var span = now - then;

        if (span < TimeSpan.FromMinutes(1))
        {
            return "gerade eben";
        }

        if (span < TimeSpan.FromHours(1))
        {
            var minutes = (int)span.TotalMinutes;
            return minutes == 1 ? "vor 1 Minute" : $"vor {minutes} Minuten";
        }

        var localThen = then.ToLocalTime().Date;
        var localNow = now.ToLocalTime().Date;
        var days = (localNow - localThen).Days;

        if (days <= 0)
        {
            var hours = (int)span.TotalHours;
            return hours == 1 ? "vor 1 Stunde" : $"vor {hours} Stunden";
        }

        if (days == 1)
        {
            return "gestern";
        }

        if (days < 14)
        {
            return $"vor {days} Tagen";
        }

        if (days < 35)
        {
            return $"vor {days / 7} Wochen";
        }

        return "am " + localThen.ToString("dd.MM.yyyy", German);
    }

    /// <summary>The own saldo in words (the colour of the figure never says it alone).</summary>
    public static string BalanceWords(long balanceCents) => balanceCents switch
    {
        > 0 => "Du bekommst Geld zurück",
        < 0 => "Du schuldest der Gruppe Geld",
        _ => "Du bist ausgeglichen"
    };

    /// <summary>The short state of the own saldo for a pill: "Du bekommst", "Du schuldest", "Ausgeglichen".</summary>
    public static string BalancePill(long balanceCents) => balanceCents switch
    {
        > 0 => "Du bekommst",
        < 0 => "Du schuldest",
        _ => "Ausgeglichen"
    };

    /// <summary>Tone of the own saldo: ok (gets money back), error (owes), plain (settled).</summary>
    public static string BalancePillTone(long balanceCents) => balanceCents switch
    {
        > 0 => "ok",
        < 0 => "error",
        _ => "plain"
    };

    /// <summary>Tone of a stat tile for a saldo: success, danger or none.</summary>
    public static string? BalanceStatTone(long balanceCents) => balanceCents switch
    {
        > 0 => "success",
        < 0 => "danger",
        _ => null
    };

    /// <summary>Share of all expenses without the payments received (what the member consumed).</summary>
    public static long ShareCents(MemberBalance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        return balance.OwedCents - balance.PaymentsReceivedCents;
    }

    /// <summary>
    /// The members of a group with their saldo, in the order of the members. The url (the edit page) is built per member
    /// when the viewer may edit them.
    /// </summary>
    public static IReadOnlyList<MemberBalanceView> FromMembers(
        IEnumerable<GroupMember> members,
        BalanceResult balance,
        long? currentUserId,
        Func<long, string?>? url = null)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(balance);

        return
        [
            .. members.Select(member =>
            {
                var row = balance.Balances.FirstOrDefault(b => b.UserId == member.UserId);
                return new MemberBalanceView(
                    member.UserId,
                    member.User?.DisplayName ?? row?.DisplayName ?? "Unbekannt",
                    currentUserId == member.UserId,
                    member.IsGroupAdmin,
                    member.User?.IsAnonymous ?? false,
                    member.ShareFactor,
                    row?.BalanceCents ?? 0,
                    row?.ExpensesPaidCents ?? 0,
                    row is null ? 0 : ShareCents(row),
                    url?.Invoke(member.UserId));
            })
        ];
    }

    /// <summary>
    /// Everybody in the balance of a group (including someone who left but still paid or owes), in the order of the
    /// balance: who gets the most back first.
    /// </summary>
    public static IReadOnlyList<MemberBalanceView> FromBalances(
        BalanceResult balance,
        IEnumerable<GroupMember> members,
        long? currentUserId)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(members);

        var byUser = members.ToDictionary(m => m.UserId);

        return
        [
            .. balance.Balances.Select(row =>
            {
                byUser.TryGetValue(row.UserId, out var member);
                return new MemberBalanceView(
                    row.UserId,
                    row.DisplayName,
                    currentUserId == row.UserId,
                    member?.IsGroupAdmin ?? false,
                    member?.User?.IsAnonymous ?? false,
                    row.ShareFactor,
                    row.BalanceCents,
                    row.ExpensesPaidCents,
                    ShareCents(row),
                    null);
            })
        ];
    }

    /// <summary>The suggested transfers of a balance, seen by the signed in user.</summary>
    public static IReadOnlyList<SettlementView> Settlements(
        BalanceResult balance,
        long? currentUserId,
        Func<Settlement, string?>? hint = null)
    {
        ArgumentNullException.ThrowIfNull(balance);

        return
        [
            .. balance.Settlements.Select(s =>
            {
                var hasLink = !string.IsNullOrWhiteSpace(s.PayPalUrl);
                var role = currentUserId == s.FromUserId
                    ? SettlementRole.Pays
                    : currentUserId == s.ToUserId ? SettlementRole.Receives : SettlementRole.None;

                return new SettlementView(
                    s.FromUserId,
                    s.FromDisplayName,
                    s.ToUserId,
                    s.ToDisplayName,
                    s.AmountCents,
                    hasLink ? s.PayPalUrl : null,
                    hasLink ? null : hint?.Invoke(s),
                    !hasLink && role == SettlementRole.Receives,
                    role);
            })
        ];
    }
}

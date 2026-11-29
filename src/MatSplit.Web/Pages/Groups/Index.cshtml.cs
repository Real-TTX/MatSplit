using MatSplit.Web.Data.Entities;
using MatSplit.Web.Services;
using MatSplit.Web.Services.Models;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MatSplit.Web.Pages.Groups;

/// <summary>
/// List of all groups the current user belongs to, with the key figures across them on top (what the user gets back, what
/// they owe, the open settlements, the number of groups). Search, sorting and paging happen in memory because the service
/// layer only offers a paged query for the admin area and the per user group count is small.
/// </summary>
public class IndexModel(
    CurrentUserService currentUser,
    GroupService groups,
    BalanceService balances,
    HistoryService history) : PageModel
{
    /// <summary>Free text filter on name and description.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    /// <summary>Sort key: name, name_desc, created_desc, created.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Sort { get; set; }

    /// <summary>
    /// 1-based page number from <c>?page=</c>. Read from the query string by
    /// hand on purpose: Razor Pages already owns the route value "page" (it
    /// holds the page path), so model binding it would always fail.
    /// </summary>
    public int PageNumber => ReadPageNumber(Request);

    public PagedResult<GroupRow> Result { get; private set; } = PagedResult<GroupRow>.Empty();

    public bool IsAdmin => currentUser.IsAdmin;

    /// <summary>False for link guests, who may not open groups of their own.</summary>
    public bool CanCreateGroup => currentUser.CanCreateGroup;

    /// <summary>Number of groups the user belongs to (without search).</summary>
    public int GroupCount { get; private set; }

    /// <summary>What the user gets back, per currency (only the currencies with an amount).</summary>
    public IReadOnlyList<CurrencyAmount> CreditTotals { get; private set; } = [];

    /// <summary>What the user owes, per currency, as positive amounts (only the currencies with an amount).</summary>
    public IReadOnlyList<CurrencyAmount> DebtTotals { get; private set; } = [];

    /// <summary>Number of groups in which the user gets money back.</summary>
    public int CreditGroupCount { get; private set; }

    /// <summary>Number of groups in which the user owes money.</summary>
    public int DebtGroupCount { get; private set; }

    /// <summary>Open settlement transfers across all groups of the user.</summary>
    public int OpenSettlementCount { get; private set; }

    /// <summary>Number of groups that have open settlement transfers.</summary>
    public int SettlementGroupCount { get; private set; }

    /// <summary>Different people across all groups of the user (the user included).</summary>
    public int PeopleCount { get; private set; }

    /// <summary>The currency most groups use; an amount of 0 is shown in it.</summary>
    public string MainCurrency { get; private set; } = "EUR";

    /// <summary>True when the search is in effect.</summary>
    public bool HasSearch => !string.IsNullOrWhiteSpace(Search);

    /// <summary>Options of the sort dropdown, the current key is preselected.</summary>
    public IReadOnlyList<SelectListItem> SortOptions { get; private set; } = [];

    /// <summary>Url template for ms-pagination, keeps search and sort.</summary>
    public string PageUrl =>
        $"/Groups?search={Uri.EscapeDataString(Search ?? string.Empty)}"
        + $"&sort={Uri.EscapeDataString(Sort ?? string.Empty)}&page={{0}}";

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        // Administrators are not automatically members of every group; the
        // overview shows only the groups the user actually belongs to.
        var all = await groups.ListGroupsForUserAsync(userId, includeAll: false, cancellationToken);

        var manageFlags = new Dictionary<long, bool>(all.Count);

        foreach (var group in all)
        {
            manageFlags[group.Id] = currentUser.IsAdmin
                || await groups.IsGroupAdminAsync(group.Id, userId, cancellationToken);
        }

        this.SetMenuGroups(all.Select(g => new MenuGroupEntry(g.Id, g.Name, manageFlags[g.Id])).ToList());
        this.SetTitle("Meine Gruppen", "Gemeinsame Ausgaben, Gruppe für Gruppe", "group");
        // Start page: no breadcrumb (a single "Gruppen" crumb would only echo the title).

        SortOptions = BuildSortOptions(Sort);

        // One balance snapshot per group (N+1, the per user group count is small): the own saldo of every card and the
        // key figures across all groups, whatever the search and the page.
        var snapshots = new Dictionary<long, BalanceResult>(all.Count);

        foreach (var group in all)
        {
            snapshots[group.Id] = await balances.CalculateBalancesAsync(group.Id, cancellationToken);
        }

        Summarize(all, snapshots, userId);

        var matching = SortGroups(Filter(all, Search), Sort);
        var (page, pageSize) = Paging.Normalize(PageNumber, Paging.DefaultPageSize);
        var totalPages = Math.Max(1, (int)Math.Ceiling(matching.Count / (double)pageSize));

        if (page > totalPages)
        {
            page = totalPages;
        }

        var rows = new List<GroupRow>();

        foreach (var group in matching.Skip(Paging.Skip(page, pageSize)).Take(pageSize))
        {
            var members = await groups.ListMembersAsync(group.Id, cancellationToken);
            var balance = snapshots[group.Id];
            var ownBalanceCents = balance.Balances
                .FirstOrDefault(b => b.UserId == userId)?.BalanceCents ?? 0;

            var lastEntries = await history.ListHistoryAsync(
                group.Id, page: 1, pageSize: 1, cancellationToken: cancellationToken);

            var lastActivity = lastEntries.Items.Count > 0
                ? lastEntries.Items[0].CreateDate
                : group.UpdateDate;

            rows.Add(new GroupRow(
                group.Id,
                group.Name,
                group.Description,
                group.Currency,
                members.Count,
                members.Sum(m => m.ShareFactor),
                balance.TotalExpensesCents,
                ownBalanceCents,
                lastActivity,
                manageFlags[group.Id],
                [.. members.Select(m => m.User?.DisplayName ?? "Unbekannt")]));
        }

        Result = new PagedResult<GroupRow>(rows, page, pageSize, matching.Count);
    }

    /// <summary>
    /// The amounts as text: one amount ("120,00 €"), several currencies joined ("120,00 € + 45,00 CHF"), nothing as 0 in
    /// the main currency.
    /// </summary>
    public static string AmountsText(IReadOnlyList<CurrencyAmount> amounts, string mainCurrency)
    {
        ArgumentNullException.ThrowIfNull(amounts);

        return amounts.Count == 0
            ? MsHtml.FormatMoney(0, mainCurrency)
            : string.Join(" + ", amounts.Select(a => MsHtml.FormatMoney(a.Cents, a.Currency)));
    }

    /// <summary>The muted line at the foot of a group card: "439,50 € ausgegeben · aktiv vor 2 Tagen".</summary>
    public static string FootText(GroupRow group, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(group);

        var spent = group.TotalExpensesCents > 0
            ? MsHtml.FormatMoney(group.TotalExpensesCents, group.Currency) + " ausgegeben"
            : "Noch keine Ausgaben";

        return spent + " · aktiv " + GroupText.Activity(group.LastActivityUtc, nowUtc);
    }

    /// <summary>Adds up the own saldo and the open settlements of all groups of the user.</summary>
    private void Summarize(IReadOnlyList<Group> all, IReadOnlyDictionary<long, BalanceResult> snapshots, long userId)
    {
        var credits = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var debts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var people = new HashSet<long>();

        GroupCount = all.Count;
        MainCurrency = all
            .GroupBy(g => g.Currency, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault() ?? "EUR";

        foreach (var group in all)
        {
            var snapshot = snapshots[group.Id];
            var own = snapshot.Balances.FirstOrDefault(b => b.UserId == userId)?.BalanceCents ?? 0;

            if (own > 0)
            {
                credits[group.Currency] = credits.GetValueOrDefault(group.Currency) + own;
                CreditGroupCount++;
            }
            else if (own < 0)
            {
                debts[group.Currency] = debts.GetValueOrDefault(group.Currency) - own;
                DebtGroupCount++;
            }

            if (snapshot.Settlements.Count > 0)
            {
                OpenSettlementCount += snapshot.Settlements.Count;
                SettlementGroupCount++;
            }

            people.UnionWith(snapshot.Balances.Where(b => b.ShareFactor > 0).Select(b => b.UserId));
        }

        // the main currency first, the others after it
        var main = MainCurrency;
        CreditTotals = [.. credits.OrderBy(c => !string.Equals(c.Key, main, StringComparison.OrdinalIgnoreCase)).ThenBy(c => c.Key).Select(c => new CurrencyAmount(c.Key, c.Value))];
        DebtTotals = [.. debts.OrderBy(d => !string.Equals(d.Key, main, StringComparison.OrdinalIgnoreCase)).ThenBy(d => d.Key).Select(d => new CurrencyAmount(d.Key, d.Value))];
        PeopleCount = people.Count;
    }

    /// <summary>
    /// Reads the 1-based page number from the query string. Razor Pages keeps
    /// the page path in the route value "page", so a bound property named
    /// "page" would receive that path and add a model error instead.
    /// </summary>
    public static int ReadPageNumber(HttpRequest request) => MsPaging.ReadPageNumber(request);

    /// <summary>Formats an audit timestamp (stored as UTC) in local time.</summary>
    public static string FormatMoment(DateTime utc)
    {
        if (utc == default)
        {
            return "–";
        }

        return DateTime.SpecifyKind(utc, DateTimeKind.Utc)
            .ToLocalTime()
            .ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static List<Group> Filter(IReadOnlyList<Group> source, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return [.. source];
        }

        var term = search.Trim();

        return
        [
            .. source.Where(g =>
                g.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (g.Description is not null && g.Description.Contains(term, StringComparison.OrdinalIgnoreCase)))
        ];
    }

    private static List<Group> SortGroups(List<Group> source, string? sort) => sort switch
    {
        "name_desc" => [.. source.OrderByDescending(g => g.Name, StringComparer.CurrentCultureIgnoreCase)],
        "created" => [.. source.OrderBy(g => g.CreateDate)],
        "created_desc" => [.. source.OrderByDescending(g => g.CreateDate)],
        _ => [.. source.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)]
    };

    private static List<SelectListItem> BuildSortOptions(string? current)
    {
        var selected = string.IsNullOrWhiteSpace(current) ? "name" : current;

        return
        [
            new SelectListItem("Name (A-Z)", "name", selected == "name"),
            new SelectListItem("Name (Z-A)", "name_desc", selected == "name_desc"),
            new SelectListItem("Neueste zuerst", "created_desc", selected == "created_desc"),
            new SelectListItem("\u00c4lteste zuerst", "created", selected == "created")
        ];
    }

    /// <summary>One row of the group list including its aggregated numbers.</summary>
    /// <param name="Id">Group id.</param>
    /// <param name="Name">Group name.</param>
    /// <param name="Description">Optional description.</param>
    /// <param name="Currency">Currency code of the group.</param>
    /// <param name="MemberCount">Number of active members.</param>
    /// <param name="ShareTotal">Sum of all member share factors.</param>
    /// <param name="TotalExpensesCents">Sum of all expenses in cents.</param>
    /// <param name="OwnBalanceCents">Current user's saldo in this group (positive = credit).</param>
    /// <param name="LastActivityUtc">Timestamp of the newest history entry.</param>
    /// <param name="CanManage">True when the user may edit the group.</param>
    /// <param name="MemberNames">Display names of the members, in the order they joined (the avatars of the card).</param>
    public sealed record GroupRow(
        long Id,
        string Name,
        string? Description,
        string Currency,
        int MemberCount,
        int ShareTotal,
        long TotalExpensesCents,
        long OwnBalanceCents,
        DateTime LastActivityUtc,
        bool CanManage,
        IReadOnlyList<string>? MemberNames = null);

    /// <summary>An amount in one currency.</summary>
    /// <param name="Currency">Currency code.</param>
    /// <param name="Cents">Amount in cents.</param>
    public sealed record CurrencyAmount(string Currency, long Cents);
}

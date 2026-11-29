using System.Globalization;
using MatSplit.Web.Data.Entities;
using MatSplit.Web.Services;
using MatSplit.Web.Services.Models;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MatSplit.Web.Pages.Groups;

/// <summary>
/// Activity log of one group, rendered as a mobile first activity feed: rows of
/// the item list grouped by day (who did what, the subject, the time, the
/// amount). The toolbar holds every tool (LIST-02, LIST-03): the free text search
/// in the bar, the type (Alle / Ausgaben / Zahlungen / Mitglieder, radios), the
/// action and the date range in the Filter dialog, the order in the Sort dialog.
/// The type maps onto the entity types and drives the very same <c>search</c>
/// parameter of the service, so no service change is needed.
/// </summary>
public class HistoryModel(
    CurrentUserService currentUser,
    GroupService groups,
    HistoryService history) : PageModel
{
    private const int PageSizeValue = Paging.DefaultPageSize;

    /// <summary>
    /// The values of the type in <c>?filter=</c>. "Alle" is no filter: the address has no <c>filter</c> then, so the toolbar does
    /// not count it as a tool in effect. Its radio sends <see cref="FilterAll"/> (the field draws no radio with an empty value as
    /// checked), and the page answers that with the address without the filter.
    /// </summary>
    public const string FilterAll = "all";
    public const string FilterExpenses = "expenses";
    public const string FilterPayments = "payments";
    public const string FilterMembers = "members";

    /// <summary>
    /// The former "Beitritte" pill. It duplicated the action filter of the toolbar ("Beigetreten"), so the type is
    /// "Mitglieder" now; an old link with <c>?filter=joins</c> leads to that type.
    /// </summary>
    public const string FilterJoins = "joins";

    private static readonly string[] MonthNames =
    [
        "Januar", "Februar", "März", "April", "Mai", "Juni",
        "Juli", "August", "September", "Oktober", "November", "Dezember"
    ];

    private static readonly string[] DayNames =
    [
        "Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag"
    ];

    [BindProperty(SupportsGet = true, Name = "groupId")]
    public long GroupId { get; set; }

    [BindProperty(SupportsGet = true, Name = "search")]
    public string? Search { get; set; }

    /// <summary>Action filter, e.g. "Created" (the property name Action is avoided on purpose).</summary>
    [BindProperty(SupportsGet = true, Name = "action")]
    public string? ActionFilter { get; set; }

    /// <summary>The type of the feed, one of expenses/payments/members or none (all; joins: the former pill, led to members).</summary>
    [BindProperty(SupportsGet = true, Name = "filter")]
    public string? Filter { get; set; }

    [BindProperty(SupportsGet = true, Name = "fromDate")]
    public DateTime? FromDate { get; set; }

    [BindProperty(SupportsGet = true, Name = "toDate")]
    public DateTime? ToDate { get; set; }

    /// <summary>Sort key: date_desc (default), date, action, action_desc, user, user_desc.</summary>
    [BindProperty(SupportsGet = true, Name = "sort")]
    public string? Sort { get; set; }

    /// <summary>
    /// 1-based page number from <c>?page=</c>, read by hand because Razor Pages
    /// owns the route value "page" (see <see cref="MsPaging"/>).
    /// </summary>
    public int PageNumber => MsPaging.ReadPageNumber(Request);

    public Group Group { get; private set; } = new();

    public PagedResult<HistoryEntry> Result { get; private set; } = PagedResult<HistoryEntry>.Empty(1, PageSizeValue);

    /// <summary>Entries of the current page, newest first (feed order).</summary>
    public IReadOnlyList<HistoryEntry> Entries => Result.Items;

    public List<SelectListItem> ActionOptions { get; } = [];

    public List<SelectListItem> SortOptions { get; } = [];

    /// <summary>The radios of the type in the Filter dialog: Alle, Ausgaben, Zahlungen, Mitglieder (the current one checked).</summary>
    public List<SelectListItem> TypeOptions { get; } = [];

    /// <summary>True for group admins, drives the group settings tab.</summary>
    public bool CanManage { get; private set; }

    /// <summary>The active type, defaulted and lower cased.</summary>
    public string ActiveFilter => Filter?.Trim().ToLowerInvariant() switch
    {
        FilterExpenses => FilterExpenses,
        FilterPayments => FilterPayments,
        FilterMembers or FilterJoins => FilterMembers,
        _ => FilterAll
    };

    /// <summary>True while a search, a filter or the type narrows the feed (the empty state then offers the reset).</summary>
    public bool HasToolsInEffect =>
        !string.IsNullOrWhiteSpace(Search)
        || !string.IsNullOrWhiteSpace(ActionFilter)
        || FromDate.HasValue
        || ToDate.HasValue
        || ActiveFilter != FilterAll;

    /// <summary>The feed is grouped by day only while it is sorted by time; sorted by action or person it is one list.</summary>
    public bool GroupByDay => (Sort?.Trim().ToLowerInvariant() ?? string.Empty) is "" or "date_desc" or "date";

    /// <summary>The entries of the page under the day they happened on (local time), in the order of the page.</summary>
    public IReadOnlyList<FeedDay> Days => GroupDays(Entries, DateTime.Now.Date);

    /// <summary>The group overview, the way back from an empty log.</summary>
    public string GroupUrl => "/Groups/Details?groupId=" + GroupId.ToString(CultureInfo.InvariantCulture);

    /// <summary>The log without any tool (the reset of the empty state).</summary>
    public string ResetUrl => "/Groups/History?groupId=" + GroupId.ToString(CultureInfo.InvariantCulture);

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (GroupId <= 0)
        {
            return RedirectToPage("/Groups/Index");
        }

        if (!await currentUser.CanViewGroupAsync(GroupId, cancellationToken))
        {
            return Forbid();
        }

        var group = await groups.GetGroupAsync(GroupId, cancellationToken);
        if (group is null)
        {
            return NotFound();
        }

        Group = group;

        // "Alle" of the Filter dialog (filter=all), an old link of the pill (filter=joins) or an unknown type: the address that
        // names the type the way the toolbar counts it, so the Filter button, the chip and the radios say the same.
        if (NormalizedFilterUrl() is { } normalized)
        {
            return Redirect(normalized);
        }

        CanManage = await currentUser.CanManageGroupAsync(GroupId, cancellationToken);

        await LoadResultAsync(cancellationToken);
        await BuildOptionsAsync(cancellationToken);
        await ApplyLayoutAsync(cancellationToken);

        return Page();
    }

    /// <summary>Url of the feed with this type, keeping every other active filter.</summary>
    public string BuildFilterUrl(string filter)
        => "/Groups/History?" + string.Join('&', BuildQueryParts(filter));

    /// <summary>
    /// The address with the type as the toolbar counts it, or null when <c>?filter=</c> already is one: none for all, members for
    /// the former joins. The page stays the same.
    /// </summary>
    public string? NormalizedFilterUrl()
    {
        if (string.IsNullOrEmpty(Filter) || Filter is FilterExpenses or FilterPayments or FilterMembers)
        {
            return null;
        }

        var url = BuildFilterUrl(ActiveFilter);
        return PageNumber > 1 ? url + "&page=" + PageNumber.ToString(CultureInfo.InvariantCulture) : url;
    }

    /// <summary>Url template for ms-pagination, keeps all active filters.</summary>
    public string BuildPageUrl()
    {
        var parts = BuildQueryParts(ActiveFilter);
        parts.Add("page={0}");
        return "/Groups/History?" + string.Join('&', parts);
    }

    /// <summary>Utc timestamp of the record as local time of the server.</summary>
    public static DateTime ToLocal(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    /// <summary>Relative timestamp like the mockup: "Heute, 14:30" or "17. Mai 2024".</summary>
    public static string RelativeTime(DateTime utc)
    {
        var local = ToLocal(utc);
        var today = DateTime.Now.Date;
        var time = local.ToString("HH:mm", CultureInfo.InvariantCulture);

        if (local.Date == today)
        {
            return "Heute, " + time;
        }

        if (local.Date == today.AddDays(-1))
        {
            return "Gestern, " + time;
        }

        return local.Day.ToString(CultureInfo.InvariantCulture)
            + ". " + MonthNames[local.Month - 1]
            + " " + local.Year.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Heading of a day of the feed: "Heute", "Gestern", "Montag, 23. November" (with the year when it is another one).</summary>
    public static string DayLabel(DateTime localDate, DateTime today)
    {
        var day = localDate.Date;

        if (day == today.Date)
        {
            return "Heute";
        }

        if (day == today.Date.AddDays(-1))
        {
            return "Gestern";
        }

        var label = DayNames[(int)day.DayOfWeek] + ", "
            + day.Day.ToString(CultureInfo.InvariantCulture) + ". " + MonthNames[day.Month - 1];

        return day.Year == today.Year ? label : label + " " + day.Year.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The time of an entry in the feed: "14:30" under a day, the full <see cref="RelativeTime"/> in a list that is not grouped.</summary>
    public string FeedTime(DateTime utc)
        => GroupByDay ? ToLocal(utc).ToString("HH:mm", CultureInfo.InvariantCulture) : RelativeTime(utc);

    /// <summary>Machine readable time of an entry (the <c>datetime</c> of <c>time</c>).</summary>
    public static string IsoTime(DateTime utc)
        => ToLocal(utc).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    /// <summary>Puts the entries under the local day they happened on, keeping their order (newest or oldest first).</summary>
    public static IReadOnlyList<FeedDay> GroupDays(IEnumerable<HistoryEntry> entries, DateTime today)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var days = new List<(DateTime Date, List<HistoryEntry> Entries)>();

        foreach (var entry in entries)
        {
            var date = ToLocal(entry.CreateDate).Date;

            if (days.Count == 0 || days[^1].Date != date)
            {
                days.Add((date, []));
            }

            days[^1].Entries.Add(entry);
        }

        return [.. days.Select(day => new FeedDay(day.Date, DayLabel(day.Date, today), day.Entries))];
    }

    /// <summary>
    /// The second line of a feed entry: the quoted subject („Pizza am Strand“), else the summary when it says more than
    /// the sentence ("Einladung per Link wurde aktiviert."). Null when it would only repeat the person or the amount.
    /// </summary>
    public static string? FeedDetail(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var title = FeedTitle(entry);

        if (title is not null)
        {
            return string.Equals(title, ActorName(entry), StringComparison.OrdinalIgnoreCase) ? null : "„" + title + "“";
        }

        var summary = entry.Summary?.Trim();

        if (string.IsNullOrEmpty(summary))
        {
            return null;
        }

        if (FeedAmount(entry) is not null)
        {
            // "Ausgleichszahlung von Anna an Ben über 12.50 EUR verbucht." keeps who paid whom; "Zahlung über …" says nothing more.
            var cut = summary.IndexOf(" über ", StringComparison.Ordinal);
            var head = cut > 0 ? summary[..cut] : summary;
            return head.Contains(' ', StringComparison.Ordinal) ? head : null;
        }

        return summary;
    }

    /// <summary>German label of an action constant (drives the toolbar dropdown).</summary>
    public static string ActionLabel(string? action) => action switch
    {
        HistoryService.Actions.Created => "Erstellt",
        HistoryService.Actions.Updated => "Geändert",
        HistoryService.Actions.Deleted => "Gelöscht",
        HistoryService.Actions.Joined => "Beigetreten",
        HistoryService.Actions.Left => "Verlassen",
        HistoryService.Actions.Merged => "Zusammengeführt",
        HistoryService.Actions.Uploaded => "Hochgeladen",
        HistoryService.Actions.Settled => "Ausgeglichen",
        HistoryService.Actions.SignedIn => "Angemeldet",
        HistoryService.Actions.SignedOut => "Abgemeldet",
        null or "" => "Aktion",
        _ => action
    };

    /// <summary>German label of an entity type constant.</summary>
    public static string EntityLabel(string? entityType) => entityType switch
    {
        HistoryService.EntityTypes.Group => "Gruppe",
        HistoryService.EntityTypes.GroupMember => "Mitglied",
        HistoryService.EntityTypes.Expense => "Ausgabe",
        HistoryService.EntityTypes.Payment => "Zahlung",
        HistoryService.EntityTypes.Receipt => "Beleg",
        HistoryService.EntityTypes.User => "Benutzer",
        null or "" => "Eintrag",
        _ => entityType
    };

    /// <summary>Display name of the acting user, "System" for service jobs.</summary>
    public static string ActorName(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return string.IsNullOrWhiteSpace(entry.User?.DisplayName) ? "System" : entry.User!.DisplayName;
    }

    /// <summary>The sentence after the bold actor name, e.g. "hat eine Ausgabe hinzugefügt".</summary>
    public static string FeedSentence(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return (entry.EntityType, entry.Action) switch
        {
            (HistoryService.EntityTypes.Expense, HistoryService.Actions.Created) => "hat eine Ausgabe hinzugefügt",
            (HistoryService.EntityTypes.Expense, HistoryService.Actions.Updated) => "hat eine Ausgabe bearbeitet",
            (HistoryService.EntityTypes.Expense, HistoryService.Actions.Deleted) => "hat eine Ausgabe gelöscht",
            (HistoryService.EntityTypes.Payment, HistoryService.Actions.Settled) => "hat den Saldo ausgeglichen",
            (HistoryService.EntityTypes.Payment, HistoryService.Actions.Created) => "hat eine Zahlung hinzugefügt",
            (HistoryService.EntityTypes.Payment, HistoryService.Actions.Updated) => "hat eine Zahlung bearbeitet",
            (HistoryService.EntityTypes.Payment, HistoryService.Actions.Deleted) => "hat eine Zahlung gelöscht",
            (HistoryService.EntityTypes.GroupMember, HistoryService.Actions.Joined) => "ist der Gruppe beigetreten",
            (HistoryService.EntityTypes.GroupMember, HistoryService.Actions.Left) => "hat die Gruppe verlassen",
            (HistoryService.EntityTypes.GroupMember, _) => "hat ein Mitglied aktualisiert",
            (HistoryService.EntityTypes.Group, HistoryService.Actions.Created) => "hat die Gruppe erstellt",
            (HistoryService.EntityTypes.Group, HistoryService.Actions.Updated) => "hat die Gruppe bearbeitet",
            (HistoryService.EntityTypes.Group, HistoryService.Actions.Deleted) => "hat die Gruppe gelöscht",
            (HistoryService.EntityTypes.Receipt, HistoryService.Actions.Uploaded) => "hat einen Beleg hochgeladen",
            (HistoryService.EntityTypes.Receipt, HistoryService.Actions.Deleted) => "hat einen Beleg gelöscht",
            _ => "hat " + EntityLabel(entry.EntityType) + " geändert"
        };
    }

    /// <summary>Bold title line of the feed entry (the quoted subject) or null.</summary>
    public static string? FeedTitle(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var summary = entry.Summary;
        if (string.IsNullOrEmpty(summary))
        {
            return null;
        }

        var open = summary.IndexOf('"');
        if (open < 0)
        {
            return null;
        }

        var close = summary.IndexOf('"', open + 1);
        if (close <= open)
        {
            return null;
        }

        var title = summary[(open + 1)..close].Trim();
        return string.IsNullOrEmpty(title) ? null : title;
    }

    /// <summary>
    /// Icon for entries the mockup shows without an avatar (balance settlement,
    /// membership); null means "render the actor's avatar instead".
    /// </summary>
    public static string? FeedIcon(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return (entry.EntityType, entry.Action) switch
        {
            (HistoryService.EntityTypes.Payment, HistoryService.Actions.Settled) => "balance",
            (HistoryService.EntityTypes.GroupMember, HistoryService.Actions.Joined) => "users",
            (HistoryService.EntityTypes.GroupMember, HistoryService.Actions.Left) => "logout",
            _ => null
        };
    }

    /// <summary>
    /// Amount + currency parsed out of the summary (the entry itself stores no
    /// cents), so <c>ms-money</c> can render it in the usual German style. Null
    /// when the entry carries no amount.
    /// </summary>
    public static FeedMoney? FeedAmount(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var summary = entry.Summary;
        if (string.IsNullOrEmpty(summary))
        {
            return null;
        }

        // Amount bearing summaries read "… über <amount> <currency> wurde …" or
        // "… über <amount> <currency> verbucht." — grab what sits between them.
        const string marker = "über ";
        var start = summary.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        start += marker.Length;
        var rest = summary[start..];

        var end = rest.Length;
        var stopWrote = rest.IndexOf(" wurde", StringComparison.Ordinal);
        var stopSettled = rest.IndexOf(" verbucht", StringComparison.Ordinal);
        if (stopWrote >= 0)
        {
            end = Math.Min(end, stopWrote);
        }

        if (stopSettled >= 0)
        {
            end = Math.Min(end, stopSettled);
        }

        if (end == rest.Length)
        {
            // Neither marker is present, so this is not an amount bearing summary.
            return null;
        }

        var token = rest[..end].Trim();
        var space = token.LastIndexOf(' ');
        if (space <= 0)
        {
            return null;
        }

        var numberText = token[..space].Trim();
        var currency = token[(space + 1)..].Trim().TrimEnd('.');
        if (currency.Length == 0)
        {
            currency = "EUR";
        }

        // A German formatted amount always carries the decimal comma (N2); the
        // settlement summary uses the invariant dot instead, so switch on that.
        var culture = numberText.Contains(',')
            ? CultureInfo.GetCultureInfo("de-DE")
            : CultureInfo.InvariantCulture;

        if (!decimal.TryParse(numberText, NumberStyles.Number, culture, out var value))
        {
            return null;
        }

        var cents = (long)Math.Round(value * 100m, MidpointRounding.AwayFromZero);
        return new FeedMoney(cents, currency);
    }

    private List<string> BuildQueryParts(string filter)
    {
        var parts = new List<string>
        {
            "groupId=" + GroupId.ToString(CultureInfo.InvariantCulture)
        };

        if (!string.IsNullOrWhiteSpace(Search))
        {
            parts.Add("search=" + Uri.EscapeDataString(Search));
        }

        if (!string.IsNullOrWhiteSpace(ActionFilter))
        {
            parts.Add("action=" + Uri.EscapeDataString(ActionFilter));
        }

        if (FromDate.HasValue)
        {
            parts.Add("fromDate=" + FromDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (ToDate.HasValue)
        {
            parts.Add("toDate=" + ToDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrWhiteSpace(Sort))
        {
            parts.Add("sort=" + Uri.EscapeDataString(Sort));
        }

        if (!string.Equals(filter, FilterAll, StringComparison.Ordinal))
        {
            parts.Add("filter=" + Uri.EscapeDataString(filter));
        }

        return parts;
    }

    private async Task LoadResultAsync(CancellationToken cancellationToken)
    {
        var (search, action) = ResolveFilter();

        Result = await history.ListHistoryAsync(
            GroupId,
            search,
            action,
            PageNumber,
            PageSizeValue,
            ToUtcStart(FromDate),
            ToUtcEnd(ToDate),
            Sort,
            cancellationToken);
    }

    /// <summary>
    /// Maps the active type onto the existing service parameters. A type
    /// only fills the search the toolbar left empty, so an explicit search from
    /// the toolbar always wins. The service already treats <c>search</c> as a
    /// match against the entity type, which is exactly what the types
    /// "Ausgaben", "Zahlungen" and "Mitglieder" need.
    /// </summary>
    private (string? Search, string? Action) ResolveFilter()
    {
        var search = Search;
        var action = ActionFilter;

        switch (ActiveFilter)
        {
            case FilterExpenses:
                if (string.IsNullOrWhiteSpace(search))
                {
                    search = HistoryService.EntityTypes.Expense;
                }

                break;
            case FilterPayments:
                if (string.IsNullOrWhiteSpace(search))
                {
                    search = HistoryService.EntityTypes.Payment;
                }

                break;
            case FilterMembers:
                if (string.IsNullOrWhiteSpace(search))
                {
                    search = HistoryService.EntityTypes.GroupMember;
                }

                break;
        }

        return (search, action);
    }

    /// <summary>Start of the local day as utc, the service filters on utc.</summary>
    private static DateTime? ToUtcStart(DateTime? localDate)
        => localDate is null
            ? null
            : DateTime.SpecifyKind(localDate.Value.Date, DateTimeKind.Local).ToUniversalTime();

    /// <summary>End of the local day (inclusive) as utc.</summary>
    private static DateTime? ToUtcEnd(DateTime? localDate)
        => localDate is null
            ? null
            : DateTime.SpecifyKind(localDate.Value.Date.AddDays(1), DateTimeKind.Local)
                .ToUniversalTime()
                .AddTicks(-1);

    private async Task BuildOptionsAsync(CancellationToken cancellationToken)
    {
        AddType(FilterAll, "Alle");
        AddType(FilterExpenses, "Ausgaben");
        AddType(FilterPayments, "Zahlungen");
        AddType(FilterMembers, "Mitglieder");

        var actions = await history.ListActionsAsync(GroupId, cancellationToken);

        foreach (var action in actions)
        {
            ActionOptions.Add(new SelectListItem
            {
                Value = action,
                Text = ActionLabel(action),
                Selected = string.Equals(ActionFilter, action, StringComparison.OrdinalIgnoreCase)
            });
        }

        var currentSort = string.IsNullOrWhiteSpace(Sort) ? "date_desc" : Sort!;

        AddSort(currentSort, "date_desc", "Zeitpunkt (neueste zuerst)");
        AddSort(currentSort, "date", "Zeitpunkt (älteste zuerst)");
        AddSort(currentSort, "action", "Aktion (A-Z)");
        AddSort(currentSort, "action_desc", "Aktion (Z-A)");
        AddSort(currentSort, "user", "Person (A-Z)");
        AddSort(currentSort, "user_desc", "Person (Z-A)");
    }

    private void AddType(string value, string text)
    {
        TypeOptions.Add(new SelectListItem
        {
            Value = value,
            Text = text,
            Selected = string.Equals(ActiveFilter, value, StringComparison.Ordinal)
        });
    }

    private void AddSort(string currentSort, string value, string text)
    {
        SortOptions.Add(new SelectListItem
        {
            Value = value,
            Text = text,
            Selected = string.Equals(currentSort, value, StringComparison.OrdinalIgnoreCase)
        });
    }

    private async Task ApplyLayoutAsync(CancellationToken cancellationToken)
    {
        this.SetTitle("Historie", Group.Name, "history");
        this.SetBreadcrumb(
            new BreadcrumbItem(Group.Name, "/Groups/Details?groupId=" + GroupId.ToString(CultureInfo.InvariantCulture)),
            new BreadcrumbItem("Historie"));

        var menu = await GroupMenu.BuildAsync(
            groups,
            currentUser,
            currentUser.RequireUserId(),
            cancellationToken);

        this.SetMenuGroups(menu, GroupId);
    }

    /// <summary>An amount recovered from a history summary.</summary>
    /// <param name="Cents">Value in cents for <c>ms-money</c>.</param>
    /// <param name="Currency">Iso currency code, EUR when unknown.</param>
    public sealed record FeedMoney(long Cents, string Currency);

    /// <summary>One day of the feed.</summary>
    /// <param name="Date">The local date.</param>
    /// <param name="Label">"Heute", "Gestern" or the weekday and date.</param>
    /// <param name="Entries">The entries of that day, in the order of the page.</param>
    public sealed record FeedDay(DateTime Date, string Label, IReadOnlyList<HistoryEntry> Entries);
}

using System.Globalization;
using System.Reflection;
using MatSplit.Web.Data;
using MatSplit.Web.Infrastructure;
using MatSplit.Web.Services;
using MatSplit.Web.Services.Models;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MatSplit.Web.Pages.Admin;

/// <summary>
/// Administration dashboard. Shows record counts of the important tables, the
/// size of the data volume and the running version.
/// </summary>
public sealed class IndexModel(
    AppDbContext db,
    MatSplitPaths paths,
    AppConfigService appConfig,
    GroupService groups,
    CurrentUserService currentUser,
    IWebHostEnvironment environment) : PageModel
{
    private static readonly NumberFormatInfo GermanNumbers = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberGroupSizes = [3],
        NumberDecimalDigits = 1
    };

    public int UserCount { get; private set; }

    public int AdminCount { get; private set; }

    public int AnonymousCount { get; private set; }

    public int DeletedUserCount { get; private set; }

    public int GroupCount { get; private set; }

    public int DeletedGroupCount { get; private set; }

    public int MembershipCount { get; private set; }

    public int ExpenseCount { get; private set; }

    public long ExpenseTotalCents { get; private set; }

    /// <summary>The expenses summed per currency, the default currency first (amounts of different currencies are never added up).</summary>
    public IReadOnlyList<CurrencyTotal> ExpenseTotals { get; private set; } = [];

    public int PaymentCount { get; private set; }

    public long PaymentTotalCents { get; private set; }

    /// <summary>The payments summed per currency of their group, the default currency first.</summary>
    public IReadOnlyList<CurrencyTotal> PaymentTotals { get; private set; } = [];

    public int ActiveSessionCount { get; private set; }

    public int SessionCount { get; private set; }

    public int HistoryCount { get; private set; }

    public int ReceiptCount { get; private set; }

    public string ReceiptSizeText { get; private set; } = "0 B";

    public string DatabaseSizeText { get; private set; } = "0 B";

    /// <summary>Database and receipts together: what the data volume holds.</summary>
    public string StorageSizeText { get; private set; } = "0 B";

    public string DatabaseFile => paths.DatabaseFile;

    public string DataRoot => paths.DataRoot;

    public string EnvironmentName => environment.EnvironmentName;

    public string Version { get; private set; } = "0.0.0";

    public AppConfig Config { get; private set; } = new();

    /// <summary>The line under the number of users: "1 Admin · 2 Gäste".</summary>
    public string UserDeltaText =>
        Count(AdminCount, "Admin", "Admins") + " · " + Count(AnonymousCount, "Gast", "Gäste");

    /// <summary>The line under the expenses: "12 Ausgaben", plus what was spent in other currencies.</summary>
    public string ExpenseDeltaText => Count(ExpenseCount, "Ausgabe", "Ausgaben") + OtherCurrenciesText(ExpenseTotals);

    /// <summary>The line under the payments: "3 Zahlungen", plus what was paid in other currencies.</summary>
    public string PaymentDeltaText => Count(PaymentCount, "Zahlung", "Zahlungen") + OtherCurrenciesText(PaymentTotals);

    /// <summary>Deleted users and groups ("1 Benutzer · 1 Gruppe"), or null when nothing was deleted.</summary>
    public string? DeletedText => DeletedUserCount + DeletedGroupCount == 0
        ? null
        : Count(DeletedUserCount, "Benutzer", "Benutzer") + " · " + Count(DeletedGroupCount, "Gruppe", "Gruppen");

    /// <summary>The first total (the default currency, or what there is); zero in the default currency when nothing was booked.</summary>
    public CurrencyTotal MainTotal(IReadOnlyList<CurrencyTotal> totals) =>
        totals.Count > 0 ? totals[0] : new CurrencyTotal(Config.DefaultCurrency, 0L);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Config = await appConfig.GetAsync(cancellationToken);

        UserCount = await db.Users.CountAsync(x => x.UpdateState != UpdateState.Deleted, cancellationToken);
        AdminCount = await db.Users.CountAsync(
            x => x.UpdateState != UpdateState.Deleted && x.Role == UserRole.Admin, cancellationToken);
        AnonymousCount = await db.Users.CountAsync(
            x => x.UpdateState != UpdateState.Deleted && x.IsAnonymous, cancellationToken);
        DeletedUserCount = await db.Users.CountAsync(x => x.UpdateState == UpdateState.Deleted, cancellationToken);

        GroupCount = await db.Groups.CountAsync(x => x.UpdateState != UpdateState.Deleted, cancellationToken);
        DeletedGroupCount = await db.Groups.CountAsync(x => x.UpdateState == UpdateState.Deleted, cancellationToken);
        MembershipCount = await db.GroupMembers.CountAsync(x => x.UpdateState != UpdateState.Deleted, cancellationToken);

        var expenses = db.Expenses.Where(x => x.UpdateState != UpdateState.Deleted);
        ExpenseCount = await expenses.CountAsync(cancellationToken);
        ExpenseTotalCents = await expenses.SumAsync(x => (long?)x.AmountCents, cancellationToken) ?? 0L;
        ExpenseTotals = OrderTotals(await expenses
            .GroupBy(x => x.Currency)
            .Select(x => new CurrencyTotal(x.Key, x.Sum(e => e.AmountCents)))
            .ToListAsync(cancellationToken));

        var payments = db.Payments.Where(x => x.UpdateState != UpdateState.Deleted);
        PaymentCount = await payments.CountAsync(cancellationToken);
        PaymentTotalCents = await payments.SumAsync(x => (long?)x.AmountCents, cancellationToken) ?? 0L;
        PaymentTotals = OrderTotals(await payments
            .GroupBy(x => x.Group!.Currency)
            .Select(x => new CurrencyTotal(x.Key, x.Sum(p => p.AmountCents)))
            .ToListAsync(cancellationToken));

        var now = DateTime.UtcNow;
        SessionCount = await db.UserSessions.CountAsync(x => x.UpdateState != UpdateState.Deleted, cancellationToken);
        ActiveSessionCount = await db.UserSessions.CountAsync(
            x => x.UpdateState != UpdateState.Deleted && x.ExpiresUtc > now, cancellationToken);

        HistoryCount = await db.HistoryEntries.CountAsync(cancellationToken);
        ReceiptCount = await db.Receipts.CountAsync(x => x.UpdateState != UpdateState.Deleted, cancellationToken);

        var databaseBytes = MeasureDatabase();
        var receiptBytes = MeasureDirectory(paths.ReceiptsDirectory);
        DatabaseSizeText = FormatBytes(databaseBytes);
        ReceiptSizeText = FormatBytes(receiptBytes);
        StorageSizeText = FormatBytes(databaseBytes + receiptBytes);
        Version = ResolveVersion();

        var myGroups = await groups.ListGroupsForUserAsync(currentUser.RequireUserId(), cancellationToken: cancellationToken);
        this.SetMenuGroups(myGroups.Select(x => new MenuGroupEntry(x.Id, x.Name)));
        this.SetTitle("Administration", "Systemübersicht und Kennzahlen", "admin");
        this.SetBreadcrumb(new BreadcrumbItem("Administration"));
    }

    /// <summary>"1 Gast", "2 Gäste", "1.204 Ausgaben".</summary>
    public static string Count(int count, string one, string many) =>
        MsHtml.FormatCount(count) + " " + (count == 1 ? one : many);

    /// <summary>The default currency first, then the larger totals.</summary>
    private List<CurrencyTotal> OrderTotals(IEnumerable<CurrencyTotal> totals) => totals
        .Where(x => x.Cents != 0)
        .OrderByDescending(x => string.Equals(x.Currency, Config.DefaultCurrency, StringComparison.OrdinalIgnoreCase))
        .ThenByDescending(x => x.Cents)
        .ToList();

    /// <summary>" · + 3.120,40 CHF" for a second currency, " · + 2 Währungen" for more.</summary>
    private static string OtherCurrenciesText(IReadOnlyList<CurrencyTotal> totals) => totals.Count switch
    {
        <= 1 => string.Empty,
        2 => " · + " + MsHtml.FormatMoney(totals[1].Cents, totals[1].Currency),
        _ => " · + " + (totals.Count - 1).ToString(CultureInfo.InvariantCulture) + " Währungen"
    };

    /// <summary>Size of the SQLite file including its write ahead log.</summary>
    private long MeasureDatabase()
    {
        var total = 0L;

        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            total += FileLength(paths.DatabaseFile + suffix);
        }

        return total;
    }

    private static long FileLength(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? info.Length : 0L;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0L;
        }
    }

    private static long MeasureDirectory(string path)
    {
        if (!Directory.Exists(path))
        {
            return 0L;
        }

        var total = 0L;

        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                total += FileLength(file);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return total;
        }

        return total;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024L)
        {
            return bytes.ToString("N0", GermanNumbers) + " B";
        }

        var value = bytes / 1024d;

        if (value < 1024d)
        {
            return value.ToString("N1", GermanNumbers) + " KB";
        }

        value /= 1024d;

        if (value < 1024d)
        {
            return value.ToString("N1", GermanNumbers) + " MB";
        }

        value /= 1024d;
        return value.ToString("N1", GermanNumbers) + " GB";
    }

    private static string ResolveVersion()
    {
        var assembly = typeof(IndexModel).Assembly;

        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus > 0 ? informational[..plus] : informational;
        }

        return assembly.GetName().Version?.ToString() ?? "0.0.0";
    }

    /// <summary>A sum of amounts in one currency.</summary>
    public sealed record CurrencyTotal(string Currency, long Cents);
}

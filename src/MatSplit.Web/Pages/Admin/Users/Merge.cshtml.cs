using System.Globalization;
using MatSplit.Web.Data;
using MatSplit.Web.Services;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MatSplit.Web.Pages.Admin.Users;

/// <summary>
/// Merges a duplicated account into the surviving one (the "Horst / Horsti"
/// case). Reachable from the member list of a group as
/// /Admin/Users/Merge?sourceId=..&amp;targetId=..
/// </summary>
public sealed class MergeModel(
    AppDbContext db,
    UserService users,
    GroupService groups,
    AppConfigService appConfig,
    CurrentUserService currentUser) : PageModel
{
    /// <summary>Entries per page of the account search (<see cref="OnGetUsersAsync"/>).</summary>
    public const int SearchPageSize = 20;

    /// <summary>The value of <c>pick</c> with which the source picker asks for accounts (the own account is left out).</summary>
    public const string PickSource = "source";

    /// <summary>The value of <c>pick</c> with which the target picker asks for accounts.</summary>
    public const string PickTarget = "target";

    [BindProperty(SupportsGet = true)]
    public long? SourceId { get; set; }

    [BindProperty(SupportsGet = true)]
    public long? TargetId { get; set; }

    /// <summary>The chosen source as the only option of its picker (the others are searched on the server, FORM-25).</summary>
    public IReadOnlyList<SelectListItem> SourceOptions { get; private set; } = [];

    /// <summary>The chosen target as the only option of its picker.</summary>
    public IReadOnlyList<SelectListItem> TargetOptions { get; private set; } = [];

    /// <summary>The chosen source with its e-mail as description, for the picker.</summary>
    public IReadOnlyList<MsChoice> SourceChoices { get; private set; } = [];

    /// <summary>The chosen target with its e-mail as description, for the picker.</summary>
    public IReadOnlyList<MsChoice> TargetChoices { get; private set; } = [];

    public MergePreview? Source { get; private set; }

    public MergePreview? Target { get; private set; }

    public string? Problem { get; private set; }

    public string Currency => appConfig.Current.DefaultCurrency;

    public bool CanMerge => Source is not null && Target is not null && Problem is null;

    /// <summary>The step of the bar: 1 choose the accounts, 2 check the preview (and merge); 3 is the confirmation dialog.</summary>
    public int Step => CanMerge ? 2 : 1;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    /// <summary>
    /// The accounts the pickers offer (FORM-25): GET ?handler=Users&amp;pick=source|target&amp;q=text&amp;page=n answers
    /// { items: [ { value, name, description } ], more, total }. Only active accounts that were not merged, searched by name
    /// and e-mail; the source leaves out the own account and the chosen target, the target the chosen source. The merge
    /// itself checks both again. Administrators only, like the whole folder.
    /// </summary>
    public async Task<IActionResult> OnGetUsersAsync(string? q, string? pick, CancellationToken cancellationToken)
    {
        var page = MsPaging.ReadPageNumber(Request);
        var query = db.Users
            .AsNoTracking()
            .Where(x => x.UpdateState != UpdateState.Deleted && x.MergedIntoUserId == null);

        if (string.Equals(pick, PickSource, StringComparison.OrdinalIgnoreCase))
        {
            var self = currentUser.UserId ?? 0L;
            var target = TargetId ?? 0L;
            query = query.Where(x => x.Id != self && x.Id != target);
        }
        else if (string.Equals(pick, PickTarget, StringComparison.OrdinalIgnoreCase))
        {
            var source = SourceId ?? 0L;
            query = query.Where(x => x.Id != source);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = "%" + q.Trim() + "%";
            query = query.Where(x => EF.Functions.Like(x.DisplayName, term) || (x.Email != null && EF.Functions.Like(x.Email, term)));
        }

        var total = await query.CountAsync(cancellationToken);

        var found = await query
            .OrderBy(x => EF.Functions.Collate(x.DisplayName, "NOCASE"))
            .ThenBy(x => x.Id)
            .Skip((page - 1) * SearchPageSize)
            .Take(SearchPageSize)
            .Select(x => new
            {
                x.Id,
                x.DisplayName,
                x.Email,
                x.IsAnonymous,
                Groups = db.GroupMembers.Count(m => m.UserId == x.Id && m.UpdateState != UpdateState.Deleted)
            })
            .ToListAsync(cancellationToken);

        var items = found
            .Select(x => new
            {
                value = x.Id.ToString(CultureInfo.InvariantCulture),
                name = x.DisplayName,
                description = Describe(x.Email, x.IsAnonymous, x.Groups)
            })
            .ToList();

        return new JsonResult(new { items, more = page * SearchPageSize < total, total });
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);

        if (!CanMerge)
        {
            this.FlashError(Problem ?? "Bitte Quelle und Ziel auswählen.");
            return Page();
        }

        var result = await users.MergeUsersAsync(SourceId!.Value, TargetId!.Value, cancellationToken);

        if (result.IsFailure)
        {
            this.FlashError(result.Error!);
            return Page();
        }

        this.Flash($"„{Source!.DisplayName}“ wurde in „{Target!.DisplayName}“ zusammengeführt.");
        return RedirectToPage("./Index");
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (SourceId is > 0)
        {
            Source = await BuildPreviewAsync(SourceId.Value, cancellationToken);
        }

        if (TargetId is > 0)
        {
            Target = await BuildPreviewAsync(TargetId.Value, cancellationToken);
        }

        // Only the chosen accounts are in the page; the pickers ask the server for the others.
        SourceChoices = Choice(Source);
        TargetChoices = Choice(Target);
        SourceOptions = Options(Source);
        TargetOptions = Options(Target);

        Problem = ResolveProblem();

        var myGroups = await groups.ListGroupsForUserAsync(currentUser.RequireUserId(), cancellationToken: cancellationToken);
        this.SetMenuGroups(myGroups.Select(x => new MenuGroupEntry(x.Id, x.Name)));
        this.SetTitle("Benutzer zusammenführen", "Doppelte Konten zu einem verschmelzen", "merge");
        this.SetBreadcrumb(
            new BreadcrumbItem("Administration", "/Admin"),
            new BreadcrumbItem("Benutzer", "/Admin/Users"),
            new BreadcrumbItem("Zusammenführen"));
    }

    private static IReadOnlyList<MsChoice> Choice(MergePreview? preview) => preview is null
        ? []
        : [new MsChoice(preview.UserId.ToString(CultureInfo.InvariantCulture), preview.DisplayName, Describe(preview.Email, preview.IsAnonymous, preview.GroupCount))];

    private static IReadOnlyList<SelectListItem> Options(MergePreview? preview) => preview is null
        ? []
        : [new SelectListItem(preview.DisplayName, preview.UserId.ToString(CultureInfo.InvariantCulture), true)];

    private string? ResolveProblem()
    {
        if (SourceId is null or 0 || TargetId is null or 0)
        {
            return null;
        }

        if (SourceId == TargetId)
        {
            return "Quelle und Ziel dürfen nicht identisch sein.";
        }

        if (Source is null)
        {
            return "Der Quell-Benutzer wurde nicht gefunden.";
        }

        if (Target is null)
        {
            return "Der Ziel-Benutzer wurde nicht gefunden.";
        }

        if (SourceId == currentUser.UserId)
        {
            return "Das eigene Konto kann nicht als Quelle verwendet werden.";
        }

        return null;
    }

    private async Task<MergePreview?> BuildPreviewAsync(long userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);

        // A merged account is deleted, so GetByIdAsync does not find it; the check stays explicit for the posted ids.
        if (user is null || user.MergedIntoUserId is not null)
        {
            return null;
        }

        var groupNames = await db.GroupMembers
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.UpdateState != UpdateState.Deleted)
            .OrderBy(x => x.Group!.Name)
            .Select(x => x.Group!.Name)
            .ToListAsync(cancellationToken);

        var expenseCount = await db.Expenses.CountAsync(
            x => x.PaidByUserId == userId && x.UpdateState != UpdateState.Deleted, cancellationToken);

        var shareCount = await db.ExpenseShares.CountAsync(
            x => x.UserId == userId && x.UpdateState != UpdateState.Deleted, cancellationToken);

        var paymentCount = await db.Payments.CountAsync(
            x => (x.FromUserId == userId || x.ToUserId == userId) && x.UpdateState != UpdateState.Deleted,
            cancellationToken);

        var expenseTotalCents = await db.Expenses
            .Where(x => x.PaidByUserId == userId && x.UpdateState != UpdateState.Deleted)
            .SumAsync(x => (long?)x.AmountCents, cancellationToken) ?? 0L;

        return new MergePreview
        {
            UserId = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email,
            Role = user.Role,
            IsAnonymous = user.IsAnonymous,
            PayPalAddress = user.PayPalAddress,
            GroupNames = groupNames,
            ExpenseCount = expenseCount,
            ExpenseTotalCents = expenseTotalCents,
            ShareCount = shareCount,
            PaymentCount = paymentCount
        };
    }

    /// <summary>The line under a name in the picker: the e-mail or the kind of account, and the number of groups.</summary>
    private static string Describe(string? email, bool isAnonymous, int groupCount)
    {
        var who = !string.IsNullOrWhiteSpace(email) ? email! : isAnonymous ? "Gast ohne Anmeldung" : "Keine E-Mail-Adresse";
        return who + " · " + groupCount.ToString(CultureInfo.InvariantCulture) + (groupCount == 1 ? " Gruppe" : " Gruppen");
    }

    /// <summary>Everything that would move during a merge.</summary>
    public sealed class MergePreview
    {
        public long UserId { get; init; }

        public string DisplayName { get; init; } = string.Empty;

        public string? Email { get; init; }

        public UserRole Role { get; init; }

        public bool IsAnonymous { get; init; }

        public string? PayPalAddress { get; init; }

        public IReadOnlyList<string> GroupNames { get; init; } = [];

        public int GroupCount => GroupNames.Count;

        public int ExpenseCount { get; init; }

        public long ExpenseTotalCents { get; init; }

        public int ShareCount { get; init; }

        public int PaymentCount { get; init; }

        public string RoleLabel => IndexModel.RoleText(Role);

        public string GroupsText => GroupNames.Count == 0 ? "–" : string.Join(", ", GroupNames);
    }
}

/// <summary>One account of the merge preview (<c>_MergePreviewCard</c>): what it holds and what happens to it.</summary>
public sealed record MergePreviewCard(
    string Id,
    MergeModel.MergePreview Account,
    string Subtitle,
    string Badge,
    string BadgeTone,
    string Currency)
{
    /// <summary>"1 Ausgabe", "3 Ausgaben".</summary>
    public static string Count(int count, string one, string many) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}

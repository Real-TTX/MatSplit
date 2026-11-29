using MatSplit.Web.Services;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MatSplit.Web.Pages.Groups.Expenses;

/// <summary>
/// "Neue Ausgabe" without a group (the quick action of the launcher in MatOS): an expense always belongs to a group, so this page asks for it.
/// With exactly one group of the user it goes straight to the expense editor of that group, with none it offers a new group, with several it
/// lists them. The groups are the ones the user is a member of, the same as "Meine Gruppen" and the menu.
/// </summary>
public sealed class NewModel(
    CurrentUserService currentUser,
    GroupService groups,
    BalanceService balances) : PageModel
{
    /// <summary>The groups the user can add the expense to, by name.</summary>
    public IReadOnlyList<GroupChoice> Choices { get; private set; } = [];

    /// <summary>False for link guests, who may not open groups of their own.</summary>
    public bool CanCreateGroup => currentUser.CanCreateGroup;

    /// <summary>The address of the expense editor for a new expense in <paramref name="groupId"/>.</summary>
    public static string EditorUrl(long groupId) => $"/Groups/Expenses/Edit?groupId={groupId}";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var mine = await groups.ListGroupsForUserAsync(userId, includeAll: false, cancellationToken);

        if (mine.Count == 1)
        {
            return Redirect(EditorUrl(mine[0].Id));
        }

        var choices = new List<GroupChoice>(mine.Count);
        foreach (var group in mine.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var members = await groups.ListMembersAsync(group.Id, cancellationToken);
            var balance = await balances.CalculateBalancesAsync(group.Id, cancellationToken);
            var own = balance.Balances.FirstOrDefault(b => b.UserId == userId)?.BalanceCents ?? 0;
            choices.Add(new GroupChoice(group.Id, group.Name, group.Currency, members.Count, own));
        }

        Choices = choices;

        var menu = await GroupMenu.BuildAsync(groups, currentUser, userId, cancellationToken);
        this.SetMenuGroups(menu);
        this.SetTitle("Neue Ausgabe", "Für welche Gruppe?", "expense");
        this.SetBreadcrumb(
            new BreadcrumbItem("Meine Gruppen", "/Groups"),
            new BreadcrumbItem("Neue Ausgabe"));

        return Page();
    }

    /// <summary>A group to choose.</summary>
    /// <param name="Id">The group.</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Currency">Its currency.</param>
    /// <param name="MemberCount">Its active members.</param>
    /// <param name="OwnBalanceCents">The saldo of the user in it (positive: gets money back).</param>
    public sealed record GroupChoice(long Id, string Name, string Currency, int MemberCount, long OwnBalanceCents);
}

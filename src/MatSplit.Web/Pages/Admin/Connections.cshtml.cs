using MatSplit.Web.Services;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MatSplit.Web.Pages.Admin;

/// <summary>
/// The Connections area of MatPlatform (<c>&lt;mat-connections /&gt;</c>): what MatSplit uses from other apps (the sign-in through MatIdentity) and
/// what it adds to the home screen of MatOS. Administrators only (the <c>/Admin</c> folder and <c>ConnectionsAccess</c> in Program.cs).
/// </summary>
public sealed class ConnectionsModel(GroupService groups, CurrentUserService currentUser) : PageModel
{
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var myGroups = await groups.ListGroupsForUserAsync(currentUser.RequireUserId(), cancellationToken: cancellationToken);
        this.SetMenuGroups(myGroups.Select(x => new MenuGroupEntry(x.Id, x.Name)));
        this.SetTitle("Verbindungen", "Was MatSplit von anderen Apps nutzt und dem Home-Screen beiträgt", "plug");
        this.SetBreadcrumb(
            new BreadcrumbItem("Administration", "/Admin"),
            new BreadcrumbItem("Verbindungen"));
    }
}

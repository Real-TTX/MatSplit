using MatPlatform;
using MatSplit.Web.Services;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MatSplit.Web.Pages.Account;

/// <summary>
/// Confirms and performs the sign out. The confirmation step keeps the sign out
/// a POST (no CSRF driven logout through a prefetched link) and is the last
/// chance to warn link guests that their account is only reachable through the
/// invite link. After a sign-in through MatIdentity the session there ends too.
/// Like the sign-in it is a page without a menu: one card, one question.
/// </summary>
public class LogoutModel(
    CurrentUserService currentUser,
    HistoryService history,
    MatPlatformSettings platform) : PageModel
{
    /// <summary>Name shown in the confirmation text.</summary>
    public string DisplayName { get; private set; } = "Gast";

    /// <summary>True for link guests without password.</summary>
    public bool IsAnonymousUser { get; private set; }

    public IActionResult OnGet()
    {
        if (!currentUser.IsAuthenticated)
        {
            return RedirectToPage("/Account/Login");
        }

        PreparePage();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated)
        {
            return RedirectToPage("/Account/Login");
        }

        var userId = currentUser.UserId;
        var name = currentUser.DisplayName;

        await history.LogAsync(
            null,
            userId,
            HistoryService.EntityTypes.User,
            userId,
            HistoryService.Actions.SignedOut,
            $"\"{name}\" hat sich abgemeldet.",
            cancellationToken: cancellationToken);

        // Read before the local sign-out removes the cookie: only a sign-in through MatIdentity carries it.
        var identityToken = platform.IdentityEnabled ? await currentUser.GetIdentityTokenAsync() : null;

        await currentUser.SignOutAsync(cancellationToken);

        if (identityToken is not null)
        {
            // Then at MatIdentity as well; it sends the browser back to /signout-callback-oidc.
            return MatIdentitySignIn.SignOutAtIdentity(HttpContext, identityToken);
        }

        this.Flash("Du bist jetzt abgemeldet.");
        return RedirectToPage("/Account/Login");
    }

    private void PreparePage()
    {
        DisplayName = currentUser.DisplayName;
        IsAnonymousUser = currentUser.IsAnonymousUser;

        this.SetTitle("Abmelden", $"Angemeldet als {DisplayName}");
        ViewData[LayoutKeys.HideMenu] = true;
    }
}

using System.ComponentModel.DataAnnotations;
using MatPlatform;
using MatSplit.Web.Data.Entities;
using MatSplit.Web.Infrastructure;
using MatSplit.Web.Services;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MatSplit.Web.Pages.Groups;

/// <summary>
/// Create (no id) and edit (?id=...) a group on one page, plus the soft delete
/// handler. A new group is set up in a wizard (FORM-26: group, currency, members
/// without an account, invite link); editing is a plain form in sections. The
/// invite options are only shown when link invites are switched on (progressive
/// disclosure).
/// </summary>
public class EditModel(
    CurrentUserService currentUser,
    GroupService groups,
    UserService users,
    HistoryService history,
    AppConfigService appConfig,
    MatPlatformSettings platform) : PageModel
{
    /// <summary>Most names the members step of the wizard takes at once.</summary>
    public const int MaxNewMembers = 30;

    /// <summary>Longest name of a member without an account (as on the member page).</summary>
    public const int MaxMemberNameLength = 200;

    private static readonly string[] KnownCurrencies =
        ["EUR", "CHF", "USD", "GBP", "DKK", "SEK", "NOK", "PLN", "CZK", "HUF"];

    /// <summary>German names of the currencies in the list, shown next to the code.</summary>
    private static readonly Dictionary<string, string> CurrencyNames = new(StringComparer.Ordinal)
    {
        ["EUR"] = "Euro",
        ["CHF"] = "Schweizer Franken",
        ["USD"] = "US-Dollar",
        ["GBP"] = "Britisches Pfund",
        ["DKK"] = "Dänische Krone",
        ["SEK"] = "Schwedische Krone",
        ["NOK"] = "Norwegische Krone",
        ["PLN"] = "Polnischer Złoty",
        ["CZK"] = "Tschechische Krone",
        ["HUF"] = "Ungarischer Forint"
    };

    /// <summary>Group id, missing or 0 means "new group".</summary>
    [BindProperty(SupportsGet = true)]
    public long? Id { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsNew => (Id ?? 0) <= 0;

    /// <summary>Absolute invite url, only set for an existing group.</summary>
    public string? InviteUrl { get; private set; }

    /// <summary>Read-only creation timestamp shown on the manage page.</summary>
    public string? CreatedDisplay { get; private set; }

    /// <summary>Read-only last-change timestamp, null when never changed.</summary>
    public string? UpdatedDisplay { get; private set; }

    public IReadOnlyList<SelectListItem> CurrencyOptions { get; private set; } = [];

    /// <summary>Name of the person who sets the group up; the members step shows them as already in.</summary>
    public string CurrentUserName => currentUser.DisplayName;

    /// <summary>False when link invites are switched off for the whole installation.</summary>
    public bool AllowAnonymousJoin => appConfig.Current.AllowAnonymousJoin;

    /// <summary>The share page of the edited group (copy, messengers, read-only link).</summary>
    public string ShareUrl => $"/Groups/Share?groupId={Id}";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // Link guests join by invite and may not open groups of their own.
        if (IsNew && !currentUser.CanCreateGroup)
        {
            return Forbid();
        }

        await PrepareAsync(userId, cancellationToken);

        if (IsNew)
        {
            Input = new InputModel
            {
                Currency = appConfig.Current.DefaultCurrency,
                InviteEnabled = true
            };

            CurrencyOptions = BuildCurrencyOptions(Input.Currency);
            SetChrome(null);
            return Page();
        }

        var group = await groups.GetGroupAsync(Id!.Value, cancellationToken);

        if (group is null)
        {
            this.FlashError("Die Gruppe wurde nicht gefunden.");
            return RedirectToPage("./Index");
        }

        if (!await currentUser.CanManageGroupAsync(group.Id, cancellationToken))
        {
            return Forbid();
        }

        Input = new InputModel
        {
            Id = group.Id,
            Name = group.Name,
            Description = group.Description,
            Currency = group.Currency,
            InviteEnabled = group.InviteEnabled
        };

        CurrencyOptions = BuildCurrencyOptions(Input.Currency);
        InviteUrl = BuildInviteUrl(group);
        CreatedDisplay = IndexModel.FormatMoment(group.CreateDate);
        UpdatedDisplay = group.UpdateDate <= group.CreateDate ? null : IndexModel.FormatMoment(group.UpdateDate);
        SetChrome(group);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var groupId = Id ?? 0;

        // Link guests join by invite and may not open groups of their own.
        if (groupId <= 0 && !currentUser.CanCreateGroup)
        {
            return Forbid();
        }

        await PrepareAsync(userId, cancellationToken);
        CurrencyOptions = BuildCurrencyOptions(Input.Currency);

        Group? group = null;

        if (groupId > 0)
        {
            group = await groups.GetGroupAsync(groupId, cancellationToken);

            if (group is null)
            {
                this.FlashError("Die Gruppe wurde nicht gefunden.");
                return RedirectToPage("./Index");
            }

            if (!await currentUser.CanManageGroupAsync(groupId, cancellationToken))
            {
                return Forbid();
            }

            InviteUrl = BuildInviteUrl(group);
            CreatedDisplay = IndexModel.FormatMoment(group.CreateDate);
            UpdatedDisplay = group.UpdateDate <= group.CreateDate ? null : IndexModel.FormatMoment(group.UpdateDate);
        }

        // The members step of the wizard: names of people without an account. Only a new group takes them.
        var memberNames = group is null ? ParseMemberNames(Input.MemberNames) : [];

        if (memberNames.Count > MaxNewMembers)
        {
            ModelState.AddModelError("Input.MemberNames", $"Höchstens {MaxNewMembers} Namen auf einmal – weitere fügst du danach unter Mitglieder hinzu.");
        }
        else if (memberNames.Any(static name => name.Length > MaxMemberNameLength))
        {
            ModelState.AddModelError("Input.MemberNames", $"Ein Name hat höchstens {MaxMemberNameLength} Zeichen.");
        }

        if (!ModelState.IsValid)
        {
            SetChrome(group);
            return Page();
        }

        if (group is null)
        {
            var created = await groups.CreateGroupAsync(
                Input.Name, Input.Description, Input.Currency, userId, cancellationToken);

            if (created.IsFailure)
            {
                ModelState.AddModelError(string.Empty, created.Error!);
                SetChrome(null);
                return Page();
            }

            var newGroup = created.Value;

            if (!Input.InviteEnabled)
            {
                await ApplyInviteEnabledAsync(newGroup.Id, false, userId, cancellationToken);
            }

            var added = await AddManagedMembersAsync(newGroup.Id, memberNames, cancellationToken);
            this.Flash(added switch
            {
                0 => $"Gruppe „{newGroup.Name}“ wurde angelegt.",
                1 => $"Gruppe „{newGroup.Name}“ wurde angelegt, 1 Mitglied ist dabei.",
                _ => $"Gruppe „{newGroup.Name}“ wurde angelegt, {added} Mitglieder sind dabei."
            });
            return RedirectToPage("./Details", new { groupId = newGroup.Id });
        }

        var updated = await groups.UpdateGroupAsync(
            group.Id, Input.Name, Input.Description, Input.Currency, cancellationToken);

        if (updated.IsFailure)
        {
            ModelState.AddModelError(string.Empty, updated.Error!);
            SetChrome(group);
            return Page();
        }

        if (group.InviteEnabled != Input.InviteEnabled)
        {
            await ApplyInviteEnabledAsync(group.Id, Input.InviteEnabled, userId, cancellationToken);
        }

        if (Input.InviteEnabled && Input.RegenerateInvite)
        {
            var regenerated = await groups.RegenerateInviteTokenAsync(group.Id, cancellationToken);

            if (regenerated.IsFailure)
            {
                ModelState.AddModelError(string.Empty, regenerated.Error!);
                SetChrome(group);
                return Page();
            }
        }

        this.Flash("Die Gruppe wurde gespeichert.");
        return RedirectToPage("./Details", new { groupId = group.Id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(CancellationToken cancellationToken)
    {
        var groupId = Id ?? Input.Id;

        if (groupId <= 0)
        {
            this.FlashError("Die Gruppe wurde nicht gefunden.");
            return RedirectToPage("./Index");
        }

        if (!await currentUser.CanManageGroupAsync(groupId, cancellationToken))
        {
            return Forbid();
        }

        var result = await groups.SoftDeleteGroupAsync(groupId, cancellationToken);

        if (result.IsFailure)
        {
            this.FlashError(result.Error!);
            return RedirectToPage("./Edit", new { id = groupId });
        }

        this.Flash("Die Gruppe wurde gelöscht.");
        return RedirectToPage("./Index");
    }

    /// <summary>
    /// The names of the members step, as the tags field posts them ("Anna, Ben") or as typed without the script (commas,
    /// semicolons or one name per line): trimmed, without empty entries and without a name twice (ignoring case).
    /// </summary>
    public static IReadOnlyList<string> ParseMemberNames(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        return [.. raw
            .Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Adds the people of the members step as managed members (no own login, share factor 1), the way the member page
    /// adds one by name. The person who set the group up is a member already, so their own name is skipped.
    /// </summary>
    private async Task<int> AddManagedMembersAsync(long groupId, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        var added = 0;

        foreach (var name in names)
        {
            if (string.Equals(name, currentUser.DisplayName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var managed = await users.CreateAnonymousUserAsync(name, cancellationToken);
            var result = await groups.AddMemberAsync(groupId, managed.Id, 1, false, cancellationToken);

            if (result.IsSuccess)
            {
                added++;
            }
        }

        return added;
    }

    private async Task ApplyInviteEnabledAsync(
        long groupId,
        bool enabled,
        long userId,
        CancellationToken cancellationToken)
    {
        var result = await groups.SetInviteEnabledAsync(groupId, enabled, cancellationToken);

        if (result.IsFailure)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return;
        }

        await history.LogAsync(
            groupId,
            userId,
            HistoryService.EntityTypes.Group,
            groupId,
            HistoryService.Actions.Updated,
            enabled ? "Einladung per Link wurde aktiviert." : "Einladung per Link wurde deaktiviert.",
            cancellationToken: cancellationToken);
    }

    private async Task PrepareAsync(long userId, CancellationToken cancellationToken)
    {
        var menu = await GroupMenu.BuildAsync(groups, currentUser, userId, cancellationToken);
        this.SetMenuGroups(menu, Id is > 0 ? Id : null);
    }

    private void SetChrome(Group? group)
    {
        var title = group is null ? "Neue Gruppe" : "Gruppe bearbeiten";
        this.SetTitle(title, group?.Name ?? "Gemeinsame Kasse in wenigen Schritten einrichten", "group");

        this.SetBreadcrumb(
            group is null
                ? new BreadcrumbItem("Gruppen", "/Groups")
                : new BreadcrumbItem(group.Name, $"/Groups/Details?groupId={group.Id}"),
            new BreadcrumbItem(title));
    }

    private string BuildInviteUrl(Group group)
        => $"{PublicAddress.Of(Request, platform)}/Join?token={group.InviteToken}";

    private static List<SelectListItem> BuildCurrencyOptions(string? current)
    {
        var value = string.IsNullOrWhiteSpace(current) ? "EUR" : current.Trim().ToUpperInvariant();
        var codes = KnownCurrencies.Contains(value) ? KnownCurrencies : [.. KnownCurrencies, value];

        return [.. codes.Select(code => new SelectListItem(CurrencyText(code), code, code == value))];
    }

    /// <summary>"EUR – Euro"; a code the list does not know stays the code.</summary>
    private static string CurrencyText(string code)
        => CurrencyNames.TryGetValue(code, out var name) ? $"{code} – {name}" : code;

    /// <summary>Form model of the group editor.</summary>
    public sealed class InputModel
    {
        public long Id { get; set; }

        [Required(ErrorMessage = "Bitte einen Namen für die Gruppe angeben.")]
        [StringLength(120, ErrorMessage = "Maximal 120 Zeichen.")]
        [Display(Name = "Name")]
        public string Name { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Maximal 1000 Zeichen.")]
        [Display(Name = "Beschreibung")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Bitte eine Währung auswählen.")]
        [StringLength(3, MinimumLength = 3, ErrorMessage = "Der Währungscode besteht aus drei Zeichen.")]
        [Display(Name = "Währung")]
        public string Currency { get; set; } = "EUR";

        [Display(Name = "Einladung per Link erlauben")]
        public bool InviteEnabled { get; set; } = true;

        [Display(Name = "Einladungslink beim Speichern neu erzeugen")]
        public bool RegenerateInvite { get; set; }

        /// <summary>
        /// New group only: names of members without an account, joined by commas (the tags field of the wizard).
        /// Each becomes a managed member, as on the member page.
        /// </summary>
        [StringLength(8000, ErrorMessage = "Das sind zu viele Namen auf einmal.")]
        [Display(Name = "Namen")]
        public string? MemberNames { get; set; }
    }
}

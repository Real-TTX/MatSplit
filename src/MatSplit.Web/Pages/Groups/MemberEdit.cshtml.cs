using System.ComponentModel.DataAnnotations;
using System.Globalization;
using MatSplit.Web.Data.Entities;
using MatSplit.Web.Services;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MatSplit.Web.Pages.Groups;

/// <summary>
/// Add (no userId) and edit page of a single group membership: share factor
/// (family = 3) and the group admin flag. The membership list stays read only,
/// as the ui guideline demands a separate sub page for create and edit.
/// </summary>
public class MemberEditModel(
    CurrentUserService currentUser,
    GroupService groups,
    UserService users,
    HistoryService history) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "groupId")]
    public long GroupId { get; set; }

    /// <summary>Member being edited; null or 0 adds an existing user.</summary>
    [BindProperty(SupportsGet = true, Name = "userId")]
    public long? UserId { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public Group Group { get; private set; } = new();

    /// <summary>Groups of the current user, rendered in the left menu.</summary>
    private IReadOnlyList<MenuGroupEntry> MenuGroups { get; set; } = [];

    /// <summary>Display name of the edited member, empty when adding.</summary>
    public string MemberName { get; private set; } = string.Empty;

    /// <summary>The line under the name of the edited member (<see cref="DescribeUser"/>): the e-mail or its hint, or that the person is a guest.</summary>
    public string MemberDetail { get; private set; } = string.Empty;

    /// <summary>True when the edited member is a group admin now (the state that is stored, shown in the head of the card).</summary>
    public bool MemberIsAdmin { get; private set; }

    /// <summary>
    /// True when there are active users outside the group: only then the page offers "Bestehender Benutzer". The list itself is
    /// never put into the page, it can grow with every account of the instance (FORM-25): the picker asks <see cref="OnGetUsersAsync"/>.
    /// </summary>
    public bool HasCandidates { get; private set; }

    /// <summary>The chosen user as the one option in the markup of the picker (a form that comes back with an error), else empty.</summary>
    public IReadOnlyList<MsChoice> ChosenUser { get; private set; } = [];

    /// <summary>Which of the two ways to add is shown: <see cref="AddModeNew"/> or <see cref="AddModeExisting"/>.</summary>
    public string AddMode { get; private set; } = AddModeNew;

    /// <summary>A person without an own login, created by name.</summary>
    public const string AddModeNew = "new";

    /// <summary>A user of the instance, chosen in the picker.</summary>
    public const string AddModeExisting = "existing";

    /// <summary>
    /// The two ways to add a member as cards to choose. The radio (<c>addMode</c>) only decides which field is shown; the server
    /// reads the fields as before (a name wins over a chosen user), so a client that does not send it adds by name.
    /// </summary>
    public IReadOnlyList<MsChoice> AddModeChoices { get; } =
    [
        new(AddModeNew, "Neue Person", "Ohne eigenen Zugang, du buchst für sie."),
        new(AddModeExisting, "Bestehender Benutzer", "Hat schon ein Konto in MatSplit.")
    ];

    /// <summary>The address the picker of existing users asks (GET ?q=…&amp;page=n).</summary>
    public string UsersSourceUrl =>
        "/Groups/MemberEdit?groupId=" + GroupId.ToString(CultureInfo.InvariantCulture) + "&handler=Users";

    /// <summary>How many users one answer of <see cref="OnGetUsersAsync"/> carries.</summary>
    public const int UsersPageSize = 20;

    public bool IsExisting => UserId is > 0;

    /// <summary>Always true here: the page is only reachable for group admins.</summary>
    public bool CanManage => true;

    /// <summary>True when the membership may be removed.</summary>
    public bool CanRemove { get; private set; }

    public string ListUrl =>
        "/Groups/Details?groupId=" + GroupId.ToString(CultureInfo.InvariantCulture) + "&tab=mitglieder";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var guard = await LoadContextAsync(cancellationToken);
        if (guard is not null)
        {
            return guard;
        }

        if (IsExisting)
        {
            var member = await groups.GetMemberAsync(GroupId, UserId!.Value, cancellationToken);
            if (member is null)
            {
                this.FlashError("Die Mitgliedschaft wurde nicht gefunden.");
                return LocalRedirect(ListUrl);
            }

            ShowMember(member);
            CanRemove = true;

            Input = new InputModel
            {
                UserId = member.UserId,
                ShareFactor = member.ShareFactor,
                IsGroupAdmin = member.IsGroupAdmin
            };
        }
        else
        {
            Input = new InputModel();
        }

        ApplyLayout();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var guard = await LoadContextAsync(cancellationToken);
        if (guard is not null)
        {
            return guard;
        }

        if (IsExisting)
        {
            return await SaveExistingAsync(cancellationToken);
        }

        var newName = Input.NewName?.Trim();
        var hasNewName = !string.IsNullOrWhiteSpace(newName);

        // The name is required in the browser only while "Neue Person" is shown (the hidden field is disabled); here it is
        // one of two alternatives, so its own Required rule gives way to the messages below.
        if (!hasNewName)
        {
            ModelState.Remove("Input.NewName");
        }

        // Which of the two inputs the form showed; only for the message and for the form that comes back.
        var wantsExisting = HasCandidates && !hasNewName
            && string.Equals(Request.Form["addMode"], AddModeExisting, StringComparison.Ordinal);
        AddMode = wantsExisting || (!hasNewName && Input.UserId > 0) ? AddModeExisting : AddModeNew;

        // "Add by name" and "add existing user" are alternatives, so only one of
        // the two inputs has to validate; drop the other one's model error.
        if (hasNewName)
        {
            ModelState.Remove("Input.UserId");
        }
        else if (Input.UserId <= 0)
        {
            ModelState.Remove("Input.UserId");

            if (wantsExisting)
            {
                ModelState.AddModelError("Input.UserId", "Bitte einen Benutzer auswählen.");
            }
            else
            {
                ModelState.AddModelError("Input.NewName", HasCandidates
                    ? "Bitte einen Namen eingeben oder einen bestehenden Benutzer auswählen."
                    : "Bitte einen Namen eingeben.");
            }
        }
        else
        {
            // The picker only offers users outside the group, but the value comes from the browser: check it again.
            var chosen = await users.GetByIdAsync(Input.UserId, cancellationToken);
            ChosenUser = chosen is null ? [] : [new MsChoice(Input.UserId.ToString(CultureInfo.InvariantCulture), chosen.DisplayName, UserDescription(chosen))];

            if (!await users.IsUserOutsideGroupAsync(GroupId, Input.UserId, cancellationToken))
            {
                ModelState.AddModelError("Input.UserId", chosen is null
                    ? "Der Benutzer wurde nicht gefunden."
                    : $"„{chosen.DisplayName}“ kann nicht aufgenommen werden: bereits Mitglied oder nicht mehr aktiv.");
            }
        }

        if (!ModelState.IsValid)
        {
            ApplyLayout();
            return Page();
        }

        if (hasNewName)
        {
            // A managed member has no own login: create an anonymous user (name
            // only, no password) and add it straight to this group. One person
            // then books everything on their behalf.
            var managed = await users.CreateAnonymousUserAsync(newName!, cancellationToken);

            var addedManaged = await groups.AddMemberAsync(
                GroupId, managed.Id, Input.ShareFactor, Input.IsGroupAdmin, cancellationToken);

            if (addedManaged.IsFailure)
            {
                ModelState.AddModelError(string.Empty, addedManaged.Error!);
                ApplyLayout();
                return Page();
            }

            this.Flash($"„{managed.DisplayName}“ wurde als verwaltetes Mitglied hinzugefügt.");
            return LocalRedirect(ListUrl);
        }

        var added = await groups.AddMemberAsync(
            GroupId, Input.UserId, Input.ShareFactor, Input.IsGroupAdmin, cancellationToken);

        if (added.IsFailure)
        {
            ModelState.AddModelError(string.Empty, added.Error!);
            ApplyLayout();
            return Page();
        }

        var user = await users.GetByIdAsync(Input.UserId, cancellationToken);
        this.Flash(user is null
            ? "Der Benutzer ist jetzt Mitglied der Gruppe."
            : $"„{user.DisplayName}“ ist jetzt Mitglied der Gruppe.");
        return LocalRedirect(ListUrl);
    }

    /// <summary>Removes the membership (soft delete of the assignment).</summary>
    public async Task<IActionResult> OnPostDeleteAsync(CancellationToken cancellationToken)
    {
        var guard = await LoadContextAsync(cancellationToken);
        if (guard is not null)
        {
            return guard;
        }

        if (!IsExisting)
        {
            return NotFound();
        }

        var result = await groups.RemoveMemberAsync(GroupId, UserId!.Value, cancellationToken);

        if (result.IsFailure)
        {
            this.FlashError(result.Error!);
            return LocalRedirect(SelfUrl());
        }

        this.Flash("Das Mitglied wurde aus der Gruppe entfernt.");
        return LocalRedirect(ListUrl);
    }

    /// <summary>
    /// The list of the picker "Bestehender Benutzer" (FORM-25, <c>data-source-url</c> of MatUi): GET
    /// <c>?groupId=…&amp;handler=Users&amp;q=text&amp;page=n</c> answers
    /// <c>{ "items": [ { "value", "name", "description" } ], "more", "total" }</c> with the active users outside the group,
    /// searched by name and e-mail. Only for those who may add members (the group admins), like the page itself; the posted
    /// choice is checked again on save. The description shows the full e-mail to instance administrators only, everybody
    /// else gets its hint (<see cref="DescribeUser"/>).
    /// </summary>
    public async Task<IActionResult> OnGetUsersAsync(string? q, CancellationToken cancellationToken)
    {
        if (GroupId <= 0)
        {
            return NotFound();
        }

        if (!await currentUser.CanManageGroupAsync(GroupId, cancellationToken))
        {
            return Forbid();
        }

        // "page" is a route value of Razor Pages, so the number is read from the query by hand (see MsPaging).
        var result = await users.SearchUsersOutsideGroupAsync(
            GroupId, q, MsPaging.ReadPageNumber(Request), UsersPageSize, cancellationToken);

        return new JsonResult(new
        {
            items = result.Items.Select(x => new
            {
                value = x.Id.ToString(CultureInfo.InvariantCulture),
                name = x.DisplayName,
                description = UserDescription(x)
            }),
            more = result.HasNextPage,
            total = result.TotalCount
        });
    }

    private async Task<IActionResult> SaveExistingAsync(CancellationToken cancellationToken)
    {
        var member = await groups.GetMemberAsync(GroupId, UserId!.Value, cancellationToken);
        if (member is null)
        {
            this.FlashError("Die Mitgliedschaft wurde nicht gefunden.");
            return LocalRedirect(ListUrl);
        }

        ShowMember(member);
        CanRemove = true;
        Input.UserId = member.UserId;

        // The name and the user picker are not rendered when editing, so their
        // rules must not block the save.
        ModelState.Remove("Input.UserId");
        ModelState.Remove("Input.NewName");

        if (!ModelState.IsValid)
        {
            ApplyLayout();
            return Page();
        }

        if (member.ShareFactor != Input.ShareFactor)
        {
            var factorResult = await groups.SetShareFactorAsync(
                GroupId, member.UserId, Input.ShareFactor, cancellationToken);

            if (factorResult.IsFailure)
            {
                ModelState.AddModelError(string.Empty, factorResult.Error!);
                ApplyLayout();
                return Page();
            }

            await history.LogAsync(
                GroupId,
                member.UserId,
                HistoryService.EntityTypes.GroupMember,
                member.UserId,
                HistoryService.Actions.Updated,
                $"Personenzahl von \"{MemberName}\" wurde auf {Math.Clamp(Input.ShareFactor, 1, 100)} gesetzt.",
                cancellationToken: cancellationToken);
        }

        if (member.IsGroupAdmin != Input.IsGroupAdmin)
        {
            var adminResult = await groups.SetGroupAdminAsync(
                GroupId, member.UserId, Input.IsGroupAdmin, cancellationToken);

            if (adminResult.IsFailure)
            {
                ModelState.AddModelError(string.Empty, adminResult.Error!);
                ApplyLayout();
                return Page();
            }

            await history.LogAsync(
                GroupId,
                member.UserId,
                HistoryService.EntityTypes.GroupMember,
                member.UserId,
                HistoryService.Actions.Updated,
                Input.IsGroupAdmin
                    ? $"\"{MemberName}\" ist jetzt Gruppen-Administrator."
                    : $"\"{MemberName}\" ist kein Gruppen-Administrator mehr.",
                cancellationToken: cancellationToken);
        }

        this.Flash($"Die Mitgliedschaft von „{MemberName}“ wurde gespeichert.");
        return LocalRedirect(ListUrl);
    }

    /// <summary>
    /// Loads group and lookups. Returns a result when the group is gone or the
    /// user may not manage it, otherwise null.
    /// </summary>
    private async Task<IActionResult?> LoadContextAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        if (GroupId <= 0)
        {
            return RedirectToPage("./Index");
        }

        if (!await currentUser.CanManageGroupAsync(GroupId, cancellationToken))
        {
            return Forbid();
        }

        var group = await groups.GetGroupAsync(GroupId, cancellationToken);
        if (group is null)
        {
            this.FlashError("Die Gruppe wurde nicht gefunden.");
            return RedirectToPage("./Index");
        }

        Group = group;

        if (UserId is not > 0)
        {
            UserId = null;

            // One row is enough to know whether "Bestehender Benutzer" makes sense; the list is searched on the server.
            var probe = await users.SearchUsersOutsideGroupAsync(GroupId, null, 1, 1, cancellationToken);
            HasCandidates = probe.TotalCount > 0;
        }

        MenuGroups = await GroupMenu.BuildAsync(groups, currentUser, userId, cancellationToken);
        return null;
    }

    private string SelfUrl()
    {
        var url = "/Groups/MemberEdit?groupId=" + GroupId.ToString(CultureInfo.InvariantCulture);
        return IsExisting
            ? url + "&userId=" + UserId!.Value.ToString(CultureInfo.InvariantCulture)
            : url;
    }

    private void ApplyLayout()
    {
        var title = IsExisting ? "Mitglied bearbeiten" : "Mitglied hinzufügen";

        this.SetTitle(title, Group.Name, "users");
        this.SetBreadcrumb(
            new BreadcrumbItem(Group.Name, "/Groups/Details?groupId=" + GroupId.ToString(CultureInfo.InvariantCulture)),
            new BreadcrumbItem("Mitglieder", ListUrl),
            new BreadcrumbItem(title));

        this.SetMenuGroups(MenuGroups, GroupId);
    }

    /// <summary>Name, the line under it and the admin flag of the edited member for the head of the card.</summary>
    private void ShowMember(GroupMember member)
    {
        MemberName = member.User?.DisplayName ?? "Unbekannt";
        MemberDetail = member.User is null ? string.Empty : UserDescription(member.User);
        MemberIsAdmin = member.IsGroupAdmin;
    }

    /// <summary>The line under a user for the current viewer (see <see cref="DescribeUser"/>).</summary>
    private string UserDescription(User user) => DescribeUser(user, currentUser.IsAdmin);

    /// <summary>
    /// What tells two users with the same name apart, in the picker and in the head of the member card. The picker lists the
    /// accounts of the whole instance, so only an instance administrator (<paramref name="fullEmail"/>) reads the e-mail; a
    /// group admin sees a hint of it (<see cref="MaskEmail"/>) and "Mit Konto" when there is none. A person without a login
    /// is a guest ("Gast", the word of the whole app). The search still matches the full address on the server.
    /// </summary>
    public static string DescribeUser(User user, bool fullEmail)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            return fullEmail ? user.Email.Trim() : MaskEmail(user.Email);
        }

        if (user.IsAnonymous)
        {
            return "Gast ohne Anmeldung";
        }

        return fullEmail ? "Keine E-Mail-Adresse" : "Mit Konto";
    }

    /// <summary>"anna@example.com" becomes "a***@example.com": the first letter and the domain; "Mit Konto" for a value without both.</summary>
    public static string MaskEmail(string? email)
    {
        var text = email?.Trim() ?? string.Empty;
        var at = text.LastIndexOf('@');

        if (at <= 0 || at == text.Length - 1)
        {
            return "Mit Konto";
        }

        return text[..StringInfo.GetNextTextElementLength(text)] + "***@" + text[(at + 1)..];
    }

    /// <summary>Form model of the membership editor.</summary>
    public sealed class InputModel
    {
        /// <summary>
        /// Name of a new managed member without an own login. When set it takes
        /// precedence over <see cref="UserId"/>. Required for the browser while
        /// "Neue Person" is shown (the field carries the rule and the message);
        /// the server treats name and user as alternatives.
        /// </summary>
        [Required(ErrorMessage = "Bitte einen Namen eingeben.")]
        [StringLength(200, ErrorMessage = "Maximal 200 Zeichen.")]
        [Display(Name = "Name")]
        public string? NewName { get; set; }

        /// <summary>The user taken in; required for the browser while "Bestehender Benutzer" is shown (German message, not the binder's).</summary>
        [Required(ErrorMessage = "Bitte einen Benutzer auswählen.")]
        [Range(1, long.MaxValue, ErrorMessage = "Bitte einen Benutzer auswählen.")]
        [Display(Name = "Benutzer")]
        public long UserId { get; set; }

        [Required(ErrorMessage = "Bitte die Anzahl Personen angeben.")]
        [Range(1, 100, ErrorMessage = "Die Personenzahl liegt zwischen 1 und 100.")]
        [Display(Name = "Personen")]
        public int ShareFactor { get; set; } = 1;

        [Display(Name = "Darf die Gruppe verwalten")]
        public bool IsGroupAdmin { get; set; }
    }
}

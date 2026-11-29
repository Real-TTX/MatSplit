# MatSplit UI (MatUi + ms-*)

Verbindliche Referenz fuer alle Seiten. MatSplit nutzt das Design aller Mat-Apps: **MatUi**, das Toolkit
aus dem Repository *MatDesign* (Regelwerk, Tokens, CSS, ein Skript, Icon-Sprite). Eine Seite wird aus den
`ms-*`-Tag-Helpern und - wo es keinen gibt - aus `mat-*`-Klassen des Toolkits gebaut. Die Tag-Helper
(`src/MatSplit.Web/Ui/`) rendern MatUi-Markup; sie halten Reihenfolge, Ids, Validierungsmeldungen und
Antiforgery-Token an einer Stelle zusammen.

## 0. Wie das Design in die App kommt

| Was | Wo |
| --- | --- |
| Toolkit (Kopie, nicht verlinkt: die App muss offline laufen) | `wwwroot/matui/matui.css`, `matui.js`, `matui.boot.js`, `matui-icons.svg` |
| Akzentfarbe der App | `[data-app="matsplit"]` im Toolkit (`#bf5610`, Registry von MatDesign); `data-app` steht am `<html>` |
| Was nicht im Toolkit ist (Offline-Balken, Installationshinweis, Kamera, Blaecke der Gruppenseiten, iOS/Android-Feinheiten) | `wwwroot/css/app.css`, nur Tokens (`--mat-*`), keine Farbwerte, flach |
| Skript der App (Farbe der Systemleisten, Tastatur, Teilen, Kamera, Komma bei Betraegen) | `wwwroot/js/site.js` |
| Icons, die nur MatSplit braucht (Kamera, Waage, Merge, PayPal, WhatsApp, Telegram, Euro, Ausgabe, Logo) | `Pages/Shared/_AppIcons.cshtml` (`#ms-i-*`); alles andere aus dem Toolkit-Sprite (`#mat-i-*`, die Namen liest `MsHtml` einmal aus `matui-icons.svg`) |

**Toolkit aktualisieren:** Dateien aus einer Version von MatDesign neu nach `wwwroot/matui/` kopieren
(Download-Seite von MatDesign oder `/releases/<version>/`), `CHANGELOG.md` des Toolkits lesen, `sw.js`
`CACHE_VERSION` hochzaehlen. Die Dateien nicht von Hand aendern - was fehlt, gehoert nach `app.css`.

Regeln, die MatDesign vorgibt und die hier gelten (Auszug): kein Inline-Style, kein Inline-Skript fuer Verhalten
des Toolkits, keine Farbwerte ausserhalb der Tokens, keine Verlaeufe/Schatten/Blur, Auswahl ist eine Toenung
(kein Balken an einer Seite), Icons nur aus dem Sprite (kein Emoji), Buttons unter dem Inhalt von positiv nach
negativ, Rueckfragen als Dialog (nie `window.confirm`), auf dem Handy sind Dialoge Vollbild.

---

## 1. Grundregeln

1. **CRUD immer Liste + separate Unterseite.** Keine Inline-Edits, keine Modals fuer Bearbeiten/Anlegen.
2. **Reihenfolge/Abstaende macht das Control.** In `ms-list`: Toolbar, Tabelle, Leerzustand, Pagination, Aktionen.
3. **Buttons immer positiv -> negativ:** Speichern, Zurueck, Abstand, Loeschen (`ms-button-row`).
4. **Geld immer als `long` in Cent.** Anzeige `<ms-money cents="...">`, Eingabe `<ms-field type="money">`.
5. **Jedes Control bekommt eine eindeutige `id`** (praefixt die inneren Ids; `name` wird nie praefixt).
6. **Deutsche Texte in der UI**, englische Namen im Code. `ErrorMessage` der DataAnnotations immer deutsch.
7. **Tabellen-Zellen brauchen `data-label`** - auf dem Handy werden die Zeilen zu Karten.
8. **Keine HTML-Entities in `ms-*`-Attributen** (`label`, `title`, `text`, `hint`, `confirm`): die Tag-Helper
   encodieren den Wert, aus `Zur&#252;ck` wuerde sichtbar `Zur&#252;ck`. Echte UTF-8-Umlaute verwenden.
9. **Mobil zuerst:** jede Seite bei 390 px ansehen; sekundaere Tabellenspalten mit `mat-hide-sm`.

---

## 2. Layout-Vertrag (Titel, Breadcrumb, Menue, Kopfleiste, Flash)

`Pages/Shared/_Layout.cshtml` liest nur ViewData/TempData. Helfer in `MatSplit.Web.Ui.PageLayoutExtensions`:

```csharp
public async Task<IActionResult> OnGetAsync()
{
    Groups = await groups.ListGroupsForUserAsync(currentUser.RequireUserId());

    this.SetTitle("Ausgaben", "Sommerurlaub 2026", "expense");   // h1, Zeile darunter, Titel des Dokuments
    this.SetBreadcrumb(
        new BreadcrumbItem("Gruppen", "/Groups"),
        new BreadcrumbItem("Sommerurlaub 2026", $"/Groups/Details?groupId={GroupId}"),
        new BreadcrumbItem("Ausgaben"));                          // letzter Eintrag ohne Url
    this.SetMenuGroups(
        Groups.Select(g => new MenuGroupEntry(g.Id, g.Name)),      // Gruppenliste im Menue
        activeGroupId: GroupId);                                   // diese Gruppe ist markiert
    this.SetHeaderActions(                                         // Icons rechts in der Kopfleiste
        new HeaderAction("/Groups/History?groupId=1", "history", "Historie"),
        new HeaderAction("/Groups/Expenses/Edit?groupId=1", "plus", "Neue Ausgabe", Primary: true));
    return Page();
}
```

| Key / Helfer | Typ | Wirkung |
| --- | --- | --- |
| `SetTitle(title, subtitle, icon)` | string | `h1` der Seite, Zeile darunter, Dokumenttitel (das Icon wird nicht mehr gezeigt) |
| `SetBreadcrumb(params BreadcrumbItem[])` | `BreadcrumbItem(Text, Url?, Icon?)` | Brotkrumen in der Kopfleiste; auf dem Handy die letzten zwei - der Weg zurueck auch in der installierten App ohne Browser-Zurueck |
| `SetMenuGroups(groups, activeGroupId)` | `MenuGroupEntry(Id, Name, IsGroupAdmin)` | Gruppen im Menue (Ueberschrift "Gruppen" mit Plus fuer eine neue Gruppe); die aktive Gruppe ist auch das Ziel der Hauptaktion "Ausgabe erfassen". `IsGroupAdmin` fuellt `GroupMenu` nicht mehr (es wurde nie gezeigt und kostete eine Abfrage je Gruppe) |
| `SetHeaderActions(params HeaderAction[])` | `HeaderAction(Url, Icon, Label, Primary)` | Icons rechts in der Kopfleiste, hoechstens vier; die Hauptaktion (`Primary`) steht zuletzt, in der Akzentfarbe. Mehrere Nebenaktionen sind ab 900 px Icons, darunter ein Menue hinter "Weitere Aktionen" |
| `this.Flash("Gespeichert.")` | string (TempData) | Toast (ueber einem offenen Dialog sichtbar), ueberlebt den Redirect |
| `this.FlashError("Fehlgeschlagen.")` | string (TempData) | roter Hinweis oben im Inhalt, mit X |
| `ViewData[LayoutKeys.HideMenu] = true` | bool | Seite ohne Menue (Anmeldung, Einladung, Abmelden, Fehler, Kein Zugriff; SHELL-11): **eine** Karte `mat-auth__card` mit Logo und `h1` - die Seite schreibt ihren Inhalt ohne eigene `ms-card` |
| `ViewData[LayoutKeys.PublicPage] = true` | bool | zusammen mit `HideMenu`: breite oeffentliche Spalte (hoechstens 760 px, Logo oben) **ohne** Kartenrahmen - die Seite (Nur-Lese-Link) bringt ihre Karten selbst |
| `ViewData[LayoutKeys.IsAdmin] = true` | bool | Admin-Bereich erzwingen (sonst aus `User.IsInRole("Admin")`) |
| `ViewData[LayoutKeys.CurrentUserName]` | string | Anzeigename im Menue (sonst `User.Identity.Name`) |
| `ViewData[LayoutKeys.AppName]` | string | App-Name (sonst aus `appconfig.json`) |
| `ViewData["ThemeSaveUrl"]` | string | Adresse, an die der Theme-Button `theme=system|light|dark` postet (Standard: das Konto) |

**Nach jedem POST mit Redirect: `this.Flash(...)` + `RedirectToPage(...)`.**

### URL-Vertrag (wird vom Menue und vom Breadcrumb erwartet)

| Seite | URL |
| --- | --- |
| Gruppenliste | `/Groups` |
| Gruppe anlegen/bearbeiten | `/Groups/Edit` bzw. `/Groups/Edit?id={groupId}` |
| Gruppen-Uebersicht | `/Groups/Details?groupId={id}` (Tabs ueber `&tab=`) |
| Mitglied hinzufuegen/bearbeiten | `/Groups/MemberEdit?groupId={id}` bzw. `...&userId={userId}` |
| Ausgabe bearbeiten | `/Groups/Expenses/Edit?groupId={id}&id={expenseId}` |
| Neue Ausgabe ohne Gruppe (Hauptaktion des Menues, Schnellaktion von MatOS) | `/Groups/Expenses/New` (eine Gruppe: direkt ins Formular, mehrere: Auswahl) |
| Zahlung bearbeiten | `/Groups/Payments/Edit?groupId={id}&id={paymentId}` |
| Kontostand / Historie / Teilen | `/Groups/Balance`, `/Groups/History`, `/Groups/Share` (`?groupId={id}`) |
| Admin | `/Admin`, `/Admin/Users`, `/Admin/Users/Edit?id=`, `/Admin/Users/Merge`, `/Admin/Groups`, `/Admin/Settings`, `/Admin/Connections` |
| Konto | `/Account/Login`, `/Account/Logout`, `/Account/Profile`, `/Join?token=`, `/View?token=` |

Gruppenbezogene Seiten binden **`groupId`** (SupportsGet), die bearbeitete Entitaet heisst **`id`**.

---

## 3. Listen-Beispiel

Die Werkzeugleiste (LIST-02/03): die Suche steht als Feld in der Leiste, Filter und Sortierung sind Buttons,
die einen Dialog oeffnen (auf dem Handy Vollbild). Die Felder schreibst du einfach in `ms-toolbar`; er verteilt sie:
das Feld vom Typ `search` wird das Suchfeld, das Feld mit dem Namen `sort` kommt in den Sortier-Dialog, alle anderen
in den Filter-Dialog. Alle gehoeren zu **einem** GET-Formular, jeder Dialog schickt also den ganzen Zustand.
Was gerade gilt, zeigt der Button (Zaehler, aktueller Wert) und ein Chip mit X (`LIST-04`).

```cshtml
@page
@model MatSplit.Web.Pages.Groups.Expenses.IndexModel

<ms-list id="expenses">

    <ms-toolbar id="expenses-tools"
                action="/Groups/Expenses"
                reset-url="@($"/Groups/Expenses?groupId={Model.GroupId}")"
                preserve="groupId"
                count="@Model.Result.TotalCount" count-label="Ausgaben" count-label-one="Ausgabe">
        <ms-field id="expenses-search" name="search" type="search" label="Suche"
                  value="@Model.Search" placeholder="Beschreibung oder Kategorie"></ms-field>
        <ms-field id="expenses-payer" name="payerUserId" type="select" label="Bezahlt von"
                  items="Model.MemberOptions" option-label="Alle"></ms-field>
        <ms-field id="expenses-from" name="fromDate" type="date" label="Von"
                  value="@Model.FromDate?.ToString("yyyy-MM-dd")"></ms-field>
        <ms-field id="expenses-sort" name="sort" type="select" label="Sortierung"
                  items="Model.SortOptions"></ms-field>
    </ms-toolbar>

    @if (Model.Result.TotalCount > 0)
    {
        <ms-table id="expenses-table" caption="Ausgaben der Gruppe">
            <thead>
                <tr>
                    <th scope="col">Beschreibung</th>
                    <th scope="col" class="mat-hide-sm">Datum</th>
                    <th scope="col" class="mat-num">Betrag</th>
                    <th scope="col"><span class="mat-sr-only">Aktionen</span></th>
                </tr>
            </thead>
            <tbody>
                @foreach (var expense in Model.Result.Items)
                {
                    var editUrl = $"/Groups/Expenses/Edit?groupId={Model.GroupId}&id={expense.Id}";
                    <tr>
                        <td class="mat-table__primary" data-label="Beschreibung">
                            <div class="mat-table__name"><a href="@editUrl">@expense.Description</a></div>
                        </td>
                        <td data-label="Datum" class="mat-hide-sm mat-mono">@expense.ExpenseDate.ToString("dd.MM.yyyy")</td>
                        <td data-label="Betrag" class="mat-num mat-table__keep-label">
                            <ms-money cents="@expense.AmountCents" currency="@expense.Currency"></ms-money>
                        </td>
                        <td class="mat-table__cell-actions">
                            <div class="mat-table__actions">
                                <ms-button id="@($"expense-{expense.Id}-receipt")" kind="ghost" size="sm"
                                           icon="paperclip" icon-only="true" label="Beleg ansehen"
                                           href="@($"{editUrl}#belege")"></ms-button>
                            </div>
                        </td>
                    </tr>
                }
            </tbody>
        </ms-table>
    }
    else if (Model.HasToolsInEffect)
    {
        <ms-empty-state id="expenses-none" title="Nichts gefunden"
                        text="Keine Ausgabe passt zur Suche oder zu den Filtern."
                        reset-url="@($"/Groups/Expenses?groupId={Model.GroupId}")"></ms-empty-state>
    }
    else
    {
        <ms-empty-state id="expenses-empty" first="true" title="Noch keine Ausgaben"
                        text="Trage die erste Ausgabe ein, damit die Abrechnung starten kann."
                        icon="expense"
                        action-url="@($"/Groups/Expenses/Edit?groupId={Model.GroupId}")"
                        action-label="Ausgabe erfassen"></ms-empty-state>
    }

    <ms-pagination id="expenses-pager"
                   page="@Model.Result.Page"
                   page-size="@Model.Result.PageSize"
                   total-count="@Model.Result.TotalCount"
                   page-url="@($"/Groups/Expenses?groupId={Model.GroupId}&search={Model.Search}&page={{0}}")"></ms-pagination>

    <ms-actions id="expenses-actions">
        <ms-button id="expenses-new" kind="primary" icon="plus" label="Neue Ausgabe"
                   href="@($"/Groups/Expenses/Edit?groupId={Model.GroupId}")"></ms-button>
    </ms-actions>
</ms-list>
```

* **Keine eigene Ueberschrift in der Liste**: der `h1` der Seite steht schon im Layout (`SetTitle`).
* Die Tabelle steht nur da, wenn es Zeilen gibt; sonst der Leerzustand - `first="true"`, wenn es noch nichts gibt
  (das Toolkit blendet dann denselben Primaerbutton in `ms-actions` aus), `reset-url`, wenn nur nichts passt (LIST-11).
* Die Zahl der Eintraege steht rechts in der Werkzeugleiste (`count`/`total` oder `info`, LIST-12), nicht als Badge am Titel.
* Konventionen fuer die Zellen (TABLE-02): siehe Abschnitt 5a.
* Dinge, die man einzeln ansieht, oeffnet oder abhakt (Transaktionen, Mitglieder, Salden), sind eine **Zeilenliste**
  (`ul.mat-itemlist` aus `li.mat-item`, `mat-item__main` = ein Ziel, davor `__lead`, dann `__body`, hinten `__end`),
  keine Tabelle; eine Tabelle ist fuer Daten, die man sucht und sortiert (`LIST-02`, `LIST-15`).
* `page-url` enthaelt den Platzhalter `{0}`; in einem interpolierten String `{{0}}`. `ms-pagination` rendert nichts bei einer Seite.
* **Die Seitennummer NIE per `[BindProperty(Name = "page")]` binden** - in Razor Pages ist `page` ein reservierter
  Route-Value. Richtig: `public int PageNumber => MsPaging.ReadPageNumber(Request);`.
* Loeschen passiert auf der Edit-Seite, nicht in der Liste (Ausnahme: Admin-Listen mit `kind="danger" confirm="..."`).

---

## 4. Formular-Beispiel

```cshtml
<ms-card id="expense-card" title="@(Model.Id.HasValue ? "Ausgabe bearbeiten" : "Neue Ausgabe")" icon="expense">
    <ms-form id="expense-form" columns="2" has-files="true">
        <ms-field id="ef-desc" for="Input.Description" full-width="true"
                  placeholder="z. B. Pizza am Strand"></ms-field>
        <ms-field id="ef-amount" for="Input.Amount" type="money" currency="EUR"></ms-field>
        <ms-field id="ef-date" for="Input.ExpenseDate" type="date"></ms-field>
        <ms-field id="ef-payer" for="Input.PaidByUserId" type="select"
                  items="Model.MemberOptions" option-label="Bitte waehlen"></ms-field>

        <ms-field id="ef-custom" for="Input.UseCustomShares" type="checkbox"></ms-field>
        <ms-field id="ef-share-mode" for="Input.ShareMode" type="select" items="Model.ShareModes"
                  depends-on="Input.UseCustomShares" depends-value="true"></ms-field>

        <ms-field id="ef-receipt" name="Receipt" type="file" label="Belegfoto"
                  accept="image/*" capture="environment" camera="true" full-width="true"></ms-field>

        <ms-button-row id="ef-buttons">
            <ms-button id="ef-save" kind="primary" icon="save" label="Speichern"></ms-button>
            <ms-button id="ef-back" kind="secondary" icon="back" label="Zurueck"
                       type="button" href="@($"/Groups/Expenses?groupId={Model.GroupId}")"></ms-button>
            @if (Model.Id.HasValue)
            {
                <ms-button id="ef-delete" kind="danger" icon="trash" label="Loeschen"
                           handler="Delete" confirm="Ausgabe wirklich loeschen?"></ms-button>
            }
        </ms-button-row>
    </ms-form>
</ms-card>
```

* `for="Input.X"` liefert Label (`[Display]`), Wert, Format und die **Pruefung im Browser**: `[Required]`,
  `[StringLength]`, `[Range]`, `[RegularExpression]`, `[EmailAddress]` werden zu `required`, `maxlength`/`minlength`,
  `min`/`max`, `pattern`, `type` und den deutschen Meldungen (`data-msg-*`), die MatUi beim Absenden an das Feld schreibt.
  Ohne `for` immer `name` + `label` setzen.
* Eine Zusammenfassung ueber dem Formular listet, was nicht stimmt (Serverfehler aus dem ModelState, im Browser von MatUi).
* `optional="true"`: das Feld ist nicht Pflicht, obwohl die Eigenschaft ein nicht-nullbarer Werttyp ist (der Server fragt
  nur in manchen Faellen danach).
* `handler="Delete"` erzeugt `formaction=...?handler=Delete`; ein solcher Button (und jeder `danger`) sendet das
  Formular **ohne** Pruefung der Felder (`formnovalidate`). `confirm="..."` fragt vorher in einem Dialog; bei `danger`
  traegt der rote Button den Namen der Aktion.
* `depends-on`/`depends-value` -> `data-show-if`/`data-show-value`: das Feld erscheint nur, wenn das Master-Feld den Wert hat
  (`*` = beliebig, `true` bei Checkboxen, Komma-Liste). **Ein verstecktes Feld ist `disabled`** - es wird nicht gesendet
  und nicht geprueft. Auch beliebiges Markup kann das: `<div data-show-if="Input.ShareMode" data-show-value="Factors,Amounts" hidden>`.
* Der Antiforgery-Token wird von `ms-form` gerendert.

---

## 5. Control-Referenz

Alle Controls akzeptieren `class="..."` (an die Wurzel) und `id="..."`; weitere Attribute (`data-*`, `aria-*`) gehen auf das
Element, das das Control rendert. Ein Ton (`tone`), den MatUi nicht hat, ist ein Fehler: die Seite bricht mit einer klaren
Meldung ab, statt still eine Farbe zu versprechen, die nie gezeichnet wird.

### ms-list
Wrapper (`mat-list`), sammelt die Slots Toolbar, Tabelle, Leerzustand, Pagination, Aktionen. `title`, `subtitle`, `icon`,
`count` rendern einen Abschnittskopf (`div.mat-section__head` mit einem schlichten `h2`) - nur fuer eine Liste mit eigenem
Abschnitt; auf einer Listenseite nicht noetig (die Zahl gehoert dann in die Werkzeugleiste).
Freier Inhalt (eine Kartenliste, ein Hinweis) landet zwischen Toolbar und Tabelle.

### ms-toolbar
Siehe Abschnitt 3. `action`, `reset-url` ("Zuruecksetzen" in den Dialogen), `preserve` (Query-Keys als Hidden-Felder,
z. B. `groupId`), `reset-page`/`page-param` (Seite 1 beim Filtern), `submit-label` ("Anwenden"). `auto-submit*` und
`hide-submit` werden nur noch angenommen.

Die Zahl rechts in der Leiste (`span.mat-toolbar__info`, LIST-12; auf dem Handy unter der Leiste):

```cshtml
<ms-toolbar id="groups-tools" count="3" total="12" count-label="Gruppen" count-label-one="Gruppe">  @* "3 von 12 Gruppen" *@
<ms-toolbar id="users-tools" count="@Model.Result.TotalCount" count-label="Benutzer" count-label-one="Benutzer">  @* "12 Benutzer" *@
<ms-toolbar id="log-tools" info="Letzte 30 Tage">  @* freier Text *@
```

### ms-table
`caption` (Screenreader), `show-caption`, `dense` (kompakt), `zebra` (nur fuer lange Referenztabellen), `sticky-head`,
`scroll` (`data-table-scroll`, TABLE-04: die Tabelle behaelt jede Spalte und scrollt seitlich - nur fuer eine Tabelle, die
keine Karten werden kann, z. B. eine Matrix). Die Zellen-Konventionen stehen in 5a.

### ms-actions / ms-button-row
Aktionen unter der Liste (`mat-actions`, linksbuendig) bzw. unter dem Formular (`mat-btn-row`: primary, secondary, Abstand,
danger, der Ausweg; die Reihenfolge im Markup ist egal). `ms-button-row`: `divider` (Linie darueber), `sticky` (klebt auf
dem Handy unten, FORM-10 - fuer lange Formulare wie die Ausgabe). Ein `ms-button end="true"` steht nach dem Abstand ganz hinten.

### ms-pagination
`page`, `page-size`, `total-count`, `page-url`, `page-param`, `window`, `show-info` ("51 bis 75 von 190").

### ms-empty-state
`title`, `text`, `icon`, `action-url`, `action-label`, `action-icon`, dazu:

| Attribut | Wirkung |
| --- | --- |
| `first="true"` | `mat-empty--first`: es gibt noch nichts, der Leerzustand bietet das erste Element an; das Toolkit blendet denselben Primaerbutton in `ms-actions` aus |
| `reset-url`, `reset-label` | "Nichts passt": sekundaerer Button mit `refresh` auf die Liste ohne Werkzeuge (Standard "Filter zurücksetzen"); ohne `icon` ist das Icon dann die Lupe |
| `framed="true"` | `mat-empty--framed`: der Rahmen einer Tabelle, fuer einen Leerzustand ausserhalb von `ms-list` (in einer Liste und in einer Karte nicht) |

```cshtml
<ms-empty-state id="groups-empty" first="true" icon="users" title="Noch keine Gruppen"
                text="Lege die erste Gruppe an und lade die anderen ein."
                action-url="/Groups/Edit" action-label="Neue Gruppe"></ms-empty-state>
<ms-empty-state id="groups-none" title="Nichts gefunden" text="Keine Gruppe passt zur Suche „Zebra“."
                reset-url="/Groups"></ms-empty-state>
```

### ms-stats / ms-stat
Leiste von Kennzahlen (`div.mat-stats`, MatUi 0.10): kompakte Kacheln ohne Karte, fuenf bis sechs pro Zeile, zwei auf dem
Handy. **Statt Kennzahl-Karten** (`mat-grid` aus `ms-card` mit `mat-stat` oder `mat-kv`). `ms-stat`: `label`, `value` (Text)
oder `cents` + `currency` (+ `show-sign`, formatiert wie `ms-money`), `delta` (die Zeile darunter), `trend` (`up`/`down`:
Pfeil und Farbe), `icon` (oben rechts), `tone` (`danger`, `warning`, `success`, `info`, `accent`; Kachel getoent, Balken am
Anfang), `href` (die Kachel ist ein Link). Die Worte sagen den Zustand immer mit (COLOR-04); Labels kurz halten, sie werden
in Grossbuchstaben einzeilig gekuerzt.

```cshtml
<ms-stats id="hub-stats">
    <ms-stat label="Dein Saldo" cents="@Model.MyBalanceCents" currency="@Model.Currency" show-sign="true"
             tone="@(Model.MyBalanceCents < 0 ? "danger" : "success")" icon="balance"
             delta="Details ansehen" href="@($"/Groups/Balance?groupId={Model.GroupId}")"></ms-stat>
    <ms-stat label="Ausgaben gesamt" cents="@Model.TotalCents" currency="@Model.Currency" delta="14 Ausgaben"></ms-stat>
    <ms-stat label="Offen" value="3" tone="warning" icon="ausgleich" delta="Ausgleiche zu verbuchen"></ms-stat>
</ms-stats>
```

### ms-seg / ms-seg-item
Segmentierte Auswahl (`mat-seg`): eine von wenigen Moeglichkeiten in einer Zeile - **der Filter "Alle / Ausgaben / Zahlungen"
ueber den Transaktionen der Gruppe** (eine Liste ohne Werkzeugleiste; mit `ms-toolbar` siehe Abschnitt 5a).
Sind alle Eintraege Links (`href`), ist es ein `nav` und der aktuelle hat `is-active` + `aria-current="page"`; Eintraege ohne
`href` sind Umschalter (`button aria-pressed`, das Control ist dann `div role="group"`), z. B. fuer `data-theme-set`.
`ms-seg`: `aria-label` (was gewaehlt wird). `ms-seg-item`: `label` (oder Kindinhalt), `href`, `active`, `count` (weiches
Badge), `icon`. Das Control bricht nicht um: hoechstens vier kurze Eintraege, sonst `ms-tabs variant="pills"`.

```cshtml
<ms-seg id="tx-filter" aria-label="Nach Typ filtern">
    <ms-seg-item href="@Model.FilterUrl("all")" active="@(Model.Type == "all")" label="Alle"></ms-seg-item>
    <ms-seg-item href="@Model.FilterUrl("expense")" active="@(Model.Type == "expense")" label="Ausgaben" count="14"></ms-seg-item>
    <ms-seg-item href="@Model.FilterUrl("payment")" active="@(Model.Type == "payment")" label="Zahlungen" count="3"></ms-seg-item>
</ms-seg>
```

### ms-tabs / ms-tab
Reiter als Links (`nav.mat-tabs`): mehrere Seiten oder Ansichten einer Seite, die zusammengehoeren; auf dem Handy scrollt die
Leiste seitlich. `ms-tabs`: `aria-label`, `variant` (leer = Linie, `pills` = Pill-Filter mit mehr Eintraegen als ein `ms-seg`
fasst, `fill` = ueber die ganze Breite). `ms-tab`: `label`, `href`, `active`, `count` (`mat-badge--soft`), `icon`.

```cshtml
<ms-tabs id="hub-tabs" aria-label="Bereiche der Gruppe">
    <ms-tab href="@($"/Groups/Details?groupId={Model.GroupId}")" active="@(!Model.ShowMembers)" label="Transaktionen"></ms-tab>
    <ms-tab href="@($"/Groups/Details?groupId={Model.GroupId}&tab=mitglieder")" active="@Model.ShowMembers"
            label="Mitglieder" count="@Model.Members.Count"></ms-tab>
</ms-tabs>
```

### ms-pill
Zustand in Worten (`span.mat-pill`, TABLE-03), nie ein Button: `text` (oder Kindinhalt), `tone` (`ok`, `warn`, `error`,
`info`, `accent`, `plain` = ohne Punkt, `busy` = pulsierender Punkt; leer = neutral grau; `success`/`warning`/`danger` werden
als `ok`/`warn`/`error` genommen), `icon` (ersetzt den Punkt). Eine Zahl ist ein `mat-badge`, eine Kategorie ein `mat-tag`.

```cshtml
<ms-pill tone="ok" text="Aktiv"></ms-pill>  <ms-pill tone="warn" text="Du schuldest"></ms-pill>
<ms-pill tone="plain" text="Ausgeglichen"></ms-pill>  <ms-pill tone="ok" icon="check" text="Diese Sitzung"></ms-pill>
```

### ms-avatars
Stapel von Avataren (`span.mat-avatars role="group"`): die ersten `max` (Standard 4) Namen als Initialen, der Rest als "+n".
`names` (Liste), `max`, `label` (Anfang des Namens fuer Screenreader, Standard "Mitglieder" -> "Mitglieder: Anna, Ben und
2 weitere"), `aria-label` (ganzer Name, z. B. "Anna an Ben"), `size` (`sm`, `lg`). Ohne Namen rendert er nichts.

```cshtml
<ms-avatars names="group.MemberNames"></ms-avatars>
<ms-avatars names="@(new[] { s.FromName, s.ToName })" aria-label="@($"{s.FromName} an {s.ToName}")"></ms-avatars>
```

### ms-form
`action`, `method`, `handler`, `has-files`, `enctype`, `antiforgery`, `validation-summary` (`all`, `modelonly`, `none`),
`columns` (2 = Feldraster, einspaltig unter 700 px), `no-validate`, `autocomplete`. `ms-button-row`, `full-width`-Felder,
Hinweise, `h2/h3` und `hr` mit `mat-field--full` ueber die ganze Breite.

**Abschnitte** (`ms-form-section`, `mat-form__section`, FORM-10): Ueberschrift und ein Satz links, die Felder rechts (unter
900 px darueber); ein Speichern unter allen Abschnitten. `title`, `text`, `level` (Standard 2 - die Abschnitte stehen direkt
unter dem `h1`; `level="3"` in einer Karte mit eigenem Titel), `columns` (2-4: Feldraster).
Der erste Abschnitt eines Formulars hat keine Linie darueber.

```cshtml
<ms-form id="settings-form">
    <ms-form-section title="Sitzungen" text="Wie lange eine Anmeldung gilt." columns="2">
        <ms-field id="st-days" for="Input.SessionDays" type="number" suffix="Tage"></ms-field>
    </ms-form-section>
    <ms-form-section title="Belege" text="Wie Fotos von Kassenbons gespeichert werden.">
        <ms-field id="st-compress" for="Input.CompressReceipts" type="checkbox"></ms-field>
        <ms-field id="st-target" for="Input.ReceiptTargetKb" type="number" suffix="KB"
                  depends-on="Input.CompressReceipts" depends-value="true"></ms-field>
    </ms-form-section>
    <ms-button-row id="settings-buttons">…</ms-button-row>
</ms-form>
```

**Assistent** (`wizard="true"`, FORM-26 - Pflicht fuer eine Einrichtung in mehreren Schritten, z. B. "Neue Gruppe"): alle
Schritte in einem Formular; das Skript von MatUi zeigt einen Schritt, prueft ihn vor "Weiter", markiert den Balken und
setzt den Fokus. Ohne Skript stehen alle Schritte untereinander und "Fertig" sendet. `ms-form` zeichnet selbst: die
Statuszeile (`[data-wizard-status]`, "Schritt 1 von 3: Gruppe"), den Balken (`ol.mat-steps`), die Schritte und die Buttonzeile
(`mat-wizard__actions`: Weiter, Fertig, Ueberspringen nur bei einem optionalen Schritt, Zurueck, Abstand, Abbrechen).
Attribute: `wizard-title` (h2 ueber der Statuszeile; weglassen, wenn der h1 der Seite es schon sagt), `wizard-start`
(erster Schritt, ab 1), `submit-label` (Standard "Fertig"), `submit-icon` (Standard `check`), `cancel-url`, `cancel-label`
(Standard "Abbrechen"; ohne `cancel-url` kein Ausweg). Schreibt die Seite selbst `ms-button wizard="…"`, zeichnet das
Formular keine eigene Zeile.

`ms-wizard-step` (direktes Kind von `ms-form`): `label` (kurzer Name fuer Status und Balken), `title` (Ueberschrift, Standard
`label`), `icon`, `text` (ein, zwei Saetze), `optional` (`data-optional`: "Ueberspringen", nichts wird geprueft), `columns`,
`level` (Standard 2). Alle Felder aller Schritte werden gesendet; ein Schritt mit Fehler vom Server wird zuerst gezeigt.

```cshtml
<ms-card id="group-new-card">
    <ms-form id="group-new" wizard="true" submit-label="Gruppe anlegen" cancel-url="/Groups">
        <ms-wizard-step label="Gruppe" icon="users" text="Wie heißt die Gruppe, und worum geht es?">
            <ms-field id="gn-name" for="Input.Name"></ms-field>
            <ms-field id="gn-desc" for="Input.Description" type="textarea"></ms-field>
        </ms-wizard-step>
        <ms-wizard-step label="Währung" icon="dollar" text="In dieser Währung werden alle Beträge erfasst.">
            <ms-field id="gn-currency" for="Input.Currency" type="select" items="Model.Currencies"></ms-field>
        </ms-wizard-step>
        <ms-wizard-step label="Einladung" title="Andere einladen" icon="link" optional="true"
                        text="Optional. Der Link lässt sich später unter Teilen ändern.">
            <ms-field id="gn-invite" for="Input.InviteEnabled" type="checkbox"></ms-field>
        </ms-wizard-step>
    </ms-form>
</ms-card>
```

### ms-field
`for`, `name`, `type` (`text`, `textarea`, `select`, `checkbox`, `switch`, `radio`, `choices`, `file`, `money`, `number`,
`date`, `datetime`, `time`, `email`, `password`, `tel`, `url`, `search`, `color`, `month`, `hidden`, `static`), `label`,
`label-hidden`, `value`, `hint`, `placeholder`, `required`, `optional`, `readonly`, `disabled`, `min`/`max`/`step`,
`max-length`, `input-mode`, `pattern`, `rows`, `items` (auch `asp-items`), `choices`, `option-label`, `multiple`, `accept`,
`capture`, `camera` (Button "Foto aufnehmen"), `checked`, `currency` (Suffix bei `money`), `prefix`/`suffix`, `full-width`,
`depends-on`/`depends-value`, `no-validation`, `autofocus`, dazu die Attribute unten.
`type="static"` zeigt den Wert (oder den Kindinhalt) als nicht editierbaren Block. Geld ist ein Textfeld mit
`inputmode="decimal"`: Komma und Punkt gehen, `site.js` haelt den Wert mit Punkt (Modell-Binding).
**Namen und Ids bleiben, wie sie sind** (`js/offline-sync.js` liest `Input.*`); neue Typen erfinden keine eigenen Namen.

| Attribut / Typ | Wirkung |
| --- | --- |
| `type="choices"` | Karten zur Wahl (`fieldset.mat-fieldset > legend.mat-legend + div.mat-choices > label.mat-choice`): je Option ein Radio mit fettem Label und einer Zeile Erklaerung, fuer drei, vier Moeglichkeiten mit einem Satz. Optionen aus `choices` (`MsChoice(Value, Label, Hint, Icon, Disabled)`) oder `items`. Die Radios heissen wie das Feld und haben die Ids `{id}-{wert}` (z. B. `ef-mode-equal`) |
| `type="radio"` | Radios untereinander (`mat-checks`), mit `inline="true"` in einer Zeile (`mat-checks--inline`); `MsChoice.Hint` wird eine graue Zeile. Mehr als fuenf Moeglichkeiten: ein `select` (FORM-12) |
| `type="switch"` | Schalter (`label.mat-switch`, bool wie `checkbox`) **nur fuer etwas, das sofort gilt** (MatUi: ein Schalter braucht kein Speichern). In einem Formular mit "Speichern" ist es eine `checkbox` |
| `size="lg"` / `"sm"` | gross fuer das Hauptfeld einer Seite (der Betrag), klein fuer Zeilen und Leisten; in einer Eingabegruppe traegt die Gruppe die Groesse, bei Datum/Uhrzeit/Picker der Picker |
| `copy="true"` | Button "Kopieren" an der Eingabegruppe (`data-copy`, "Kopiert" als Tipp); bei `type="static"` ein schreibgeschuetztes Feld (wird nicht gesendet), bei `readonly` ein gesendetes. `copy-label`, `mono="true"` (Festbreite, fuer Links und Schluessel) |
| `picker="true"` (bei `select`) | Auswahl von MatUi (`data-picker="select"`, FORM-15): Optionen mit Beschreibung (`MsChoice.Hint`) und Bild (`MsChoice.Icon`), `search="true"` fuer ein Suchfeld, `clearable` (Standard: wenn nicht Pflicht), `option-label` wird der Platzhalter, `multiple` sendet die Werte mit Komma getrennt in **einem** Feld |
| `source-url` (bei `select`) | Liste ohne Grenze, auf dem Server gesucht (FORM-25, impliziert `picker`): GET `url?q=…&page=n` -> `{ "items": [{ "value", "name", "description" }], "more": bool, "total": n }`, nur Eintraege, die dieser Benutzer waehlen darf; der Server prueft den Wert erneut. Im Markup steht nur die gewaehlte Option: `items` mit der einen. `source-with` schickt weitere Felder mit |
| `bare="true"` | nur das Control, ohne `mat-field`, Hinweis und Fehlerzeile - fuer ein Feld in einer Zeile (`mat-item--field`). Das Label bleibt fuer Screenreader (`label.mat-sr-only`; eine Checkbox bekommt es als `aria-label`); `class` und weitere Attribute gehen auf das Control (z. B. `class="mat-item__check"`) |

```cshtml
<ms-field id="ef-amount" for="Input.Amount" type="money" currency="@Model.Input.Currency" size="lg"></ms-field>
<ms-field id="ef-mode" for="Input.ShareMode" type="choices" choices="Model.ShareModeChoices" full-width="true"></ms-field>
<ms-field id="gs-link" type="static" label="Einladungslink" value="@Model.InviteUrl" copy="true" mono="true"></ms-field>
@* UsersSourceUrl = /Groups/MemberEdit?groupId={id}&handler=Users; ChosenUser = nur die gewaehlte Option *@
<ms-field id="mf-user" for="Input.UserId" type="select" source-url="@Model.UsersSourceUrl"
          choices="Model.ChosenUser" option-label="Benutzer suchen"></ms-field>
<li class="mat-item mat-item--field">
    <div class="mat-item__main">
        <span class="mat-item__lead">
            <ms-field id="@($"{rowId}-in")" for="Input.Shares[index].IsIncluded" type="checkbox" bare="true"
                      label="@($"{line.DisplayName} beteiligen")" class="mat-item__check"></ms-field>
        </span>
        <span class="mat-item__body"><span class="mat-item__title">@line.DisplayName</span></span>
        <span class="mat-item__end">
            <ms-field id="@($"{rowId}-factor")" for="Input.Shares[index].ShareFactor" type="number" bare="true" size="sm"
                      label="@($"Anteil von {line.DisplayName}")" min="1" max="100"></ms-field>
        </span>
    </div>
</li>
```

### ms-button
`kind` (`primary`, `secondary` = Standard, `ghost`, `danger`), `label`, `icon`, `icon-end` (Icon hinter dem Text: "Weiter"
mit `arrow-right`), `icon-only` (das Label wird `aria-label` und Tooltip), `href` (dann `<a>`), `type`, `name`/`value`,
`handler`, `form-action`, `form`, `confirm`, `size` (`sm`, `lg`), `full-width`, `target`, `title`, `disabled`,
`end="true"` (`mat-btn--end`: der Ausweg ganz hinten in der Zeile, meist `kind="ghost"`), `wizard` (`next`, `back`, `skip`,
`submit`: ein Button des Assistenten mit `data-wizard-*`; Text, Icon, Art und `hidden` kommen vom Toolkit - nur noetig, wenn
die Seite die Zeile des Assistenten selbst schreibt).

### ms-card
`title`, `subtitle`, `icon`, `tone` (**nur** `accent` = Linie in der Akzentfarbe, hoechstens eine pro Seite; MatUi hat
keine roten, gelben oder gruenen Karten - jeder andere Ton ist ein Fehler), `badge` + `badge-tone` (ein Zustand im Kopf als
`ms-pill`, z. B. "Wird gelöscht" / `error`), `foot` (eine graue Zeile im Fuss) bzw. ein Kind `<ms-card-foot>` (beliebiger
Inhalt im `mat-card__foot`, steht immer nach dem Body), `href` (ganze Karte ist ein Link), `flush` (kein Innenabstand, z. B.
mit einer Zeilenliste oder Tabelle), `level`, `header-action-url`/`-icon`/`-label`. Was der Leser wissen muss, steht in
einem `ms-alert` in der Karte, nicht in ihrer Farbe.

```cshtml
<ms-card id="merge-source-card" title="@Model.Source.DisplayName" icon="user" badge="Wird gelöscht" badge-tone="error">…</ms-card>
<ms-card id="group-card" title="@g.Name" subtitle="@g.Description" href="@g.Url"
         foot="@($"{g.SpentText} ausgegeben · aktiv {g.LastActivityText}")">…</ms-card>
<ms-card id="group-edit-card">
    …
    <ms-card-foot><dl class="mat-kv"><dt>Angelegt</dt><dd>@Model.CreatedText</dd></dl></ms-card-foot>
</ms-card>
```

### ms-alert
`tone` (`info`, `success`, `warning`, `error`), `title`, `text`, `icon`, `dismissible`. Kindinhalt erlaubt. Jeder Hinweis
hat ein Icon und ein Wort - die Farbe ist nie das einzige Signal.

### ms-money
`cents` (Pflicht), `currency`, `show-sign` (Plus und gruen bei positiven Salden), `strong`. Negative Betraege sind rot.

### ms-avatar / ms-icon
`ms-avatar`: Initialen in der Akzenttoenung (`name`, `size` = `sm|md|lg|xl`, `you`, `status` = `ok|warn|error|off` als
Punkt an der Ecke, `status-label` = der Zustand in Worten, macht den Avatar zu einem Bild "Anna, online"). Es wird keine
Farbe pro Person erfunden. `ms-icon`: `name` (Pflicht), `label` (macht das Icon fuer Screenreader sichtbar); die Groesse
kommt von der Schrift um das Icon.

---

## 5a. Konventionen fuer Seiten

* **Tabellenzellen (TABLE-02):** jede `td` hat `data-label`. Die Namensspalte ist `class="mat-table__primary"` mit dem Link
  zum Datensatz (`<div class="mat-table__name"><a href>…</a></div>`; der Titel oeffnet die Zeile, LIST-09) - unter 720 px wird
  die Zeile damit eine Karte, die als Ganzes der Link ist. Die Aktionen stehen in
  `<td class="mat-table__cell-actions"><div class="mat-table__actions">…</div></td>` (Icon-Buttons `kind="ghost" size="sm"
  icon-only="true"`), sonst bekommen sie auf dem Handy keine eigene Zeile. Nebenspalten (Erstellt, Typ, Anzahl) tragen
  `mat-hide-sm` an `th` **und** `td`; ein Wert, der sein Label braucht ("Offen 12,40 €"), `mat-table__keep-label`. Zahlen
  `mat-num` (+ `mat-mono`). Zustand als `ms-pill` (TABLE-03). Eine leere Tabelle wird nicht gerendert (`@if (TotalCount > 0)`).
* **Kennzahlen:** eine `ms-stats`-Leiste ueber der Liste oder dem Inhalt, den sie zusammenfasst - keine Karten pro Zahl,
  kein `mat-kv` als Kachel, keine eigenen Hero-Bloecke.
* **Filter mit wenigen festen Werten:** ueber einer Liste **ohne** Werkzeugleiste (der Typ auf der Gruppenseite) ein
  `ms-seg` (Links mit `active`), nicht von Hand geschriebene `mat-tab`-Ternaries; mehr als vier Werte:
  `ms-tabs variant="pills"`. Hat die Liste eine `ms-toolbar`, gehoert jeder Filter dorthin (LIST-02/03): der Typ wird ein
  Radio im Filter-Dialog (`type="radio"`, wie auf der Historie), kein zweites Bedienelement zwischen Leiste und Liste.
* **Reiter einer Seite:** `ms-tabs` mit `count` statt "Mitglieder (5)" im Text.
* **Einrichtung in mehreren Schritten:** `ms-form wizard="true"` mit `ms-wizard-step` (FORM-26); Bearbeiten danach bleibt ein
  normales Formular.
* **Lange Formulare:** Karten mit eigenem Titel oder `ms-form-section`, `ms-button-row sticky="true"` (FORM-10).
* **Zustaende von Karten und Zeilen:** `ms-pill` (`badge` an `ms-card`), nie eine Kartenfarbe.
* **Leerzustand:** `first="true"` oder `reset-url` (LIST-11), siehe Abschnitt 3.

---

## 6. Icon-Namen

Jedes Symbol des Toolkit-Sprites (`wwwroot/matui/matui-icons.svg`, `<symbol id="mat-i-name">`) gilt unter seinem Namen -
`MsHtml` liest die Liste beim ersten Gebrauch aus dem Sprite (eine eingebettete Kopie in der Assembly), ein neues Icon einer
neuen MatUi-Version braucht keine Aenderung im Code. Auswahl: `home`, `users`, `user`, `plus`, `edit`, `trash`, `save`,
`back`, `search`, `filter`, `sliders`, `sort`, `menu`, `logout`, `login`, `link`, `external`, `settings`, `info`, `check`,
`check-circle`, `x`, `copy`, `calendar`, `download`, `upload`, `paperclip`, `list-checks`, `arrow-up`, `arrow-down`,
`arrow-right`, `dollar`, `clock`, `shield`, `alert`, `image`, `refresh`, `smartphone`, `monitor` ... Die alten MatSplit-Namen
werden abgebildet (`group` -> `users`, `history` -> `clock`, `admin` -> `shield`, `warning` -> `alert`, `close` -> `x`,
`forward` -> `arrow-right`, `receipt` -> `file-text`, `empty` -> `box`, `cog` -> `settings`). Was nicht im Toolkit ist, wird
in `_AppIcons.cshtml` gesucht: `camera`, `balance`, `merge`, `paypal`, `share`, `whatsapp`, `telegram`, `euro`, `ausgleich`,
`expense`, `logo`. Ein Test prueft, dass jedes Icon, das eine Seite nennt, in einem der beiden Sprites existiert, und dass
kein App-Icon von einem gleichnamigen Toolkit-Icon verdeckt wird. Ein Icon mit einer Bedeutung in der Oberflaeche
(speichern, loeschen ...) gehoert ins Toolkit (`ICON-02`), nicht nur in die App.

---

## 7. Klassen des Toolkits, die Seiten nutzen duerfen

| Klasse | Zweck |
| --- | --- |
| `mat-stack` | senkrechte Liste mit Standardabstand (`mat-stack--sm`, `--lg`) |
| `mat-row` | waagerechte, umbrechende Zeile (`mat-row--between`, `--nowrap`) |
| `mat-grid` `mat-grid--2` / `--3` | Kachelraster |
| `mat-kv` | Fakten `<dl><dt>/<dd>` |
| `mat-num` | rechtsbuendige Zahl |
| `mat-muted`, `mat-sr-only`, `mat-mono` | sekundaerer Text, nur fuer Screenreader, Festbreite |
| `mat-pill` | Zustand mit Text - ueber `ms-pill` |
| `mat-tag`, `mat-badge`, `mat-chip` | Kategorie, Zahl, aktives Werkzeug |
| `mat-tabs`, `mat-seg` | Reiter und Filter - ueber `ms-tabs` und `ms-seg` |
| `mat-stats` | Kennzahlen - ueber `ms-stats` |
| `mat-avatars` | Personen einer Gruppe - ueber `ms-avatars` |
| `mat-itemlist`, `mat-item` | Zeilenliste (`mat-item__lead/__body/__title/__text/__end/__note/__aside`, `mat-item--field`, `mat-itemlist__group/__divider`) |
| `mat-table__primary`, `mat-table__cell-actions`, `mat-table__keep-label`, `mat-hide-sm` | Zellen einer Tabelle (Abschnitt 5a) |
| `mat-setting` | Einstellungszeile: Text links, Schalter oder Button rechts |
| `mat-divider` | Trennlinie (statt eigener `hr`-Stile) |
| `mat-meter` + `data-value` | Balken (die Breite setzt das Skript) |
| `d-*` Hilfen `mat-d-none mat-d-md-inline-flex` | Anzeige nach Breite (`sm` 600, `md` 900, `lg` 1200 px) |
| Abstaende und Flex: `mat-mt-*`, `mat-gap-*`, `mat-flex-fill`, `mat-min-w-0`, `mat-ms-auto`, `mat-self-start` | statt eigener Hilfsklassen |

Eigene Klassen der App tragen das Praefix `ms-` (`ms-grouplist` fuer die Gruppenkarten, `ms-balance-hero` fuer die
Saldo-Kachel der Gruppe, `ms-share__*` fuer die Zeilen auf
*Gruppe teilen*, `ms-transfer` fuer "Von → An" der Zahlung, `ef-*` fuer die Aufteilung und die Belege der Ausgabe) und
stehen mit ihren Stilen in `app.css`. Was eine `mat-*`-Klasse oder ein `ms-*`-Control kann, wird nicht in `app.css`
nachgebaut. Zwei Korrekturen an MatUi 0.12 stehen bis zu einer neuen Version des Toolkits in `app.css`: Avatar-Stapel
ueberlappen nur um den Ring (`.mat-avatars > .mat-avatar + .mat-avatar`, sonst sind Initialen verdeckt), und verlinkte
Karten sowie das aktive Segment zeigen den Fokusring (`:focus-visible`, A11Y-01).

Wiederverwendete Teile der Gruppenseiten (Gruppe, Kontostand, Nur-Lese-Ansicht) sind Partials mit einem Nur-Lese-Schalter:
`Pages/Groups/_TransactionList.cshtml` (Transaktionen nach Tagen), `_MemberBalances.cshtml` (Saldo je Mitglied),
`_Settlements.cshtml` (Ausgleichszahlungen); ihre Modelle und die gemeinsamen Texte (`GroupText`: Tage, Saldo in Worten,
Initialen) stehen in `Pages/Groups/GroupViews.cs`.

---

## 8. JavaScript-Hooks

MatUi (`matui.js`) liefert: Theme-Button (`data-theme-toggle`, `data-theme-save-url`), Drawer (`data-nav-toggle`),
Dialoge (`data-dialog-open`, `data-dialog-close`, `data-confirm`), Menues (`data-menu-toggle`), Pruefung und
Zusammenfassung, abhaengige Felder (`data-show-if`), Kopieren (`data-copy="text|#id"`), Meldungen schliessen
(`data-dismiss`), Toasts (`MatUi.toast`), Tastenkuerzel (`/` = Suche). `site.js` ergaenzt nur:

| Attribut | Wirkung |
| --- | --- |
| `data-ms-share` + `data-ms-share-url` / `-title` / `-text` | Web-Share-Dialog des Geraets, sonst WhatsApp |
| `data-ms-camera="fileInputId"` | Kamera-Aufnahme mit `getUserMedia`, Fallback Datei-Dialog |
| `data-ms-money` | Komma im Geldfeld wird live zum Punkt |
| `data-ms-receipt` (`receipt-capture.js`) | Beleg: Groessenpruefung, Verkleinern, Vorschau, Kamera |

Am `<html>`: `data-standalone="true"` (laeuft vom Home-Bildschirm), `data-platform="ios|android"`, `--ms-keyboard-inset`
(Hoehe der Bildschirmtastatur), `html.ms-keyboard-open`.

---

## 9. Anti-Patterns

* Kein `<table>` ohne `ms-table`, kein `<form>` ohne `ms-form` (Pruefung, Token, Raster).
* Keine Inline-Styles, keine Farbwerte, keine Verlaeufe/Schatten - nur Tokens (`var(--mat-...)`) in `app.css`.
* Kein `window.confirm`/`alert`/`prompt` - `confirm="..."` am Button, im Skript `MatUi.confirm`.
* Keine externen Fonts, Icons oder Skripte (Offline-/PWA-Faehigkeit); das Toolkit wird kopiert, nicht verlinkt.
* Keine `double`/`decimal`-Felder fuer gespeicherte Betraege - `long` Cent.
* Kein `asp-page`/`asp-route` in den Shared-Partials: Menue und Breadcrumb nutzen feste Pfade.
* Keine eigene Ueberschrift, die den `h1` der Seite wiederholt.
* Kein Zustand als Kartenfarbe (`tone="danger"` gibt es nicht) - `badge`/`ms-pill` und Worte.
* Keine Kennzahl-Karten und keine von Hand geschriebenen Filter-Reiter (`class="mat-tab@(… ? " is-active" : "")"`) -
  `ms-stats`, `ms-seg`, `ms-tabs`.
* Keine Aktionszelle ohne `mat-table__cell-actions`, keine Namensspalte ohne `mat-table__primary`.
* Keine Einrichtung in mehreren Schritten als ein langes Formular oder mehrere Seiten ohne Balken - `wizard="true"`.
* Keine `mat-option`-Liste als Formular-Radio (das ist die Optionsliste der Dialoge) - `type="choices"` oder `type="radio"`.

---

## 10. Validierung im Detail

* `ms-form` setzt immer `novalidate`: die Blasen des Browsers (englisch, nicht stylebar) sind aus. MatUi prueft beim
  Absenden die nativen Regeln der Felder und schreibt die Meldung in die reservierte Zeile unter dem Feld (`mat-error`),
  setzt `is-invalid` und fuellt die Zusammenfassung mit Links auf die Felder.
* Die Meldungen kommen aus `ErrorMessage` der DataAnnotation - **immer deutsch setzen**:

  ```csharp
  [Required(ErrorMessage = "Bitte eine Beschreibung angeben.")]
  [StringLength(120, ErrorMessage = "Maximal 120 Zeichen.")]
  [Display(Name = "Beschreibung")]
  public string Description { get; set; } = string.Empty;
  ```
* Texte, die das Toolkit selbst schreibt (Dialog-Knoepfe, "Kopiert", Standardmeldungen), stehen als `data-*` am `<html>`
  (`MsUi.ToolkitTexts`, Deutsch). Assistent (`data-wz-*`), Upload (`data-up-*`), Picker (`data-pk-*`), Stepper
  (`data-stp-*`), Zeilenlisten (`data-il-*`), Suche, Slider, Bewertung, Baum, Karussell und Kalender bringen ihr Deutsch in
  `matui.js` selbst mit (gewaehlt ueber `lang="de"`); ein Test meldet, wenn eine dieser Tabellen fehlt. Ein einzelner Text
  wird nur ueberschrieben, wenn er fuer MatSplit nicht passt.
* Checkboxen und Schalter sind nie Pflicht (ein leeres Kaestchen postet `false`). Bei `choices`/`radio` traegt das erste
  Radio die Regel des Modells (`required` + Meldung); MatUi prueft eine Gruppe einmal und nennt sie mit ihrer Legende.
* Serverseitig gilt weiter `ModelState.IsValid`; die Fehler landen im Feld (`is-invalid` + Text, `aria-invalid="true"`
  am Control bzw. am ersten Radio) und in der Zusammenfassung als Links auf die Felder ("Label: Meldung"); das erste
  fehlerhafte Feld bekommt den Fokus (`autofocus`, nicht in einer Werkzeugleiste).
* `data-msg-*` an einem `ms-field` (z. B. `required="true" data-msg-required="Bitte einen Namen eingeben."`) landet am
  Control, wo MatUi es liest, nicht am Wrapper.

---

## 11. Was das Layout mitbringt (nicht selbst bauen)

* Menue links (`aside.mat-nav#mat-nav` steht in `_Layout`, der Inhalt in `_Menu`): Logo, die Hauptaktion
  "Ausgabe erfassen" ganz oben (SHELL-19; in einer Gruppe fuer diese Gruppe, sonst `/Groups/Expenses/New`), Gruppen (mit
  Plus). Administratoren haben zwei Menues (SHELL-15): "Gruppen" und "Administration", gewechselt ueber den Umschalter
  von MatUi am Ende des Menues (`data-nav-panel`, `data-nav-set`); unter `/Admin` ist die Administration offen. Unten
  Benutzer (das Benutzermenue mit Konto und Abmelden steht direkt in `_Layout`),
  Theme-Button (System, Hell, Dunkel; wird im Konto gespeichert), Version. Auf dem Handy ein Drawer, dessen Logo und X
  sichtbar bleiben.
* Kopfleiste mit Burger, Brotkrumen und den Aktionen der Seite; Seitenkopf mit `h1` und einer Zeile; Fussleiste.
  `/Account/*` bekommt die schmale Spalte (`mat-page--narrow`, SHELL-10).
* Icon-Sprites, PWA-Metatags, Manifest, Offline-Balken, Installationshinweis (nur in der App, nicht auf Seiten ohne
  Menue); den Service Worker registriert `js/site.js`.
* Flash-Meldungen aus TempData.
* Sichere Bereiche (Notch, Home-Indikator, Aussparung im Querformat) und die Anpassung an die Bildschirmtastatur -
  siehe [pwa.md](pwa.md).

Seiten fuellen also nur `ViewData`/`TempData` (Abschnitt 2) und rendern ihren Inhalt mit den Controls - kein eigenes
`<html>`, `<head>`, Menue oder Header.

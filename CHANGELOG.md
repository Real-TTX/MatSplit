# Changelog

Alle nennenswerten Aenderungen an MatSplit werden hier dokumentiert.
Format orientiert an [Keep a Changelog](https://keepachangelog.com/de/1.1.0/),
Versionierung nach dem in der [README](README.md#versionierungsschema) beschriebenen Schema
(`<major>.<minor>.<run_number>-<yyyyMMdd>`).

## [Unreleased]

### Hinzugefuegt

- **Die Menues von MatSplit in der Statusleiste von MatOS** (wie die Menueleiste eines Mac, MatDesign docs/PLATFORM.md "The menus of the window in front"):
  *MatSplit* (Profil, Administration), *Datei* (Ausgabe erfassen, Neue Gruppe), *Gruppe* bei einer offenen Gruppe (Uebersicht, Ausgaben, Zahlungen,
  Saldo, Verlauf, Teilen, Einstellungen) und *Gehe zu* (Meine Gruppen und jede Gruppe). `Ui/AppMenus`, im Layout als `<template data-app-menu>`.

### Geaendert

- MatUi 0.12.0 mit `MatUi.appMenu` (aus MatDesign PR #7, `feature/app-menu`; beim naechsten Release von MatUi neu kopieren) und MatPlatform 2.5.0
  (`data-app-shell` aus `MAT_FRAME_ANCESTORS`: MatSplit antwortet nur MatOS).

### Geplant

- Bestehende Benutzer per E-Mail in Gruppen einladen (aktuell: Einladungslink).
- Export der Gruppenhistorie (CSV/PDF).
- EF-Core-Migrations als Ersatz fuer `EnsureCreated()`.

## [0.8.0] - 2026-11-29

### Hinzugefuegt

- **MatSplit auf dem Home-Screen von MatOS** (vormals Mattiverse, Plattform-Vertrag 2): ein Launcher *MatSplit*
  (oeffnet *Meine Gruppen*) mit den Schnellaktionen *Neue Ausgabe*, *Neue Gruppe*, *Meine Gruppen* und *Mein Konto*,
  dazu drei Widgets nur fuer Administratoren aus den Kacheln: *Geteilte Ausgaben* (Gruppen, Personen, Ausgaben der
  letzten 30 Tage, offene Ausgleichszahlungen), *Letzte Buchung* und die Liste *Letzte Ausgaben*
  (`GET /api/widgets/recentExpenses`, die acht neuesten Ausgaben mit ihrer Gruppe; nur mit dem Schluessel oder dem
  Token einer Maschine, nie mit Einladungs- oder Nur-Lese-Link).
- **Administration → Verbindungen** (`/Admin/Connections`, nur Administratoren): zeigt, was MatSplit nutzt (die
  Anmeldung ueber MatIdentity, `identity.oidc`) und was es dem Home-Screen beitraegt; immer auf Deutsch. Das JSON
  dazu liefert `GET /api/connections`.
- **Neue Ausgabe ohne Gruppe** (`/Groups/Expenses/New`, das Ziel der Schnellaktion): mit genau einer Gruppe direkt
  ins Ausgabenformular, mit mehreren die Auswahl der eigenen Gruppen (Mitglieder und eigener Saldo), ohne Gruppe der
  Weg zur ersten Gruppe.
- `MAT_FRAME_ANCESTORS`: MatOS darf MatSplit in seinem Fenster zeigen (`Content-Security-Policy: frame-ancestors`,
  kein `X-Frame-Options`). `MAT_PUBLIC_URL`: Einladungs- und Nur-Lese-Links beginnen mit dieser Adresse statt mit
  der des Aufrufs. `MAT_INTERNAL_URL` wird angenommen. Alle drei setzt MatOS bei der Installation; ohne sie bleibt
  alles wie bisher.
- **Tag-Helper fuer die Controls von MatUi 0.12** (`docs/ui-controls.md`): `ms-stats`/`ms-stat` (Kennzahlen-Leiste),
  `ms-seg`/`ms-seg-item` (segmentierte Auswahl, Links oder Umschalter), `ms-tabs`/`ms-tab` (Reiter als Links, mit Zahl),
  `ms-pill` (Zustand in Worten), `ms-avatars` (Stapel mit "+n"), `ms-form-section`, `ms-card-foot` und der Assistent
  `ms-form wizard="true"` mit `ms-wizard-step` (Statuszeile, Schrittbalken, Buttonzeile, FORM-26).
- `ms-field`: `type="choices"` (Karten zur Wahl, `MsChoice`), `type="radio"` (auch `inline`), `type="switch"`,
  `size="lg|sm"`, `copy="true"` (Eingabegruppe mit Kopieren), Auswahl als Picker (`picker`, `search`) und aus dem Server
  (`source-url`, FORM-25), `bare="true"` fuer Felder in Zeilen. `ms-empty-state`: `first`, `framed`, `reset-url`.
  `ms-toolbar`: `count`/`total`/`info` (LIST-12). `ms-table`: `scroll`. `ms-button`: `end`, `icon-end`, `wizard`.
  `ms-avatar`: `size="xl"`, `status`. `ms-card`: `badge`/`badge-tone`, `foot`.
- Tests fuer das Markup der Controls (`UiTagHelperTests`), u. a. dass jedes Icon, das eine Seite nennt, existiert.

### Geaendert

- **MatPlatform 2.4.0** (vorher 1.4.0, Kopie unter `src/MatSplit.Web/MatPlatform/`): `GET /api` sagt `"contract": 2`
  und nennt `consumes` (`identity.oidc`, optional) und `contributes`; neu sind `/api/connections`,
  `/api/widgets/{id}`, `/api/bindings` und `/api/quotas/{subject}` (MatSplit bietet nichts an und hat keine
  Kontingente). Die Verbindungen und was MatIdentity zu einer Person sagt liegen unter `/data/matplatform/`.
- Die Meldungen von `PUT /api/configure` und `POST /api/actions/cleanupSessions` folgen `Accept-Language`
  (MatOS fragt auf Englisch).
- Die Zahlen von `GET /api/state` werden hoechstens alle 30 Sekunden neu gezaehlt (die Widgets fragen oft).
- **MatUi 0.12.0** (vorher 0.8.2): die ganze Kopie unter `wwwroot/matui/`. Neu nutzbar sind u. a. die
  Kennzahlen-Leiste (`mat-stats`), der Assistent (`mat-wizard`), Auswahllisten aus dem Server (FORM-25) und
  `mat-auth__card--wide`; ein POST-Formular wird nur einmal gesendet.
- **Die ganze Oberflaeche neu mit den Controls von MatUi 0.12:**
  - *Meine Gruppen*: Kennzahlen ueber alle Gruppen (Du bekommst, Du schuldest, Offene Ausgleiche, Gruppen; Waehrungen
    getrennt), Gruppenkarten mit Initialen, Saldo mit Status-Pill, Mitglieder-Avataren und "aktiv vor ..."; der unklare
    Balken entfaellt, die Werkzeugleiste zeigt die Anzahl.
  - *Gruppe*: Kennzahlen statt Hero-Karte, der eigene Saldo steht gross vorne und fuehrt zum Kontostand; Reiter mit
    Zaehlern, Filter als Segmente, Transaktionen nach Tagen gruppiert, Mitgliederzeilen mit Admin-/Gast-Pill und fuer
    Verwalter als ganze Zeile zum Bearbeiten. *Kontostand*: Ausgleichszahlungen zuerst mit Personen-Paar,
    "Du zahlst"/"Du bekommst" und PayPal-Link; die Rueckfrage zu "Als bezahlt verbuchen" nennt, wer an wen zahlt.
    Die *Nur-Lese-Ansicht* sieht genauso aus, nur ohne Bearbeiten.
  - *Ausgabe erfassen*: drei Karten (Ausgabe, Aufteilung, Beleg), Betrag als grosses Feld, die Speichern-Leiste bleibt
    auf dem Handy unten; Aufteilung als Auswahlkarten, jedes Mitglied als Zeile mit Avatar, Haken, Stepper oder festem
    Betrag und live berechnetem Anteil; "noch zu verteilen" farbig mit Symbol; verwendete Kategorien als
    Schnellauswahl; Belege als Galerie. *Zahlung*: "Von" und "An" mit Richtungspfeil.
  - *Mitglied hinzufuegen*: "Neue Person" oder "Bestehender Benutzer"; bestehende Benutzer werden auf dem Server gesucht
    statt aus einer Liste aller Benutzer gewaehlt, die Auswahl wird beim Speichern erneut geprueft.
  - *Neue Gruppe* als Assistent in vier Schritten (Gruppe, Waehrung, Mitglieder ohne Konto per Namen, Einladungslink);
    *Gruppe bearbeiten* als schlichtes Formular, Einladungslink mit Kopieren, falscher QR-Hinweis entfernt.
    *Gruppe teilen*: drei Karten (Einladungslink, Link verwalten, Nur-Lese-Link) mit Status als Pill.
    *Historie*: Aktivitaetsverlauf nach Tagen statt Tabelle, Filter als Segmente.
  - *Menue*: "Ausgabe erfassen" als Hauptaktion ganz oben (in einer Gruppe direkt fuer diese Gruppe). Anmelden,
    Einladung, Abmelden, Fehlerseiten und "Kein Zugriff" sind eine Karte mit Logo; Abmelden fragt nicht mehr doppelt.
    *Konto*: Kopf mit Avatar, Design als Umschalter System/Hell/Dunkel (gilt sofort, Speichern ueberschreibt es nicht
    mehr), Passwort als eigener Abschnitt, angemeldete Geraete als Liste.
  - *Administration*: Kennzahlen-Leiste und eine Karte "System & Konfiguration"; Benutzer- und Gruppenliste mit Avatar
    und Name als Link, Status-Pills und Karten auf dem Handy; *Benutzer zusammenfuehren* sucht Quelle und Ziel auf dem
    Server und zeigt die Schritte; *Einstellungen* in Abschnitten.
  - Keine Inline-Skripte mehr (Layout, Ausgabe, Konto, Offline-Seite: `js/expense-split.js`, `js/profile.js`,
    `js/offline-page.js`); Service-Worker-Cache `v10`.
- Administratoren haben zwei Menues, "Gruppen" und "Administration", mit dem Umschalter von MatUi am Ende des Menues
  (SHELL-15); unter `/Admin` ist die Administration offen.
- *Historie*: der Typ (Alle, Ausgaben, Zahlungen, Mitglieder) ist ein Filter der Werkzeugleiste statt eines zweiten
  Bedienelements ueber der Liste.
- *Mitglied hinzufuegen*: die Suche nach bestehenden Benutzern zeigt Gruppen-Admins die E-Mail-Adresse nur maskiert
  (`a***@beispiel.de`); Administratoren sehen sie ganz, gesucht wird weiter ueber die ganze Adresse.
- Fehler vom Server sind fuer Screenreader am Feld markiert (`aria-invalid`), die Zusammenfassung verlinkt die Felder,
  und das erste fehlerhafte Feld hat den Fokus. Verlinkte Karten und das aktive Segment zeigen den Fokusring.
- Ohne `MAT_FRAME_ANCESTORS` traegt jede Antwort `X-Frame-Options: SAMEORIGIN` (vorher nur Seiten mit Formular), damit
  MatSplit nicht in fremde Seiten eingebettet werden kann; mit der Variable gilt wie bisher `frame-ancestors`.
- Das Menue fragt die Gruppen-Adminrechte nicht mehr bei jeder Seite fuer jede Gruppe einzeln ab.
- Die Icon-Namen des Toolkits liest `MsHtml` aus `matui-icons.svg` statt aus einer Handliste: das Icon am Button
  "Mit MatIdentity anmelden" (`login`) ist wieder sichtbar, alle Icons von MatUi 0.12 sind nutzbar.
- `ms-card tone` kennt nur noch `accent` (die einzige Kartenvariante von MatUi); ein anderer Ton bricht mit einer Meldung ab.
  *Benutzer zusammenfuehren* zeigt Quelle, Ziel und Bestaetigung jetzt mit einem Zustand im Kartenkopf
  ("Wird geloescht", "Bleibt", "Nicht umkehrbar") statt mit Toenen, die nie gezeichnet wurden.
- `ms-card` und `ms-list` nutzen Klassen von MatUi statt `ms-card-text`, `ms-card-action` und `ms-list-title`; diese
  Regeln und der Notbehelf fuer `mat-input-icon--end` (in MatUi 0.8.1 behoben) sind aus `app.css` entfernt.

### Behoben

- Das Blaettern durch die Transaktionen einer Gruppe (`?page=2`) funktioniert wieder.
- Die Fussleiste steht auf breiten Bildschirmen wieder buendig mit dem Inhalt.
- "Dein Anteil" der Gruppe zaehlt empfangene Zahlungen nicht mehr mit (wie auf dem Kontostand).
- Eine Seitenzahl hinter der letzten Seite zeigt die letzte Seite statt einer leeren Liste.
- Die Rueckfrage zum Loeschen einer Zahlung oder Ausgabe nennt nach einem abgelehnten Speichern die gespeicherten Werte,
  nicht die eingegebenen.
- Der Statusfilter der Benutzer- und Gruppenliste meldet nach einer Suche nicht mehr "Dieses Feld darf nicht leer sein.".

## [0.7.0] - 2026-11-26

### Hinzugefuegt

- **Plattform-Vertrag der Mat-Apps** (MatDesign `docs/PLATFORM.md`): `GET /api` (MatApiDefinition mit
  Kacheln, Einstellungen, Aktionen und den Rollen `admin` / `user`), `GET /api/health` (Datenbank-Pruefung,
  503 bei `down`), `GET /api/state`, `GET|PUT /api/configure` und `POST /api/actions/{id}`, geschuetzt mit
  `X-Api-Key` = `MAT_API_KEY` oder einem Bearer-Token von MatIdentity. Die Einstellungen prueft dieselbe
  Regel wie *Administration → Einstellungen* (`AppConfigRules`).
- **Anmeldung ueber MatIdentity** (optional, `MATIDENTITY_AUTHORITY`, `MATIDENTITY_CLIENT_ID`,
  `MATIDENTITY_CLIENT_SECRET`, `MATIDENTITY_INTERNAL_URL`): automatische Weiterleitung, lokale Anmeldung unter
  `/Account/Login?local=1`, Zuordnung per `sub` bzw. E-Mail, Rolle aus dem Claim `role`, Abmelden auch bei
  MatIdentity. Einladungslinks, Gaeste und der Nur-Lese-Link bleiben unveraendert.
- **Installation ohne Bildschirm** (`MATSPLIT_ADMIN_PASSWORD`): der Administrator `admin`, der angelegt wird,
  solange es keinen gibt, bekommt dieses Passwort statt `admin` (Mattiverse setzt einen erzeugten Wert). Ohne die
  Variable bleibt es bei `admin` / `admin`; das Passwort eines bestehenden Kontos wird nie geaendert.
- Testprojekt `tests/MatSplit.Tests`.

### Geaendert

- **Back-Channel-Logout** (MatPlatform **1.4.0**): `POST /signout-backchannel` nimmt das Logout-Token von
  MatIdentity an. Mit `sid` endet die MatSplit-Sitzung, die damit begann (neue Spalte
  `UserSessions.IdentitySessionId`, per `SchemaUpgrader`), mit `sub` allein jede Sitzung des Benutzers; der
  naechste Request dieses Browsers ist abgemeldet. Verlaufseintrag "Abgemeldet".
- Der Docker-`HEALTHCHECK` ruft `/api/health` auf; `/health` bleibt erhalten.
- Plattform-Vertrag und Anmeldung ueber MatIdentity kommen aus dem gemeinsamen Paket **MatPlatform 1.4.0** von
  MatDesign (Kopie unter `src/MatSplit.Web/MatPlatform/`); die eigenen Kopien (`MatApiDefinition.cs`,
  `PlatformEndpoints.cs`, `ApiAccess.cs`, `MatIdentityAuthentication.cs`, ...) sind entfernt. Das JSON von `/api`,
  `/api/state` und `/api/configure` bleibt gleich (ein Test haelt es fest); Umlaute stehen jetzt unmaskiert im JSON,
  `GET /api/state/{key}` schreibt `"value": null` statt es wegzulassen, und die Meldungen von 404 folgen
  `Accept-Language`.
- Hinter einem TLS-Proxy (Matcad) kommt das Schema bei der Anmeldung ueber MatIdentity aus `X-Forwarded-Proto`
  (MatPlatform **1.2.0**): die `redirect_uri` ist `https://...` und die Correlation-Cookies sind `Secure`. Nur das
  Schema; Client-Adresse und Host bleiben bei der eigenen Proxy-Regel.
- **MatUi 0.8.2** (vorher 0.1.0): die ganze Kopie unter `wwwroot/matui/` samt `matui.manifest.json` und
  `CHANGELOG.md`, damit `tools/matui-check.js` von MatDesign den Stand pruefen kann. Mit dabei u. a. Tabellen als
  Datensatz-Karten auf dem Handy, Toasts, die nicht mehr im Weg stehen, und 16 px in allen Feldern auf
  Touch-Geraeten (die eigene Regel in `app.css` dafuer ist entfernt); seit 0.8.2 scrollt das Dokument der
  App-Shell nie als Ganzes. Service-Worker-Cache `v9`.
- **Eingabefelder sind durchgehend MatUi-Controls** (`ms-field`): Datum im Datums-Picker (`data-picker="date"`,
  Kalender auf Deutsch, Leeren bei optionalen Feldern), Zahlen im Stepper mit Minus/Plus (Einstellungen,
  Personenzahl, Anteile je Mitglied), Passwoerter mit Auge zum Anzeigen, das Belegfoto im Datei-Upload mit
  Ablagezone, Vorschaubild, Entfernen, Einfuegen aus der Zwischenablage und der Groessengrenze in Worten. Die
  gesendeten Werte sind unveraendert (ISO-Datum, Zahl, Datei).
- Belegfoto: `receipt-capture.js` verkleinert nur noch und oeffnet die Kamera, jetzt in einem MatUi-Dialog;
  ein Handyfoto ueber der Groessengrenze wird verkleinert und dann doch angenommen. Die nicht benutzte zweite
  Kamera in `site.js` ist entfernt.

### Sicherheit

- **Anmeldung ueber MatIdentity verknuepft ein Konto nicht mehr allein ueber die E-Mail-Adresse.** Wer die
  Adresse eines anderen in sein eigenes Profil schrieb, haette dessen erste Anmeldung ueber MatIdentity in
  sein Konto bekommen. Jetzt fuehrt ein Treffer per E-Mail auf `/Account/Login?local=1&link=1`: erst die
  Anmeldung genau dieses Kontos mit seinem Passwort verknuepft es; ein anderes Konto verknuepft nichts,
  *Abbrechen* verwirft die Anfrage (10 Minuten gueltig). Ein Konto ohne Passwort (Link-Gast) wird nie
  verknuepft. MatPlatform **1.1.0** (`MatIdentityPendingLink`, `MatIdentitySignInResult.LinkRequired`).

### Hinweise

- Neue Spalte `Users.ExternalSubject`. Sie wird beim Start in bestehenden Datenbanken automatisch
  ergaenzt (`Data/SchemaUpgrader.cs`, idempotent) – kein manueller Eingriff noetig.

## [0.6.0] - 2026-10-14

### Geaendert

- **Design: MatDesign uebernommen** (MatUi 0.1.0, Kopie unter `wwwroot/matui/`). Die eigene Oberflaeche
  (`theme.css`, `controls.css`, `layout.css`, `mobile.css`, `scrollbars.css` und die Oberflaechen-Teile von
  `site.js`) ist durch das Toolkit ersetzt: Menue links mit Logo, Gruppen und Administration, Kopfleiste mit
  Brotkrumen und den Aktionen der Seite (die wichtigste als Akzent-Icon), Benutzermenue mit Konto/Abmelden und
  3-Zustands-Theme-Button am Fuss des Menues, flacher Look ohne Verlaeufe, Akzentfarbe `#bf5610` (Registry von
  MatDesign), Hell/Dunkel aus einem Satz Tokens. Die `ms-*`-Tag-Helper bleiben, rendern aber `mat-*`-Markup;
  alle Seiten sind darauf umgestellt, die eigenen Seitenstile stehen gesammelt in `wwwroot/css/app.css`.
- **Listen**: Suche als Feld in der Werkzeugleiste, Filter und Sortierung als Dialoge (auf dem Handy
  Vollbild), aktive Werkzeuge als entfernbare Chips. Transaktionen, Mitglieder, Salden und
  Ausgleichszahlungen sind Zeilenlisten, Gruppen sind Karten mit Verbrauchsbalken.
- **Formulare**: Pruefung im Browser durch MatUi mit den deutschen Meldungen aus den DataAnnotations,
  Zusammenfassung oben, abhaengige Felder (`data-show-if`), Rueckfragen als Dialog statt Browser-Dialog.
- Das Farbschema des Kontos wird auf jeder Seite als `data-theme` geschrieben (auch „System“); ein im Browser
  gemerkter Wert ueberschreibt es nicht mehr.

### PWA (iOS und Android)

- **Sichere Bereiche**: `viewport-fit=cover` mit `env(safe-area-inset-*)` an allen vier Kanten - Notch/Dynamic
  Island oben, Home-Indikator unten, Aussparung seitlich im Querformat (Menue, Kopfleiste, Seite, Fussleiste,
  Dialoge, Offline-Balken, Installationshinweis, Kamera-Ansicht).
- **Vollbild ohne toten Streifen**: die Shell ist an die vier Bildschirmkanten gepinnt (`position: fixed`), weil
  `100vh`/`100dvh` in einer installierten iOS-App zu kurz ausfallen. Die Bildschirmtastatur schiebt den unteren
  Rand hoch (`visualViewport`), sodass das fokussierte Feld nie dahinter liegt.
- **Statusleiste**: `theme-color` folgt der Kopfleiste des tatsaechlich angezeigten Themes (auch bei Hell/Dunkel
  gegen das System); iOS nutzt `default` (lesbare Statusleiste).
- **Icons**: neues flaches Logo (Akzent-Kachel mit geteilter Scheibe); `icon-192/512` (any), eigene
  **maskable**-Icons mit Schutzzone, `apple-touch-icon` ohne Transparenz, Favicon als SVG und PNG.
- **iOS-Startbilder** (`apple-touch-startup-image`, hell und dunkel, iPhone und iPad) - kein weisser Blitz beim Start.
- Installationshinweis fuer iOS als Schritt-fuer-Schritt-Anleitung mit dem Teilen-Symbol (auch fuer andere
  iOS-Browser ab 16.4, nicht in In-App-Browsern); der Android-Prompt bleibt.
- Manifest mit getrennten `any`-/`maskable`-Icons, `launch_handler` und Farben passend zur Kopfleiste; Offline-Seite
  im neuen Design; Service-Worker-Cache v8 mit den MatUi-Dateien im Precache.

### Behoben

- Felder sind auf Touch-Geraeten mindestens 16 px gross (MatUi setzt 15 px, iOS zoomte dann beim Fokus).

## [0.5.0] - 2026-08-31

### Geaendert

- **Nur-Lese-Ansicht** (`/View`) neu gestaltet: Zusammenfassung mit Kennzahlen, Pill-Tabs
  „Transaktionen"/„Mitglieder" und Typ-Filter (Alle/Ausgaben/Zahlungen) — Ausgaben im Fokus.

### Behoben

- **Betraege mit Komma**: Geld-Eingabefelder akzeptieren jetzt Komma **und** Punkt als
  Dezimaltrenner (Text-Feld mit `inputmode=decimal`, Normalisierung auf den invarianten Punkt).
- **Auto-Zoom auf dem Handy**: Formularfelder sind auf kleinen Screens mindestens 16px gross,
  dazu `touch-action: manipulation` — kein Zoom mehr beim Antippen eines Feldes oder per Doppeltipp.
- Service-Worker-Cache-Version erhoeht (v7), damit installierte PWAs CSS/JS nach einem Update
  frisch laden.

## [0.4.0] - 2026-08-30

### Hinzugefuegt

- **Verwaltete Mitglieder ohne eigenen Zugang**: Ein Gruppen-Admin kann beim „Mitglied
  hinzufuegen" eine Person direkt per **Name** anlegen (kein Login, kein Konto, nur in
  dieser Gruppe) und alle Ausgaben/Anteile auf ihren Namen buchen. Zusammen mit dem
  Nur-Lese-Link laesst sich eine Gruppe so zentral verwalten und transparent teilen.

## [0.3.0] - 2026-08-27

### Hinzugefuegt

- **Nur-Lese-Link** je Gruppe: eine oeffentliche, schreibgeschuetzte Ansicht
  (`/View?token=...`) mit Kontostand, Ausgleich, Transaktionen und Mitgliedern — ohne
  Login, ohne Beitritt, ohne Bearbeiten. Eigener Token, standardmaessig aus, jederzeit
  deaktivier- und neu erzeugbar; Verwaltung auf `/Groups/Share`.

### Hinweise

- Schema-Erweiterung an `Group` (`ReadOnlyToken`, `ReadOnlyEnabled`). Da das Schema per
  `EnsureCreated()` entsteht, muss eine **bestehende** Datenbank neu angelegt oder die
  Spalte manuell nachgezogen werden.

## [0.2.0] - 2026-08-26

Grosses UI-Redesign nach Mockup: hub-zentrierte Navigation, mobil-first, dazu
Beleg-Komprimierung und geschaerfte Gaeste-Rechte.

### Hinzugefuegt

- **Gruppen-Hub** (`/Groups/Details`) als zentraler Einstieg: grosser Kontostand-Hero,
  Pill-Tabs "Transaktionen" und "Mitglieder", kombinierte Transaktionsliste (Ausgaben +
  Zahlungen chronologisch) und Icon-Zugaenge zu Historie, Teilen und Verwaltung.
- **Gruppe teilen** (`/Groups/Share`): eigener Bildschirm mit Einladungslink, Kopieren,
  WhatsApp-/Telegram-Verknuepfungen und der Link-Verwaltung (aktivieren, neu erzeugen).
- **Mitglieder-Filter** im Hub: Alle / Admins / Benutzer / Anonyme.
- **Ausgaben-Editor**: Live-Vorschau des Anteils je Person im Modus "Individuelle Anteile".
- **Beleg-Komprimierung**: Fotos werden im Browser vor dem Upload verkleinert; per
  Einstellung schaltbar mit Zielgroesse in KB (Standard 500 KB).
- Neue Controls: `<ms-avatar>` (deterministische Initialen), Icon-Sprite u. a. mit
  `ausgleich` (Zahlung) und `cog` (Verwaltung), sowie ein `TransactionService`.

### Geaendert

- **Startseite** ist die Gruppen-Uebersicht ("Meine Gruppen"); das Seitenmenue zeigt die
  Gruppen flach ohne Untermenue, jede verlinkt direkt auf ihren Hub.
- Separate Seite `/Groups/Members` entfernt — Mitgliederverwaltung laeuft ueber den
  Mitglieder-Tab des Hubs und die Unterseite `/Groups/MemberEdit`.
- Kontostand und Historie im neuen Listen-/Tabellenstil, Breadcrumbs verschlankt.
- **"Anteilsfaktor" heisst jetzt "Personen"** (Anzahl Personen) in der gesamten Oberflaeche.
- Mobiles + Desktop-Redesign (Orange/Sommer-Optik, weiche Karten, PWA); Tab- und
  Button-Beschriftungen werden auf schmalen Screens auf Icons reduziert.
- Admin-Bereich breiter, Uebersicht auf maximal 3 Kacheln; interne Pfad-/Volume-Infos aus
  der Oberflaeche entfernt.
- Historie mit Sortierung (Zeitpunkt, Aktion, Person).

### Sicherheit

- **Gaeste (anonyme Link-Mitglieder)** koennen keine Gruppen erstellen und keinen
  Einladungslink weitergeben — im UI ausgeblendet und serverseitig abgesichert.

### Behoben

- `BalanceService`: liegen die festen Anteile einer Ausgabe ueber dem Gesamtbetrag,
  stimmte die Summe der Anteile nicht mehr mit dem Ausgabenbetrag ueberein.
- `ExpenseService` / `PaymentService`: beim Speichern wird geprueft, dass der
  bearbeitete Datensatz zur uebergebenen Gruppe gehoert (Schutz vor Zugriff auf
  fremde Gruppen ueber eine untergeschobene Id).
- `MatSplitPaths.ResolveReceiptPath`: Prefix-Pruefung inklusive Verzeichnistrenner,
  damit ein Nachbarverzeichnis wie `/data/receipts-x` nicht als gueltig gilt.
- Pflichtfeld-Meldungen der Client-Validierung sind auch bei nicht-nullbaren
  Werttypen deutsch.

## [0.1.0] - 2026-08-20

Erste Version: vollstaendiger Funktionsumfang fuer Urlaubs- und WG-Abrechnung,
lauffaehig als einzelner Docker-Container.

### Hinzugefuegt

- **Gruppen**: anlegen, bearbeiten, soft-delete, Waehrung, Beschreibung, Mitgliederverwaltung.
- **Einladungen**: Einladungslink pro Gruppe (aktivierbar/deaktivierbar, Token neu erzeugbar),
  Beitritt als anonymer Benutzer ueber `/Join`.
- **Ausgaben**: erfassen, bearbeiten, filtern (Suche, Zahler, Zeitraum), Sortierung,
  Pagination; Anteile je Mitglied per Faktor oder festem Betrag.
- **Belege**: Foto-Upload zu einer Ausgabe inklusive Kamera-Zugriff auf dem Handy,
  Ablage unter `/data/receipts`.
- **Zahlungen**: dokumentieren, wer wem wie viel gegeben hat.
- **Kontostand & Ausgleich**: Salden je Mitglied und minimale Ausgleichszahlungen,
  optional mit `paypal.me`-Link zum Empfaenger.
- **Anteils-Faktoren**: pro Gruppenmitglied (z. B. Familie = Faktor 3), pro Ausgabe
  uebersteuerbar.
- **Benutzer zusammenfuehren**: anonyme Doppel-Eintraege (Horst/Horsti) zu einem Benutzer
  verschmelzen, inklusive Umhaengen von Ausgaben, Anteilen und Zahlungen.
- **Historie** je Gruppe mit Suche und Filter nach Aktion.
- **Auth**: Cookie-Authentication mit eigener Session-Tabelle, Rollen Admin / User /
  Anonymous, pro Gruppe zusaetzlich `IsGroupAdmin`.
- **Administration**: Benutzer-, Gruppen- und Einstellungsverwaltung
  (`/data/config/appconfig.json`).
- **UI**: Menue links (Gruppen mit Untereintraegen), Inhalt rechts mit Breadcrumb,
  Listen mit Toolbar oben und Aktionen unten, TagHelper-Controlbibliothek (`ms-*`),
  Orange/Sommer-Farbwelt, Dark/Light/System-Theme, mobiler Drawer unter 900px.
- **PWA**: Manifest, Service Worker mit Offline-Faehigkeit und Sync, eigenes Logo/Icons,
  iOS- und Android-Besonderheiten (Safe-Area, Standalone, Apple-Touch-Icon).

### Infrastruktur

- Multi-Stage `Dockerfile` (`sdk:10.0` -> `aspnet:10.0`), non-root User `app`,
  `HEALTHCHECK` auf `/health`, Restore-Layer vor dem Source-Copy fuer Layer-Caching.
- `docker-compose.yml` (Release): Service `msbi`, Port `4774:8080`, Volume
  `matsplit-data:/data`, `restart: unless-stopped`, Healthcheck.
- `docker-compose.dev.yml` (Dev): Service `msbi` aus lokalem Build plus SQLite-Browser
  (`coleifer/sqlite-web`) auf Port `4775` am selben Volume.
- Persistente Daten unter `/data` (`db`, `config`, `receipts`, `keys`, `logs`); die
  DataProtection-Keys liegen in `/data/keys`, damit Sessions Container-Restarts ueberleben.
- Build-Skripte `scripts/build.ps1` und `scripts/build.sh` (Image `local-<yyyyMMdd>` +
  Redeploy des Dev-Stacks).
- GitHub-Actions-Workflow `docker-build.yml`: Job `build-test` (dotnet build/publish) und
  Job `docker` (Buildx, GHCR-Push mit optionalem Login, Tags fuer `main`/`dev`).
- `README.md` mit Quickstart, Ports, Volume-Layout, Versionierungs- und Branch-Schema sowie
  dem Abschnitt "Abweichungen von der Spezifikation".

### Bekannte Einschraenkungen

- Schema wird via `Database.EnsureCreated()` erzeugt; es gibt noch keine Migrations, ein
  Schema-Upgrade erfordert manuelles Eingreifen.
- Kein Multi-Arch-Image: der CI-Build erzeugt nur `linux/amd64`.
- Kein integriertes TLS — HTTPS bitte ueber einen Reverse Proxy davor.

[Unreleased]: https://github.com/Real-TTX/MatSplit/compare/v0.8.0...dev
[0.8.0]: https://github.com/Real-TTX/MatSplit/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/Real-TTX/MatSplit/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/Real-TTX/MatSplit/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/Real-TTX/MatSplit/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/Real-TTX/MatSplit/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/Real-TTX/MatSplit/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/Real-TTX/MatSplit/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/Real-TTX/MatSplit/releases/tag/v0.1.0

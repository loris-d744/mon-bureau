# Barre façon Windows personnalisable — plan de construction

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ajouter à Nacre un style « Barre » (façon Windows) dont tout le contenu se place sur une grille invisible, avec mini-widgets, apparence réglable, styles tout prêts et partageables.

**Architecture:** La barre est un second mode de `BarWindow` (même fenêtre, AppBar, masquage auto, volets, listes d'applis). La disposition est un modèle pur (`Services/BarLayout.cs`) : éléments ancrés à gauche / au centre / à droite, chacun avec un écart et une largeur en cases entières ; un calcul pur (`BarGrid`) donne la case de départ de chaque élément. Les boutons des petits docks sont factorisés (`Views/BarElements.cs`) pour servir aux coins comme à la barre.

**Tech Stack:** WPF .NET 8 (`net8.0-windows10.0.19041.0`), ManagedShell, System.Text.Json. Pas de nouvelle dépendance.

**Spec:** `docs/superpowers/specs/2026-12-17-barre-personnalisable-design.md`

## Global Constraints

- Une case = moitié de la hauteur utile de la barre ; icône d'appli = 2 cases ; séparateur = 1 case ; mini-widget = 3 à 8 cases.
- Ancres : `left`, `center`, `right` ; écarts et largeurs en nombres entiers de cases ; jamais de chevauchement.
- Hauteur de barre : 36 à 72 px. Position : `bottom` ou `top`. Forme : `docked` ou `floating`. Largeur : `full` ou `fit`.
- Disposition absente ou illisible → disposition par défaut, sans plantage.
- Le mode Dock garde exactement son comportement actuel ; passer Dock ↔ Barre ne perd aucun réglage.
- Fichier de style `.nacre-style` (JSON) : jamais de clé ni de compte Steam, notes, étagère, notifications ou autre donnée personnelle.
- Tout nouveau texte visible : en français dans le code, traduit dans `Lang/en.json`, `zh.json`, `ru.json` (textes à nombres via `T("… {0} …", n)`).
- Pas de projet de test dans le dépôt : les tests de logique tournent avec `Nacre.exe --tests <fichier>` (nouveau mode, tâche 1) ; build : `dotnet build src/Nacre -c Debug` après `Nacre.exe --quitter` sur la copie installée.
- Tester l'affichage de 1280×720 à 3440×1440 (changement de résolution temporaire, remis dans un `finally`), barre en haut et en bas, collée et flottante.
- Sauvegarder `%APPDATA%\Nacre\settings.json` avant tout test qui change les réglages et le remettre après.
- Commits sur `v1-bureau`, l'utilisateur reste auteur, message terminé par `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

- Beaucoup de fenêtres ouvertes sur un écran 1280 px : la barre ne déborde jamais ; les fenêtres ouvertes se regroupent derrière un bouton « plus », puis l'ensemble se réduit. (Test `Arrange_Overflow_*`, tâche 1.)
- Passer de 3440×1440 à 1280×720 avec une disposition faite sur le grand écran : rien ne se chevauche, le centre reste centré, rien ne sort de l'écran. (Test `Arrange_SmallScreen_NoOverlap`, tâche 1.)
- `settings.json` d'une ancienne version (pas de `BarItems`) ou disposition abîmée (type inconnu, ancre inconnue, écart négatif, doublon d'élément unique) : disposition nettoyée ou par défaut. (Test `Sanitize_*`, tâche 1.)
- Barre en haut + Dynamic Island + fenêtres agrandies : la zone réservée est en haut, l'île reste accessible, les fenêtres agrandies ne passent pas sous la barre. (Vérification tâche 3.)
- Importer un style écrit à la main ou venant d'une autre version (champs manquants, valeurs hors limites) : valeurs bornées, rien de personnel lu ou écrit. (Test `Style_Import_*`, tâche 8.)

---

## Structure des fichiers

| Fichier | Rôle |
|---|---|
| `src/Nacre/Services/BarLayout.cs` (créé) | `BarItem`, types d'éléments, disposition par défaut, nettoyage, `BarGrid` (calcul des places, dépôt) |
| `src/Nacre/Services/SelfTests.cs` (créé) | Mode `--tests` : petites assertions sur la logique pure, résultat écrit dans un fichier |
| `src/Nacre/Services/Settings.cs` (modifié) | `Settings.BarItems`, réglages de barre dans `ThemeSettings` |
| `src/Nacre/Views/BarElements.cs` (créé) | Fabrique des boutons (corbeille, alimentation, icônes cachées, langue, réseau, son, cloche, applis et jeux, recherche, heure, afficher le bureau, séparateur) |
| `src/Nacre/Views/BarWindow.Corners.cs` (modifié) | Utilise `BarElements` au lieu de construire ses boutons |
| `src/Nacre/Views/BarWindow.Bar.cs` (créé) | Mode Barre : construction, placement sur la grille, AppBar haut/bas, apparence |
| `src/Nacre/Views/BarWindow.xaml(.cs)` (modifié) | Calque `BarRoot`, bascule Dock/Barre, gabarit d'icône avec nom |
| `src/Nacre/Views/BarEditor.cs` (créé) | Mode disposition : palette, glisser-déposer calé sur la grille, poignée de largeur |
| `src/Nacre/Views/Widgets.cs`, `MoreWidgets.cs` (modifiés) | `Widget.BuildBar(double height)` : affichage d'une ligne |
| `src/Nacre/Services/Styles.cs` (créé) | Styles tout prêts, styles perso, export/import `.nacre-style` |
| `src/Nacre/Views/SettingsWindow.cs` (modifié) | Choix Dock/Barre, page « Barre », page « Styles », police, animations, ombre |
| `src/Nacre/Services/Theme.cs`, `Views/Glass.cs` (modifiés) | Police d'interface, animations, intensité d'ombre |
| `src/Nacre/Lang/*.json` | Traductions |
| `src/Nacre/App.Showcase.cs` | Capture de la barre dans `--vitrine`, mode `--tests` |

---

### Task 1: Modèle de disposition et grille (logique pure)

**Files:**
- Create: `src/Nacre/Services/BarLayout.cs`, `src/Nacre/Services/SelfTests.cs`
- Modify: `src/Nacre/Services/Settings.cs`, `src/Nacre/App.Showcase.cs` (mode `--tests`)

**Interfaces:**
- Produces:
  - `public sealed class BarItem { string Id; string Type; string Anchor; int Gap; int Span; Dictionary<string,string> Data; }` (Id = 10 caractères aléatoires par défaut, comme `WidgetConfig`)
  - `public static class BarTypes` : constantes `Apps="apps"`, `Search="search"`, `Pinned="pinned"`, `Running="running"`, `Clock="clock"`, `Tray="tray"`, `Lang="lang"`, `Network="network"`, `Sound="sound"`, `Bell="bell"`, `Bin="bin"`, `Power="power"`, `ShowDesktop="showdesktop"`, `Separator="separator"`, `Flex="flex"`, `Widget="widget"` (le type de mini-widget est dans `Data["kind"]`) ; `bool IsUnique(string type)` (tous sauf `separator`, `flex`, `widget`) ; `int DefaultSpan(string type)` (icônes 2, séparateur 1, horloge 4, recherche 2, widget 5, flex 0, pinned/running 0 = variable).
  - `public static class BarLayout { List<BarItem> Default(); List<BarItem> Sanitize(List<BarItem>? items); }`
  - `public readonly record struct BarPlace(string Id, int Start, int Span);`
  - `public sealed record BarArrangement(IReadOnlyList<BarPlace> Places, int RunningShown, double Scale);`
  - `public static class BarGrid { BarArrangement Arrange(IReadOnlyList<BarItem> items, Func<BarItem,int> spanOf, int totalCells); (string anchor, int index, int gap, int nextGapDelta) DropAt(IReadOnlyList<BarItem> items, string movingId, int cell, Func<BarItem,int> spanOf, int totalCells); }`
  - `Settings.BarItems : List<BarItem>?` (null = disposition par défaut).

- [ ] **Step 1: Ajouter le mode `--tests <fichier>`** dans `App.Showcase.cs` : appelle `SelfTests.Run()` (renvoie `IEnumerable<(string name, bool ok, string detail)>`), écrit une ligne `PASS nom` / `FAIL nom : détail` par test puis `TOTAL x/y`, et quitte sans ouvrir de fenêtre ni toucher aux réglages.

- [ ] **Step 2: Écrire les tests dans `SelfTests.cs`** (ils échouent tant que `BarGrid` n'existe pas — la compilation échoue)

```csharp
// span fixe pour les tests : pinned = 6 cases, running = 2 par fenêtre (ici 4 fenêtres), sinon Span
Arrange_LeftCenterRight:      gauche [A gap0 span2], centre [B gap0 span4], droite [C gap1 span2], total 40
                              → A.Start==0 ; B.Start==18 ; C.Start==38
Arrange_Gaps:                 gauche [A gap0 2, B gap3 2] → B.Start==5
Arrange_CenterAvoidsLeft:     gauche occupe 0..19, centre 10 cases, total 40 → centre.Start >= 20, pas de chevauchement
Arrange_Flex_PushesToCenter:  gauche [A 2, flex, B 2], centre [C 4] (Start 18), total 40 → B.Start==15 (collé au centre, 1 case d'écart)
Arrange_Overflow_GroupsRunning: running = 20 fenêtres (40 cases), total 40 avec 12 cases ailleurs → RunningShown < 20, Scale==1, aucune place ne dépasse 40
Arrange_Overflow_Scale:       éléments fixes seuls = 60 cases, total 40 → Scale ≈ 40/60, places calculées sur 60
Arrange_SmallScreen_NoOverlap: disposition par défaut, total 26 (≈1280 px à 48 px) → aucune paire de places ne se chevauche, toutes dans [0, total/Scale]
DropAt_SnapsAndKeepsNeighbour: gauche [A 2, B gap4 2], on dépose C (2) à la case 3 → anchor left, index 1, gap 1, nextGapDelta == -3 (B ne bouge pas)
DropAt_RightThird:            dépôt à la case 38 sur 40 → anchor right
Sanitize_Null:                Sanitize(null) == Default() (mêmes types dans le même ordre)
Sanitize_Bad:                 type inconnu retiré ; ancre "milieu" → "center" ; Gap -2 → 0 ; Span 40 → 8 pour un widget ; deux "clock" → un seul
Sanitize_Empty:               Sanitize(new()) contient au moins "apps" (on garde toujours un accès aux applis)
```

- [ ] **Step 3: Vérifier l'échec** — `dotnet build src/Nacre -c Debug` → erreurs de compilation sur `BarGrid` / `BarLayout`.

- [ ] **Step 4: Implémenter `BarLayout.cs`.** Disposition par défaut (spec, « décisions ») : gauche = widget météo ; centre = apps, search, pinned, running ; droite = tray, lang, network, sound, clock, bell, showdesktop. `Arrange` :

```
largeur d'un groupe = Σ(gap + span) (flex compte 0)
left.Start = 0 ; right se termine à total ; center.Start = round((total - wC)/2),
  puis poussé à droite de la fin du groupe gauche (+1) et à gauche du début du groupe droit (-1) si possible
flex dans le groupe gauche : les éléments qui le suivent sont collés à (center.Start - 1) ;
  dans le groupe droit : ceux qui le précèdent sont collés à (center.End + 1)
si Σ groupes > total : réduire RunningShown (1 case réservée pour le bouton « plus ») jusqu'à 1 ;
  si ça ne suffit toujours pas : Scale = total / Σ, places calculées sur Σ cases
```

`DropAt` : ancre = celle dont la zone contient la case (gauche = avant le centre, droite = après, sinon centre) ; index = nombre d'éléments de cette ancre qui commencent avant la case ; gap = case − fin de l'élément précédent (≥ 0) ; `nextGapDelta` = ce qu'il faut retirer à l'écart de l'élément suivant pour qu'il reste à sa place (0 s'il n'y a pas de suivant).

- [ ] **Step 5: Lancer les tests** — build, puis `src/Nacre/bin/Debug/net8.0-windows10.0.19041.0/Nacre.exe --tests %TEMP%\nacre-tests.txt` → toutes les lignes `PASS`, `TOTAL 12/12`.

- [ ] **Step 6: Commit** `Barre : modèle de disposition et grille invisible (+ mode --tests)`.

---

### Task 2: Boutons partagés entre les petits docks et la barre

**Files:**
- Create: `src/Nacre/Views/BarElements.cs`
- Modify: `src/Nacre/Views/BarWindow.Corners.cs`

**Interfaces:**
- Consumes: `BarTypes` (tâche 1).
- Produces: `internal sealed class BarElements` construit par `BarWindow` avec `(BarWindow owner)` ; `FrameworkElement Create(string type, double iconSize)` pour `bin, power, tray, lang, network, sound, bell, apps, search, clock, showdesktop, separator` ; `void Update()` (rafraîchit son, réseau, langue, corbeille, cloche — ce que fait `UpdateCorners`) ; `void ApplySize(double iconSize, double roundness)`. Les volets passent toujours par `BarWindow.ToggleFlyout` (rendu `internal`), ancré sur le bouton cliqué.

- [ ] **Step 1: Déplacer** la construction des boutons de `BuildCorners` dans `BarElements.Create`, sans changer leur aspect ni leur comportement ; `BuildCorners` remplit `LeftContent` / `RightContent` avec `Create(...)`. Ajouter les nouveaux types `apps` (comme `ExpandButton`, même menu clic droit), `search` (ouvre `SearchWindow` comme la recherche actuelle), `clock` (heure + date, format de `Theme.Current.ClockFormat`, clic = volet calendrier : `CalendarWidget` taille `m`), `showdesktop` (bande fine de 1 case, `WindowTracker.MinimizeAll()`), `separator`.
- [ ] **Step 2: Vérifier** — build sans erreur ; quitter la copie installée, lancer la copie de debug avec `--vitrine %TEMP%\vitrine-avant` puis comparer à l'œil aux captures de `docs/captures/` : petits docks identiques (même ordre, mêmes volets).
- [ ] **Step 3: Commit** `Petits docks : boutons partagés avec la future barre`.

---

### Task 3: Le mode Barre

**Files:**
- Create: `src/Nacre/Views/BarWindow.Bar.cs`
- Modify: `src/Nacre/Views/BarWindow.xaml`, `BarWindow.xaml.cs`, `BarWindow.AutoHide.cs`, `BarWindow.CornerHide.cs`, `Services/Settings.cs`

**Interfaces:**
- Consumes: `BarLayout.Sanitize`, `BarGrid.Arrange` (tâche 1), `BarElements.Create` (tâche 2), `_pinned`, `_running`, gabarit `DockIcon`.
- Produces: `ThemeSettings.BarMode : string` (`"dock"` par défaut, `"bar"`), `BarPosition` (`"bottom"`), `BarHeight` (48, borné 36–72), `BarShape` (`"docked"`), `BarMargin` (8), `BarWidth` (`"full"`), `BarLabels` (false), `BarGroupWindows` (true) ; `BarWindow.IsBarMode` ; `BarWindow.Cell` (= `(BarHeight - 8) / 2`) ; `void RebuildBar()` (à appeler quand `Settings.BarItems` change) ; `Rect BarScreenRect()` (pour l'éditeur).

- [ ] **Step 1: Ajouter** les réglages ci-dessus à `ThemeSettings` (avec leurs bornes appliquées à la lecture : `Math.Clamp`).
- [ ] **Step 2: XAML** : un calque `BarRoot` (Grid) frère de `Shell`, avec ombre séparée + `Glass`, et un `Canvas BarCanvas` où les éléments sont posés à `Start × Cell`. En mode Barre : `Shell`, `LeftDock`, `RightDock` cachés ; en mode Dock : `BarRoot` caché.
- [ ] **Step 3: `RebuildBar` / `LayoutBar`** : crée un élément par `BarItem` (pinned/running = deux `ItemsControl` réutilisant `_pinned` / `_running`, en icônes seules ou icônes + nom selon `BarLabels`), mesure les spans variables (`ceil(largeur / Cell)`), appelle `Arrange` à chaque `RefreshDock` (fenêtres ouvertes qui changent) et à chaque changement de taille ; applique `RunningShown` (bouton « plus » qui ouvre un volet listant le reste) et `Scale` (`LayoutTransform`).
- [ ] **Step 4: AppBar et masquage** : `SetAppBarPos` utilise `ABE_TOP` / `ABE_BOTTOM` selon `BarPosition` ; réserve = hauteur de barre + marge si flottante (0 si masquage auto) ; la fenêtre se place en haut ou en bas ; `WatchEdge` (AutoHide) surveille le bord concerné ; `CornerHide` ne fait rien en mode Barre. Les volets s'ouvrent sous la barre quand elle est en haut.
- [ ] **Step 5: Vérifier** — sauvegarder `settings.json` ; mettre `"BarMode": "bar"` à la main ; lancer la copie de debug avec `--diagnostic %TEMP%\diag.txt` puis en normal : barre affichée en bas, éléments par défaut à leur place, fenêtres agrandies qui s'arrêtent au-dessus ; refaire avec `"BarPosition": "top"` (Dynamic Island toujours accessible) et en 1280×720 avec 15 fenêtres ouvertes (bouton « plus », pas de débordement) ; remettre `settings.json`.
- [ ] **Step 6: Commit** `Nouveau style « Barre » façon Windows`.

---

### Task 4: Mode disposition (glisser-déposer sur la grille)

**Files:**
- Create: `src/Nacre/Views/BarEditor.cs`
- Modify: `src/Nacre/Views/BarWindow.Bar.cs` (menu clic droit « Modifier la barre »)

**Interfaces:**
- Consumes: `BarGrid.DropAt`, `BarTypes.IsUnique`, `BarWindow.Cell`, `BarScreenRect()`, `RebuildBar()`, `Widget.Kinds`.
- Produces: `static void BarEditor.Open(BarWindow bar)` ; `static bool BarEditor.IsOpen`.

- [ ] **Step 1: Ouvrir l'éditeur** : copie de travail de `Settings.BarItems` ; repères de grille discrets (traits verticaux `#14FFFFFF` toutes les cases) dans `BarRoot` ; volet palette au-dessus (ou sous) la barre avec tous les types disponibles (les uniques déjà posés sont grisés) et les mini-widgets (`Widget.Kinds` qui ont un `BuildBar`, tâche 6) ; boutons « Terminé », « Annuler », « Disposition par défaut ».
- [ ] **Step 2: Glisser** : depuis la palette ou depuis la barre ; une ombre arrondie de `span × Cell` montre la case visée (`DropAt`) ; lâcher applique `anchor/index/gap/nextGapDelta` ; lâcher hors de la barre retire l'élément ; clic droit sur un élément = Retirer + réglages propres (applis : icônes seules / avec nom ; horloge : une ou deux lignes ; recherche : bouton ou champ).
- [ ] **Step 3: Poignée de largeur** sur le bord droit des mini-widgets et séparateurs : largeur par pas d'une case, bornée 3–8 (widget).
- [ ] **Step 4: « Terminé »** enregistre `Settings.BarItems` (après `Sanitize`) ; « Annuler » remet la copie d'avant ; pendant l'édition, le masquage automatique est suspendu.
- [ ] **Step 5: Vérifier** — sauvegarder `settings.json` ; déplacer l'horloge à gauche avec 2 cases d'écart, ajouter un séparateur, retirer la corbeille, Terminé, relancer Nacre : disposition identique ; Annuler sur une autre modification : rien ne change ; remettre `settings.json`.
- [ ] **Step 6: Commit** `Barre : mode disposition calé sur la grille`.

---

### Task 5: Page « Barre » dans les paramètres

**Files:**
- Modify: `src/Nacre/Views/SettingsWindow.cs`

**Interfaces:**
- Consumes: réglages de la tâche 3, `BarEditor.Open`.

- [ ] **Step 1:** En haut de la page « Dock » : `TextChips("style", [("Dock", "dock"), ("Barre", "bar")])`. Nouvelle page « Barre » (glyphe ``) : position (Bas / Haut), forme (Collée / Flottante + curseur marge 0–24), largeur (Tout l'écran / Ajustée au contenu), hauteur (curseur 36–72), applis (Icônes seules / Icônes et noms), regrouper les fenêtres (Oui / Non), masquage (comme le dock), bouton « Modifier la disposition… » (ferme les paramètres et ouvre l'éditeur). Tout s'applique en direct via `Theme.Apply`, comme les autres réglages.
- [ ] **Step 2: Vérifier** — chaque réglage change la barre en direct ; « Fermer » sans enregistrer revient en arrière ; « Tout remettre par défaut » remet aussi les réglages de barre.
- [ ] **Step 3: Commit** `Paramètres : choix Dock ou Barre et page Barre`.

---

### Task 6: Mini-widgets sur la barre

**Files:**
- Modify: `src/Nacre/Views/Widgets.cs`, `src/Nacre/Views/MoreWidgets.cs`, `src/Nacre/Views/BarWindow.Bar.cs`

**Interfaces:**
- Produces: `public virtual FrameworkElement? BuildBar(double height) => null;` sur `Widget` ; implémenté pour `MusicWidget` (pochette + titre défilant + lecture/pause/suivant), `WeatherWidget` (icône + température), `SystemWidget` (processeur % et mémoire %, petites jauges), `TimerWidget` (temps restant, clic = lecture/pause), `NoteWidget` (première ligne), `CountdownWidget` (« J-12 »), `WorldClockWidget` (première ville + heure), `AiUsageWidget` (tokens du jour). Le `WidgetConfig` d'un mini-widget est rangé dans `BarItem.Data` (`kind` + données du widget) pour garder ses réglages.

- [ ] **Step 1:** Ajouter `BuildBar` et ses 8 implémentations, en réutilisant les données déjà chargées par chaque widget ; texte tronqué avec `…` si la largeur manque.
- [ ] **Step 2:** Dans la barre : clic gauche = volet avec le widget complet (taille `m`, via `WidgetBody`) ; clic droit = menu du widget (`MenuItems()`) ; `ContentChanged` reconstruit le mini-widget.
- [ ] **Step 3: Vérifier** — poser les 8 mini-widgets avec l'éditeur, en barre de 36 px puis de 72 px : rien ne déborde de sa case ; changer la ville de la météo depuis le clic droit : le mini-widget suit ; relancer : réglages gardés.
- [ ] **Step 4: Commit** `Barre : mini-widgets`.

---

### Task 7: Apparence propre de la barre

**Files:**
- Modify: `src/Nacre/Services/Settings.cs`, `src/Nacre/Views/BarWindow.Bar.cs`, `src/Nacre/Views/SettingsWindow.cs`, `src/Nacre/Views/Glass.cs` (si le verre doit recevoir une transparence par instance)

**Interfaces:**
- Produces: `ThemeSettings.BarOpacity` (0–1, défaut 1 = comme les docks), `BarTint` (0–1, couleur du thème dans la barre), `BarBorder` (`"none"`, `"thin"`, `"accent"`), `BarIcon` (taille des icônes dans la barre, 20–40, défaut 28).

- [ ] **Step 1:** Appliquer ces réglages au fond de la barre seulement (le dock, les volets et les widgets ne changent pas). `BarOpacity` = 0 doit laisser une barre invisible mais toujours cliquable (fond `#01000000`).
- [ ] **Step 2:** Section « Apparence de la barre » dans la page Barre : curseurs Transparence, Couleur dans la barre, Taille des icônes ; choix Liseré.
- [ ] **Step 3: Vérifier** — chaque curseur à ses deux extrêmes, en verre, uni et ombré ; le dock (mode Dock) n'est pas touché.
- [ ] **Step 4: Commit** `Barre : transparence, couleur, liseré et taille des icônes`.

---

### Task 8: Styles tout prêts, styles perso, export / import

**Files:**
- Create: `src/Nacre/Services/Styles.cs`
- Modify: `src/Nacre/Services/Settings.cs`, `src/Nacre/Views/SettingsWindow.cs`, `src/Nacre/Services/SelfTests.cs`

**Interfaces:**
- Produces: `public sealed class NacreStyle { string Name; int Version = 1; ThemeSettings Theme; List<BarItem>? BarItems; }` ; `static class Styles { IReadOnlyList<NacreStyle> BuiltIn; NacreStyle Capture(string name, Settings s); void Apply(NacreStyle st, Settings s); void Export(NacreStyle st, string path); NacreStyle? Import(string path); }` ; `Settings.SavedStyles : List<NacreStyle>`.
- Les styles tout prêts : **Nacre** (réglages par défaut actuels, mode Dock), **Windows** (barre collée en bas, 48 px, uni sombre, disposition par défaut), **Minimal** (barre flottante ajustée au contenu, 40 px, pinned + running + clock seulement, transparence 0,4), **Gamer** (barre en haut, accent rouge, mini-widgets système + musique), **Productif** (barre en bas avec météo, minuteur, note, horloges du monde, icônes + noms).

- [ ] **Step 1: Tests** ajoutés à `SelfTests` :

```csharp
Style_Roundtrip:        Export(Capture("x", s)) puis Import → même Theme.Accent, même BarMode, mêmes types de BarItems
Style_NoPersonalData:   le texte exporté ne contient ni "SteamApiKey", ni "SteamId64", ni "Notifications", ni "IslandShelf", ni le texte d'une note posée (Data["text"] des widgets note vidé)
Style_Import_Bad:       JSON tronqué → null ; BarHeight 500 → 72 ; Accent "pas une couleur" → accent par défaut ; type d'élément inconnu retiré
```

- [ ] **Step 2: Vérifier l'échec** (`--tests` : les 3 nouveaux en FAIL ou build en échec).
- [ ] **Step 3: Implémenter** `Styles.cs` (JSON indenté, extension `.nacre-style` ; `Import` passe par `BarLayout.Sanitize` et borne chaque valeur de `ThemeSettings`).
- [ ] **Step 4: Page « Styles »** (première page de « Personnaliser ») : vignettes des styles tout prêts et des styles perso (clic = appliquer en direct) ; boutons « Enregistrer mon style… », « Importer… », et sur un style perso : Exporter… / Renommer / Supprimer.
- [ ] **Step 5: Lancer `--tests`** → `TOTAL 15/15`.
- [ ] **Step 6: Commit** `Styles tout prêts, styles perso et partage en fichier`.

---

### Task 9: Personnalisation en plus (police, animations, ombre)

**Files:**
- Modify: `src/Nacre/Services/Settings.cs`, `src/Nacre/Services/Theme.cs`, `src/Nacre/Views/Glass.cs`, `src/Nacre/Views/BarWindow.xaml.cs` (`DockFx`), `src/Nacre/Views/SettingsWindow.cs`

**Interfaces:**
- Produces: `ThemeSettings.UiFont` (`"Segoe UI"`), `Animations` (`"normal"`, `"reduced"`, `"none"`), `Shadow` (0–1, défaut 0,42 = l'ombre actuelle) ; `Theme.Animations` lu par `DockFx`, `ResizeShell` (ressort), et l'ouverture des volets.

- [ ] **Step 1:** `UiFont` remplace la ressource `UiFont` de l'application (docks, barre, volets, paramètres) ; même choix de polices que l'horloge.
- [ ] **Step 2:** `Animations` : `reduced` = pas de rebond ni de ressort (fondus courts seulement) ; `none` = changements instantanés.
- [ ] **Step 3:** `Shadow` règle l'opacité des ombres portées du dock, des petits docks, de la barre et des widgets.
- [ ] **Step 4:** Dans la page « Apparence » : Police de l'interface, Animations, Ombre.
- [ ] **Step 5: Vérifier** — police Georgia visible partout dans Nacre ; animations « aucune » : le dock change de largeur sans rebond ; ombre à 0 : plus d'ombre.
- [ ] **Step 6: Commit** `Personnaliser : police de l'interface, animations et ombre`.

---

### Task 10: Traductions, vitrine, README et tests d'écran

**Files:**
- Modify: `src/Nacre/Lang/en.json`, `zh.json`, `ru.json`, `src/Nacre/App.Showcase.cs`, `README.md`, `docs/captures/`, `CLAUDE.md`

- [ ] **Step 1:** Traduire tous les nouveaux textes (rechercher dans le code les chaînes françaises ajoutées par les tâches 2 à 9 qui manquent dans `en.json`).
- [ ] **Step 2:** `--vitrine` : ajouter une capture du bureau en mode Barre (disposition par défaut + 2 mini-widgets), en remettant le mode d'origine après.
- [ ] **Step 3:** README : section « Personnalisation » (Dock ou Barre, grille, mini-widgets, styles) avec la nouvelle capture ; CLAUDE.md : structure (nouveaux fichiers) et points délicats rencontrés.
- [ ] **Step 4: Tests d'écran** — en 1280×720, 1920×1080, 2560×1440 et 3440×1440 (résolution remise dans un `finally`) : barre en bas et en haut, collée et flottante, style Windows et Minimal ; aucune superposition, centre centré, fenêtres agrandies au bon endroit. `--tests` → tout en PASS.
- [ ] **Step 5: Commit** `Barre : traductions, vitrine et documentation`.

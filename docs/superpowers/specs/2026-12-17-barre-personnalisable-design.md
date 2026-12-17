# Barre façon Windows entièrement personnalisable — conception

Date : 2026-12-17. Validé par l'utilisateur (« fais un système de grille invisible … et lance »).

## Pourquoi

La personnalisation devient l'argument de vente principal de Nacre : deux personnes qui l'installent doivent
finir avec deux bureaux différents, adaptés à leurs besoins pratiques et à leurs goûts, sans jamais toucher à un
fichier. Aujourd'hui, Nacre impose un dock façon Mac et deux petits docks dans les coins.

## Objectifs

1. Choisir dans « Personnaliser » le **style** : **Dock** (l'actuel, inchangé) ou **Barre** (façon Windows,
   toute la largeur ou presque).
2. Sur la barre, **tout se place sur une grille invisible** : chaque élément se cale sur des cases régulières,
   ce qui donne toujours un résultat aligné et harmonieux, quoi que fasse l'utilisateur.
3. Des **mini-widgets** posables directement sur la barre.
4. Une barre dont l'**apparence** se règle finement (transparence propre, couleur, hauteur, position, arrondi…).
5. Des **styles tout prêts** et des **styles perso** qu'on enregistre, rappelle et partage sous forme de fichier.

## Hors sujet (pour cette fois)

- Plusieurs écrans (limite connue de Nacre, inchangée).
- Barre verticale (à gauche / à droite) : la grille est pensée pour l'horizontale ; à reconsidérer plus tard.
- Changer le dock existant (il garde son comportement actuel).

## Ce qui ferait échouer le projet, même si ça « marche »

- Une barre qui peut devenir moche ou bancale (chevauchements, éléments qui débordent, alignements approximatifs).
- Une disposition perdue ou cassée quand on change de résolution, de mise à l'échelle ou d'écran.
- Un mode « disposition » compliqué : il doit se comprendre sans explication (glisser, ça se cale, c'est fini).
- Le mode Dock abîmé ou ralenti par l'ajout de la barre.
- Des réglages perdus : passer de Dock à Barre et revenir ne doit rien effacer.

## Approches envisagées

| | Idée | Pour | Contre |
|---|---|---|---|
| A | Trois zones (gauche, centre, droite), éléments rangés à la suite | Simple, ne casse jamais | Peu de liberté : pas d'espaces voulus, pas d'alignements fins |
| B | Placement libre au pixel | Liberté totale | Résultats bancals, mal adapté aux changements d'écran |
| **C (retenue)** | **Grille invisible** : trois zones ancrées (gauche, centre, droite), chaque élément occupe un nombre entier de cases et peut être précédé d'espaces d'un nombre entier de cases | Liberté de placement réelle **et** toujours aligné ; survit aux changements d'écran | Un peu plus de travail dans le mode disposition |

Choisie par l'utilisateur : C.

## Comment ça marche (ce que l'utilisateur voit)

### Choisir le style
« Personnaliser » > nouvelle page **Barre** (et le choix Dock / Barre en haut de la page Dock). Le changement
s'applique en direct, comme les autres réglages. En mode Barre, le dock et les deux petits docks disparaissent :
leur contenu (applis, corbeille, alimentation, icônes cachées, langue, réseau, son, cloche) devient des
éléments de la barre.

### La grille invisible
- La barre est découpée en **cases**. Une case = la moitié de la hauteur utile de la barre (ex. barre de 48 px →
  cases de 24 px). Une icône d'appli fait 2 cases, un séparateur 1 case, un mini-widget 3 à 8 cases.
- Trois **ancres** : gauche, centre, droite. Chaque élément appartient à une ancre et a un **écart avant lui**
  (0, 1, 2… cases). Les éléments d'une ancre se suivent dans l'ordre ; ceux du centre restent centrés.
- Les éléments à largeur variable (applis épinglées, fenêtres ouvertes) prennent un nombre entier de cases et
  poussent les éléments qui les suivent dans la même ancre : rien ne se chevauche jamais.
- Si les trois groupes ne tiennent pas dans la largeur, la barre réduit d'abord la liste des fenêtres ouvertes
  (icônes regroupées avec un bouton « plus »), puis réduit l'ensemble, comme le dock le fait déjà (`FitShell`).
- La grille ne se voit pas, sauf **en mode disposition** : des repères très discrets apparaissent et une ombre
  montre où l'élément va se caler pendant qu'on le fait glisser.

### Le mode disposition
- On l'ouvre par clic droit sur la barre > « Modifier la barre », ou depuis la page Barre des réglages.
- Un petit volet au-dessus de la barre liste les éléments disponibles (y compris les mini-widgets) : on les fait
  glisser sur la barre. Pour retirer un élément, on le fait glisser hors de la barre (ou clic droit > Retirer).
- Glisser un élément sur la barre : il se cale sur la case la plus proche ; on peut le mettre dans une autre ancre.
- Les mini-widgets dont la largeur se règle ont une poignée sur le bord droit : la largeur change case par case.
- Boutons : « Terminé », « Annuler », « Disposition par défaut ».

### Éléments de barre
Bouton Applis et jeux (ouvre le panneau actuel) · Recherche (bouton ou champ) · Applis épinglées · Fenêtres
ouvertes · Heure et date · Icônes cachées · Langue · Réseau · Son · Notifications · Corbeille · Alimentation ·
Afficher le bureau (le petit bout tout à droite, comme Windows) · Séparateur · Espace flexible (pousse ce qui suit
jusqu'au bord de sa zone) · Mini-widgets.

Réglages propres à certains éléments (clic droit en mode disposition, ou dans la page Barre) :
- Applis : **icônes seules** ou **icônes + nom** ; regrouper ou non les fenêtres d'une même appli.
- Heure : format (comme l'horloge du bureau), date ou non, sur une ou deux lignes.
- Recherche : simple bouton loupe ou champ de saisie.

### Mini-widgets de barre
Musique en cours (titre + commandes) · Météo (icône + température) · Système (processeur, mémoire) · Minuteur ·
Note courte (une ligne) · Compte à rebours · Horloge d'une autre ville · Consommation IA. Chacun reprend le widget
de bureau du même nom (mêmes données et mêmes réglages au clic droit) mais avec un affichage d'une ligne adapté à
la barre. Un clic ouvre le widget complet dans un volet au-dessus de la barre (comme le son ou le réseau).

### Apparence de la barre
- **Position** : en bas ou en haut.
- **Forme** : collée au bord (pleine largeur, coins carrés) ou **flottante** (marge réglable, coins arrondis).
- **Largeur** : tout l'écran, ou ajustée au contenu (centrée).
- **Hauteur** : de 36 à 72 px (la taille des cases suit).
- **Transparence propre** : de totalement transparente à opaque, indépendante des widgets et volets.
- **Fond** : reprend verre / uni / ombré et la couleur du thème, avec un réglage « couleur dans la barre ».
- **Liseré** : aucun, fin, ou couleur du thème.
- **Masquage automatique** : comme le dock (toujours visible, ou se cache quand une fenêtre passe dessous).
- Taille des icônes dans la barre, indépendante du dock.

### Styles tout prêts et styles perso (« Apparence » > Styles)
- Quelques styles tout prêts qui règlent d'un coup le style (dock ou barre), la disposition de la barre et
  l'apparence : par ex. **Nacre** (le look actuel), **Windows**, **Minimal**, **Gamer**, **Productif**.
- **Enregistrer mon style** : garde l'ensemble (thème + style + disposition de la barre) sous un nom.
- **Exporter / Importer** un style sous forme de fichier `.nacre-style` (JSON), pour le partager.
  Le fichier ne contient **jamais** la clé Steam, le compte Steam, les notes, les fichiers de l'étagère ni rien
  de personnel : seulement l'apparence et la disposition.

### Autre personnalisation ajoutée (là où c'est pertinent)
- **Police de l'interface** (docks, barre, volets) choisie comme celle de l'horloge.
- **Animations** : normales, réduites ou aucune (rebond du dock, apparition des volets).
- **Coins des volets** et **ombre** : réglage d'intensité de l'ombre portée des docks, de la barre et des widgets.

## Contraintes

- WPF .NET 8, code existant : la barre est un mode de `BarWindow` (même fenêtre, même AppBar, même masquage
  automatique, mêmes volets `ToggleFlyout`, mêmes listes `_pinned` / `_running`). Le contenu des petits docks
  (`BuildCorners`) est factorisé pour pouvoir être affiché soit dans les coins, soit dans la barre.
- En mode Barre non masquée, la place réservée en bas (AppBar) = hauteur de la barre + marge ; en haut si la barre
  est en haut (`ABE_TOP`).
- Les réglages restent dans `settings.json` : `ThemeSettings` reçoit les réglages d'apparence de la barre ;
  la disposition est une liste d'éléments `{ Id, Type, Anchor, Gap, Span, Data }`. Une disposition absente ou
  illisible donne la disposition par défaut (jamais de plantage).
- La grille est en unités indépendantes de l'échelle : elle se recalcule quand la résolution ou la mise à
  l'échelle change ; la disposition (ancre + écarts en cases) ne dépend pas de la largeur de l'écran.
- Zone 16:9 centrale des écrans ultra-larges (`SafeArea.Side()`) : en largeur « tout l'écran », la barre va
  d'un bord à l'autre ; les ancres gauche et droite se calent sur les bords de la barre.
- Tous les nouveaux textes passent par les traductions (`Lang/en.json`, `zh.json`, `ru.json`).
- Tester de 1280×720 à 3440×1440, en haut et en bas, collée et flottante.
- Le mode `--vitrine` ajoute une capture de la barre.

## Ce que l'utilisateur a décidé

- Choix Dock / Barre, barre façon Windows entièrement personnalisable.
- Grille invisible pour tout placer de façon harmonieuse.
- Transparence réglable, mini-widgets sur la barre, et plus de personnalisation partout où c'est pertinent.

## Décisions prises par Claude (à corriger si besoin)

- Taille de case = moitié de la hauteur utile de la barre ; trois ancres avec écarts entiers.
- En mode Barre, les petits docks disparaissent et leur contenu devient des éléments de la barre.
- Barre horizontale seulement (haut ou bas) pour cette fois.
- Disposition par défaut proche de Windows 11 : centre = Applis et jeux, Recherche, applis épinglées, fenêtres
  ouvertes ; droite = icônes cachées, langue, réseau, son, heure, notifications, afficher le bureau ;
  gauche = météo.
- Styles exportés en `.nacre-style` sans aucune donnée personnelle.
- Ordre de construction : (1) barre + grille + mode disposition, (2) mini-widgets, (3) apparence de la barre,
  styles et le reste de la personnalisation. Chaque étape est utilisable seule.

## Laissé à la personne qui construit

- Le détail visuel des repères de grille et de l'ombre de dépôt.
- L'affichage exact d'une ligne de chaque mini-widget.
- Le contenu précis des styles tout prêts.

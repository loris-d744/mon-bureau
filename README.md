<p align="center">
  <img src="docs/icone.png" width="96" alt="Icône de Nacre">
</p>

<h1 align="center">Nacre</h1>

<p align="center">
  Un bureau Windows épuré et moderne : un dock en verre liquide, une Dynamic Island, des widgets et un vrai menu de jeux.<br>
  Toutes les fonctions de Windows restent là, et on revient au bureau normal en un clic.<br>
  <i>Anciennement MonBureau.</i>
</p>

<p align="center">
  <a href="../../releases/latest"><b>Télécharger la dernière version</b></a>
  · Windows 11 · 64 bits · gratuit · rien d'autre à installer
</p>

![Le bureau Nacre : horloge, widgets et dock](docs/captures/bureau.jpg)

---

## Installer en 1 minute

1. Télécharge **Nacre-v1.3.2.zip** dans la page [Releases](../../releases/latest).
2. Clic droit sur le zip > **Extraire tout**.
3. Double-clique sur **Installer Nacre**.
   Si Windows affiche « Windows a protégé votre ordinateur » : **Informations complémentaires** > **Exécuter quand même**
   (Nacre n'est pas encore signé par un éditeur reconnu).

C'est tout : pas besoin d'être administrateur ni d'installer .NET. Nacre s'ouvre, et il se lance
ensuite tout seul au démarrage de Windows (réglable dans ses paramètres).

**Désinstaller** : Paramètres Windows > Applications > Applications installées > Nacre > Désinstaller.
Tout est retiré et la barre des tâches Windows revient. Le mode d'emploi complet est dans le fichier
`LISEZ-MOI.txt` du zip.

---

## Nouveau dans la v1.3.2

- **Des paramètres tout neufs**, plus clairs et plus visuels : 7 onglets bien rangés (Général, Styles, Apparence,
  Dock et barre, Bureau, Île et notifications, Jeux), des cartes avec une phrase d'explication, et des interrupteurs
  pour tout ce qui s'allume ou s'éteint.
- **Des aperçus en direct** : un morceau de ton bureau, avec ton vrai fond d'écran, montre tout de suite le verre,
  la couleur, la taille du dock, la barre, l'horloge ou l'île pendant que tu changes un réglage.
- **Dock ou Barre** se choisit avec deux grandes vignettes ; seuls les réglages du style choisi s'affichent.
- **Styles** : ton style actuel en grand, avec **Enregistrer mon style** et **Importer** juste à côté.

| Apparence | Dock et barre |
|:---:|:---:|
| <img src="docs/captures/parametres-apparence.png" width="440"> | <img src="docs/captures/parametres-dock-barre.png" width="440"> |
| **Bureau** | **Styles** |
| <img src="docs/captures/parametres-bureau.png" width="440"> | <img src="docs/captures/parametres-styles.png" width="440"> |

## Nouveau dans la v1.3.1

- **Bien plus léger** : une fois démarré, Nacre utilise environ **4 fois moins de processeur** et **2 fois moins de mémoire vive**
  que la v1.3 (le son, le réseau, le widget IA, la barre Windows cachée et le chargement des icônes ont été revus).
- **Grille plus légère** quand on modifie la barre : de simples points et des voiles arrondis.
- **Barre** : un petit espace sépare maintenant la barre des fenêtres agrandies, et le menu des applis se referme proprement
  (plus de « dock » vide qui reste un instant au-dessus de la barre).

## Nouveau dans la v1.3

- **Dock ou Barre** : garde le dock façon Mac ou passe à une **barre façon Windows** entièrement personnalisable
  (en haut ou en bas, collée ou flottante, taille de petite à très grande comme le dock, transparence, couleur, liseré, taille des icônes).
- **Range ta barre comme tu veux** : clic droit > **Modifier la barre**, puis glisse les éléments ; une grille invisible
  les aligne tout seuls.
- **Mini-widgets sur la barre** : musique, météo, système, minuteur, note, compte à rebours, horloges du monde, IA.
- **Styles** : 5 styles tout prêts (Nacre, Windows, Minimal, Gamer, Productif), tes propres styles, et partage en fichier
  `.nacre-style` (sans rien de personnel dedans).
- **Police de l'interface, animations** (normales, réduites ou aucune) **et force de l'ombre** dans **Paramètres > Apparence**.

## Nouveau dans la v1.2

- **MonBureau devient Nacre** : le nouveau nom, comme la nacre irisée des coquillages, à l'image du verre liquide.
  Tes réglages, widgets et ton dock sont repris tout seuls, et l'ancienne version est remplacée à l'installation.

## Nouveau dans la v1.1

- **En anglais, chinois et russe** : Nacre suit la langue de Windows, ou celle choisie dans
  **Paramètres > Général > Langue** (français, English, 中文, Русский).
- **Mises à jour automatiques** : Nacre regarde de temps en temps s'il existe une nouvelle version ici,
  la télécharge, vérifie qu'elle est intacte et l'installe tout seul (jamais pendant un jeu en plein écran).
  Désactivable dans **Paramètres > Général**, avec un bouton **Rechercher maintenant**.
- **Aperçu des fenêtres dans le dock** : passe la souris sur une icône pour voir ses fenêtres ouvertes en direct.
  Au-delà de 3 fenêtres, elles s'affichent en petits volets. Clic pour y aller, clic molette pour fermer.
- **Clic droit dans la recherche** (touche Windows) : ouvrir, exécuter en tant qu'administrateur,
  ouvrir l'emplacement du fichier, ajouter ou retirer du dock et de Mes applis, copier le chemin, désinstaller.
- **Toutes les notifications en haut à droite**, en verre liquide comme le reste : celles des applis
  remplacent la bulle de Windows en bas à droite.
- Le volet des notifications ne sort plus quand la souris passe dans le coin : seulement avec la **cloche**
  du petit dock.

## Nouveau dans la v1.02

### Dynamic Island

<img src="docs/captures/ile.jpg" alt="La Dynamic Island" width="720">

Passe la souris tout en haut, au milieu de l'écran : l'île sort, en verre liquide.
- **Musique en cours** : titre, pochette, avancement, lecture / pause, précédent, suivant.
- **Étagère à fichiers** : glisse-y des fichiers pour les garder sous la main, puis reprends-les
  pour les déposer ailleurs.
- **Raccourcis d'applis**, si tu veux : tu choisis lesquelles.
- Tout se règle dans **Paramètres > Île et notifications** : ce qu'elle montre et la largeur de la zone qui la fait sortir.

### Notifications

<img src="docs/captures/notifications.jpg" alt="Le volet des notifications" width="300" align="right">

- Un volet en verre liquide, collé au bord droit, qui s'ouvre avec la cloche du petit dock.
- Les notifications des applis Windows, rangées par appli, et celles de Nacre (nouveau jeu installé, minuteur…).
- On les efface une par une ou toutes d'un coup.

<br clear="right">

### Des widgets à la taille que tu veux

![Les widgets en mode disposition, avec leurs poignées](docs/captures/widgets-taille.jpg)

- Clic droit sur le bureau > **Disposer les widgets**, puis tire le **bord droit** (largeur), le **bord du bas** (hauteur)
  ou le **coin** (les deux ; Maj garde les proportions).
- Le contenu s'adapte à la forme : un widget plus grand montre **plus de choses** (plus de jours de météo,
  plus de jeux, plus de villes, plus de jours de consommation IA…) et change de disposition en largeur ou en hauteur.
- **Nouveaux widgets** : consommation de tokens des IA (Claude Code, Codex, API Anthropic, OpenAI, OpenRouter),
  minuteur, horloges du monde, presse-papiers.

### Et aussi

- **Paramètres plus clairs**, avec des onglets : Général, Apparence, Dock, Dynamic Island, Notifications, Horloge.
- Le dock et les petits docks ne ressortent que quand la souris touche le bas de l'écran **à leur endroit**.
- La bibliothèque de jeux se met à jour **toute seule** dès qu'un jeu est installé.
- **Beaucoup plus léger** : environ 120 Mo de mémoire au lieu de près d'1 Go, et presque rien pour le processeur au repos.

<img src="docs/captures/parametres-ile.png" alt="Les paramètres de la Dynamic Island" width="620">

---

## Ce que fait Nacre

### Un dock à la place de la barre des tâches

<img src="docs/captures/dock.jpg" alt="Le dock" width="620">

- Tes applis épinglées et les fenêtres ouvertes, avec un léger grossissement au survol.
- Tu choisis les applis du dock : **Paramètres > Dock et barre > Applis du dock** (ajouter, remettre dans l'ordre, retirer),
  ou clic droit sur une icône. Une appli ouverte reste sur son icône, jamais en double.
- Clic droit sur une icône : épingler, déplacer, ouvrir une nouvelle fenêtre, réduire, fermer.
- Le dock se range quand une fenêtre passe dessous ou qu'une appli prend tout l'écran,
  et revient quand la souris touche le bas de l'écran (comme sur Mac).
- **Petit dock de gauche** : la corbeille et le menu d'alimentation (verrouiller, veille, redémarrer, arrêter, quitter Nacre).
- **Petit dock de droite** : icônes cachées, langue du clavier, réseau et son.
- Vrai **verre liquide** : on voit ce qu'il y a derrière, flouté par Windows. Ou, au choix, un fond uni ou légèrement ombré.

### Personnalisation : un dock ou une barre

![La barre façon Windows (début, centre et fin) : mini-widgets météo et système à gauche, applis au centre, heure et réglages à droite](docs/captures/barre.jpg)

- **Dock ou Barre** : **Paramètres > Dock et barre**. Le dock façon Mac, ou une barre façon Windows,
  en bas ou en haut de l'écran, collée au bord ou flottante, sur toute la largeur ou ajustée à son contenu.
  Le dock et la barre gardent chacun leurs réglages : on passe de l'un à l'autre sans rien perdre.
- **Tout se place sur une grille invisible** : clic droit sur le bouton des applis > **Modifier la barre**
  (ou **Paramètres > Dock et barre > Modifier la disposition…**). On fait glisser les éléments (applis, recherche,
  heure, réseau, son, séparateur, espace flexible…) : ils se calent tout seuls, sans jamais se chevaucher.
  Échap ou **Annuler** remet la barre comme avant.
- **Mini-widgets dans la barre** : musique, météo, système, minuteur, note, compte à rebours, horloges du monde,
  consommation IA, sur une ligne. On règle leur largeur avec la poignée de droite.
- **Apparence de la barre** : hauteur, transparence, couleur, liseré, taille des icônes, noms des applis,
  fenêtres regroupées ou non. Et pour tout Nacre : la police de l'interface, les animations (normales, réduites
  ou aucune) et l'intensité de l'ombre.
- **Styles** (**Paramètres > Styles**) : des styles tout prêts (Nacre, Windows, Minimal, Gamer, Productif) à essayer d'un clic,
  tes propres styles, et le partage en fichier `.nacre-style`. Un style ne garde que l'apparence et la disposition :
  jamais la clé Steam, les notes, la ville de la météo ni rien de personnel.

### Le son et les réglages rapides, à portée de clic

| Son : sortie, micro et mélangeur | Réseau et réglages rapides | Icônes cachées |
|:---:|:---:|:---:|
| <img src="docs/captures/son.jpg" width="300"> | <img src="docs/captures/reglages-rapides.jpg" width="300"> | <img src="docs/captures/icones-cachees.jpg" width="240"> |

- **Son** : le volume, le choix du casque ou des haut-parleurs, le micro (volume, sourdine, choix de l'appareil)
  et le volume de chaque appli.
- **Réglages rapides** : la connexion et son débit, Wi-Fi, Bluetooth, mode avion, mode d'alimentation,
  éclairage nocturne, sous-titres en direct, accessibilité.
- **Icônes cachées** : Steam, Discord, iCUE… avec leurs menus habituels.

### Toutes tes applis et tous tes jeux

| Mes applis | Jeux |
|:---:|:---:|
| <img src="docs/captures/applis.jpg" width="440"> | <img src="docs/captures/jeux.jpg" width="440"> |

- La touche **Windows** ouvre la recherche : applis, jeux et fichiers.
- Applis et jeux sont séparés, avec des tris (nom, récent, plus utilisé, temps de jeu, plateforme).
- Jeux détectés tout seuls : **Steam, Epic, GOG, Rockstar, Xbox / Game Pass**, ainsi que les jeux moddés
  ou installés à la main (raccourcis vers un .exe, mods ASI, CLEO, BepInEx…). Bouton **+ Ajouter un jeu** pour le reste.

### Un menu de jeux plein écran

![Le menu de jeux](docs/captures/menu-jeux.jpg)

Les covers défilent, avec l'image et le logo du jeu choisi, le temps de jeu et la dernière session.
Filtres par plateforme, et tout se pilote à la **manette Xbox** (A jouer, B fermer, LB/RB filtres, Y tri).

### Des widgets et une horloge à ton goût

<img src="docs/captures/parametres-bureau.png" alt="Paramètres, onglet Bureau : horloge et fond" width="420" align="right">

- **Widgets** : musique en cours, météo, calendrier, système (processeur, mémoire, disque), jeux récents,
  son, réseau, icônes cachées, note, consommation IA, minuteur, horloges du monde, presse-papiers.
  Clic droit sur le bureau > **Ajouter un widget**, puis **Disposer les widgets** pour les déplacer
  et leur donner la largeur et la hauteur que tu veux.
- **Horloge** : taille, police, épaisseur, couleur, format (14:05, avec secondes, 2:05 PM), date affichée ou non.
- **Apparence** : couleur du thème, transparence et flou du verre, arrondi des coins,
  applis et taille des icônes du dock, grossissement au survol, masquage du dock.
- Fond d'écran de Windows ou une image à toi.
- **S'adapte tout seul à l'écran**, sans réglage : ultra-large, 16:9, 16:10, 5:4, portable en 125 % ou 150 %…
  Sur un petit écran, l'heure, le menu de jeux et le dock se réduisent ; les widgets gardent une disposition
  pour chaque écran (en revenant sur un écran, ils reprennent exactement leur place).

<br clear="right">

---

## Où on en est

**Version 1.1** : Nacre en anglais, chinois et russe, mises à jour automatiques, aperçu des fenêtres
dans le dock, clic droit dans la recherche et notifications en haut à droite. (La v1.02 avait apporté la
Dynamic Island, le volet des notifications, les widgets à la taille voulue et un Nacre bien plus léger.) Nacre sert au quotidien sur le PC de son auteur
(Windows 11, écran ultra-large 3440×1440) : dock, petits docks, île, notifications, widgets, recherche,
menu de jeux, réglages rapides et son sont complets.

### Limites connues

- **Un seul écran** : Nacre s'affiche sur l'écran principal ; les autres écrans gardent le bureau Windows.
- **Pas encore signé** : d'où l'avertissement de Windows à la première installation.
- **Mode avion** : la tuile coupe le Wi-Fi et le Bluetooth plutôt que d'activer le mode avion officiel de Windows.
- **Changement de sortie audio** : il passe par la même interface que les paramètres son de Windows,
  qui n'est pas documentée par Microsoft ; une future mise à jour de Windows pourrait la changer.
- **Notifications des autres applis** : Windows demande une autorisation la première fois.
- **Bibliothèque Epic complète** : il faut le launcher Epic (pas de connexion au compte).
- Si Nacre est arrêté brutalement (Gestionnaire des tâches), la barre des tâches Windows peut rester cachée :
  le zip contient **Secours - remettre la barre Windows** pour la faire revenir.

### À venir

- Plusieurs écrans (un dock par écran).
- Installateur signé (plus d'avertissement de Windows).
- Liste des réseaux Wi-Fi directement dans les réglages rapides.
- Rendez-vous du calendrier dans le widget Calendrier.
- Widget de raccourcis de dossiers.
- Thème clair.

Une idée, un bug ? Ouvre une [issue](../../issues).

---

## Tes données

Tout reste sur ton PC. Les réglages sont dans `%APPDATA%\Nacre\settings.json` (ta clé API Steam y est gardée
si tu en mets une, jamais ailleurs) et le cache des images dans `%LOCALAPPDATA%\Nacre`.
Nacre ne contacte que Steam (covers des jeux, et ta bibliothèque si tu lui donnes une clé API)
et Open-Meteo pour le widget Météo (seulement la ville choisie), ainsi que la page GitHub du projet
pour savoir s'il existe une nouvelle version (aucune donnée envoyée). Le widget Consommation IA lit les journaux
de Claude Code et Codex sur ton PC ; si tu lui donnes une clé d'API, il ne l'envoie qu'au service concerné.
La recherche des mises à jour se coupe dans **Paramètres > Général > Mises à jour**.

---

## Code signing policy

*Signature du code.* Une demande de signature gratuite est en cours auprès de la SignPath Foundation
(projets open source). Les versions seront alors signées par les serveurs de GitHub, à partir du code de ce dépôt
(fichier `.github/workflows/construire.yml`), et chaque signature sera approuvée à la main.

- Committers and reviewers: [loris-d744](https://github.com/loris-d744)
- Approvers: [loris-d744](https://github.com/loris-d744)
- Privacy policy: see [Tes données](#tes-données) above. Nacre only contacts Steam (game covers, and your library
  if you give it an API key), Open-Meteo (the city you chose, for the Weather widget) and this GitHub page
  (to check for updates; can be turned off). Nothing else leaves your PC.

Licence : [MIT](LICENSE).

---

## Pour les développeurs

C# / WPF, .NET 8. Il faut le [SDK .NET 8](https://dotnet.microsoft.com/download).

| Commande | Effet |
|---|---|
| `dotnet run --project src/Nacre` | lancer depuis le code |
| `scripts\installer.ps1` | compiler et installer sa copie de développement |
| `scripts\creer-release.ps1` | construire le zip public dans `artifacts\` (programme autonome, .NET compris) |
| `Nacre.exe --quitter` | fermer Nacre et remettre la barre Windows |
| `Nacre.exe --restaurer-barre` | remettre la barre Windows (secours) |
| `Nacre.exe --diagnostic rapport.txt` | lister les applis et jeux détectés, sans toucher au bureau |
| `Nacre.exe --capture dossier` | test : photographie chaque fenêtre puis quitte |
| `Nacre.exe --vitrine dossier` | captures de l'écran pour cette page |
| `Nacre.exe --tests rapport.txt` | tests de la logique (grille de la barre, styles) : PASS ou FAIL par test |

```
src/Nacre/
  App*.cs              démarrage, modes de commande, tests
  Views/               bureau, dock et petits docks, widgets, verre, menu de jeux, paramètres
  Services/            applis et jeux, covers, son, barre Windows, thème, réglages
  Native/              appels Windows (icônes, manette, fenêtres)
release/               fichiers du zip public (mode d'emploi, installation, désinstallation)
```

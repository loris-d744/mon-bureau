<p align="center">
  <img src="docs/icone.png" width="96" alt="Icône de MonBureau">
</p>

<h1 align="center">MonBureau</h1>

<p align="center">
  Un bureau Windows épuré et moderne : un dock en verre liquide, des widgets et un vrai menu de jeux.<br>
  Toutes les fonctions de Windows restent là, et on revient au bureau normal en un clic.
</p>

<p align="center">
  <a href="../../releases/latest"><b>Télécharger la dernière version</b></a>
  · Windows 11 · 64 bits · gratuit · rien d'autre à installer
</p>

![Le bureau MonBureau : horloge, widgets et dock](docs/captures/bureau.jpg)

---

## Installer en 1 minute

1. Télécharge **MonBureau-v1.01.zip** dans la page [Releases](../../releases/latest).
2. Clic droit sur le zip > **Extraire tout**.
3. Double-clique sur **Installer MonBureau**.
   Si Windows affiche « Windows a protégé votre ordinateur » : **Informations complémentaires** > **Exécuter quand même**
   (MonBureau n'est pas encore signé par un éditeur reconnu).

C'est tout : pas besoin d'être administrateur ni d'installer .NET. MonBureau s'ouvre, et il se lance
ensuite tout seul au démarrage de Windows (réglable dans ses paramètres).

**Désinstaller** : Paramètres Windows > Applications > Applications installées > MonBureau > Désinstaller.
Tout est retiré et la barre des tâches Windows revient. Le mode d'emploi complet est dans le fichier
`LISEZ-MOI.txt` du zip.

---

## Ce que fait MonBureau

### Un dock à la place de la barre des tâches

<img src="docs/captures/dock.jpg" alt="Le dock" width="620">

- Tes applis épinglées et les fenêtres ouvertes, avec un léger grossissement au survol.
- Tu choisis les applis du dock : **Paramètres > Personnaliser > Applis du dock** (ajouter, remettre dans l'ordre, retirer),
  ou clic droit sur une icône. Une appli ouverte reste sur son icône, jamais en double.
- Clic droit sur une icône : épingler, déplacer, ouvrir une nouvelle fenêtre, réduire, fermer.
- Le dock se range quand une fenêtre passe dessous ou qu'une appli prend tout l'écran,
  et revient quand la souris touche le bas de l'écran (comme sur Mac).
- **Petit dock de gauche** : la corbeille et le menu d'alimentation (verrouiller, veille, redémarrer, arrêter, quitter MonBureau).
- **Petit dock de droite** : icônes cachées, langue du clavier, réseau et son.
- Vrai **verre liquide** : on voit ce qu'il y a derrière, flouté par Windows. Ou, au choix, un fond uni ou légèrement ombré.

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

<img src="docs/captures/personnaliser.jpg" alt="Onglet Personnaliser" width="300" align="right">

- **Widgets** : musique en cours, météo, calendrier, système (processeur, mémoire, disque), jeux récents,
  son, réseau, icônes cachées, note. Clic droit sur le bureau > **Ajouter un widget**,
  puis **Disposer les widgets** pour les déplacer et les agrandir (de 75 à 200 %).
- **Horloge** : taille, police, épaisseur, couleur, format (14:05, avec secondes, 2:05 PM), date affichée ou non.
- **Personnaliser** : couleur du thème, transparence et flou du verre, arrondi des coins,
  applis et taille des icônes du dock, grossissement au survol, masquage du dock.
- Fond d'écran de Windows ou une image à toi.
- **S'adapte tout seul à l'écran**, sans réglage : ultra-large, 16:9, 16:10, 5:4, portable en 125 % ou 150 %…
  Sur un petit écran, l'heure, le menu de jeux et le dock se réduisent ; les widgets gardent une disposition
  pour chaque écran (en revenant sur un écran, ils reprennent exactement leur place).

<br clear="right">

---

## Où on en est

**Version 1.01** : la première version publique (1.00), plus l'adaptation automatique à tous les écrans. MonBureau sert au quotidien sur le PC de son auteur
(Windows 11, écran ultra-large 3440×1440) : dock, petits docks, widgets, recherche, menu de jeux,
réglages rapides et son sont complets.

### Limites connues

- **Un seul écran** : MonBureau s'affiche sur l'écran principal ; les autres écrans gardent le bureau Windows.
- **Interface en français uniquement.**
- **Pas encore signé** : d'où l'avertissement de Windows à la première installation.
- **Mode avion** : la tuile coupe le Wi-Fi et le Bluetooth plutôt que d'activer le mode avion officiel de Windows.
- **Changement de sortie audio** : il passe par la même interface que les paramètres son de Windows,
  qui n'est pas documentée par Microsoft ; une future mise à jour de Windows pourrait la changer.
- **Notifications** : on garde celles de Windows (Windows + N).
- **Bibliothèque Epic complète** : il faut le launcher Epic (pas de connexion au compte).
- Si MonBureau est arrêté brutalement (Gestionnaire des tâches), la barre des tâches Windows peut rester cachée :
  le zip contient **Secours - remettre la barre Windows** pour la faire revenir.

### À venir

- Plusieurs écrans (un dock par écran).
- Mises à jour automatiques et installateur signé (plus d'avertissement de Windows).
- Liste des réseaux Wi-Fi directement dans les réglages rapides.
- Centre de notifications et calendrier intégrés.
- Interface en anglais.
- Nouveaux widgets (presse-papiers, minuteur, raccourcis de dossiers).
- Thème clair.

Une idée, un bug ? Ouvre une [issue](../../issues).

---

## Tes données

Tout reste sur ton PC. Les réglages sont dans `%APPDATA%\MonBureau\settings.json` (ta clé API Steam y est gardée
si tu en mets une, jamais ailleurs) et le cache des images dans `%LOCALAPPDATA%\MonBureau`.
MonBureau ne contacte que Steam (covers des jeux, et ta bibliothèque si tu lui donnes une clé API)
et Open-Meteo pour le widget Météo (seulement la ville choisie).

---

## Pour les développeurs

C# / WPF, .NET 8. Il faut le [SDK .NET 8](https://dotnet.microsoft.com/download).

| Commande | Effet |
|---|---|
| `dotnet run --project src/MonBureau` | lancer depuis le code |
| `scripts\installer.ps1` | compiler et installer sa copie de développement |
| `scripts\creer-release.ps1` | construire le zip public dans `artifacts\` (programme autonome, .NET compris) |
| `MonBureau.exe --quitter` | fermer MonBureau et remettre la barre Windows |
| `MonBureau.exe --restaurer-barre` | remettre la barre Windows (secours) |
| `MonBureau.exe --diagnostic rapport.txt` | lister les applis et jeux détectés, sans toucher au bureau |
| `MonBureau.exe --capture dossier` | test : photographie chaque fenêtre puis quitte |
| `MonBureau.exe --vitrine dossier` | captures de l'écran pour cette page |

```
src/MonBureau/
  App*.cs              démarrage, modes de commande, tests
  Views/               bureau, dock et petits docks, widgets, verre, menu de jeux, paramètres
  Services/            applis et jeux, covers, son, barre Windows, thème, réglages
  Native/              appels Windows (icônes, manette, fenêtres)
release/               fichiers du zip public (mode d'emploi, installation, désinstallation)
```

# MonBureau

Un bureau Windows épuré et moderne, qui garde toutes les fonctions de Windows.

- **Bureau** : horloge, recherche (tape n'importe où), applications et jeux séparés, avec tri
  (nom, récent, plus utilisé / récent, A→Z, temps de jeu, plateforme).
- **Barre** : remplace la barre des tâches Windows (Démarrer, recherche, fenêtres ouvertes,
  réseau/son/batterie → Win+A, horloge → Win+N). Elle s'efface derrière les jeux en plein écran.
- **Menu jeux** : plein écran, covers qui défilent, image de fond et logo du jeu sélectionné,
  filtres par plateforme, compatible manette Xbox (A jouer, B fermer, LB/RB filtres, Y tri).

## Jeux détectés

| Source | Ce qui est lu |
|---|---|
| Steam | jeux installés, temps de jeu, dernière session ; bibliothèque complète avec une clé API Steam (Paramètres) |
| Epic | manifestes du launcher et raccourcis `com.epicgames.launcher://` |
| GOG | registre GOG Galaxy |
| Rockstar | registre Rockstar Games |
| Xbox / Game Pass | dossiers `XboxGames` |
| Moddés & non officiels | raccourcis du bureau / menu Démarrer vers un .exe dans un dossier de jeu (ex. `C:\JEUX`), mods repérés (ASI, modloader, CLEO, BepInEx…) |
| Ajout manuel | bouton **+ Ajouter un jeu** : dossier du jeu puis son .exe |

Clic droit sur un jeu : renommer, changer la cover, ouvrir le dossier, ranger dans les applis, masquer.
Les covers viennent du cache de Steam ou du magasin Steam.

## Installer / lancer

Il faut le [SDK .NET 8](https://dotnet.microsoft.com/download).

```powershell
powershell -ExecutionPolicy Bypass -File scripts\installer.ps1
```

Pour développer : `dotnet run --project src/MonBureau`.

## Commandes utiles

| Commande | Effet |
|---|---|
| `MonBureau.exe --quitter` | ferme MonBureau et remet la barre Windows |
| `MonBureau.exe --restaurer-barre` | remet la barre Windows (secours après un plantage) |
| `MonBureau.exe --diagnostic rapport.txt` | liste les applis et jeux détectés, sans toucher au bureau |
| `MonBureau.exe --capture dossier` | test : photographie les fenêtres puis quitte |

En dernier recours, `scripts\restaurer-barre-windows.ps1`.

Pour retirer MonBureau du PC : `scripts\desinstaller.ps1` (garde les réglages ; `-ToutSupprimer` les efface aussi).

Réglages et cache : `%APPDATA%\MonBureau\settings.json` (contient ta clé Steam, jamais dans le repo)
et `%LOCALAPPDATA%\MonBureau\cache`.

## Organisation du code

```
src/MonBureau/
  App.xaml(.cs)          démarrage, thème, modes de commande
  Views/                 DesktopWindow (bureau), BarWindow (barre), GameMenuWindow (menu jeux), dialogues
  Services/              détection des applis et jeux, covers, barre Windows, réglages
  Native/                appels Windows (icônes, manette, fenêtres)
```

## Limites connues

- Les icônes de la zone de notification (Discord, Steam…) ne sont pas encore reprises dans la barre.
- Écran principal seulement pour l'instant.
- Bibliothèque Epic complète : demande le launcher Epic avec son cache (pas de connexion au compte).

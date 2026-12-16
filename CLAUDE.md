# Nacre — notes pour Claude

Bureau personnalisé pour Windows 11 qui remplace la barre des tâches : dock façon Mac, deux petits docks
dans les coins, widgets, heure, recherche, panneau applis et jeux, menu de jeux plein écran, réglages rapides.

Anciennement **MonBureau** (renommé en v1.2). Nacre reprend tout seul `%APPDATA%\MonBureau` (réglages) et son
installateur retire l'ancienne installation. La page GitHub s'appelle maintenant `loris-d744/nacre` : les v1.1 (ancienne adresse) ne se mettent pas à jour seules.

## Façon de travailler

- **Répondre en français**, avec des mots simples et sans jargon : l'utilisateur n'est pas développeur.
- Le dépôt GitHub est **public** : jamais de clé, de mot de passe, d'adresse e-mail ni d'info perso dans le code,
  les commits, le README ou les notes de release.
- La clé Steam vit uniquement dans `%APPDATA%\Nacre\settings.json`. Ne jamais l'afficher ni la copier :
  dans ce fichier, ne lire que les champs utiles.
- **Commits** : l'utilisateur reste l'auteur (l'e-mail no-reply GitHub est déjà configuré dans le dépôt).
  Ne pas utiliser `--author`. Finir le message par la ligne `Co-Authored-By:` de Claude.
- Branche unique : `v1-bureau` (pas de `main`). On commit et on pousse directement dessus.
- Ne pas déplacer de force un tag déjà publié : faire une nouvelle version (v1.02, v1.03…).
- N'arrêter que les programmes qu'on a soi-même lancés.

## Structure

- `src/Nacre` : appli WPF .NET 8 (`net8.0-windows10.0.19041.0`), dépend de ManagedShell.
  - `Views/BarWindow*` : le dock et les petits docks (masquage auto, coins, réduction sur écran étroit).
  - `Views/DesktopWindow*` : le bureau (heure, widgets, panneau applis et jeux).
  - `Views/GameMenuWindow*` : le menu de jeux plein écran (manette et clavier).
  - `Views/SettingsWindow.cs` : les paramètres. `Views/Dialogs.cs` : `DarkWindow`, base des fenêtres.
  - `Views/Glass.cs` + `BlurBehind.cs` : l'effet verre (flou réel de Windows sous les verres flottants).
  - `Views/SafeArea.cs` : adaptation à l'écran. `Side()` garde le contenu dans une zone 16:9 centrale
    (écrans ultra-larges) ; `Fit` réduit l'heure et le menu de jeux sur les petits écrans.
  - `Services/Library.cs` : applis, jeux et dock (pas de doublons ; `FindApp` relie une fenêtre à son appli).
  - `Services/Settings.cs` : réglages enregistrés dans `%APPDATA%\Nacre\settings.json`.
  - `App.xaml.cs`, `App.Showcase.cs` : démarrage et modes en ligne de commande.
  - `Lang/{en,zh,ru}.json` + `Services/L.cs` : traductions, rangées par texte français. Les textes fixes
    sont traduits tout seuls à l'affichage ; ceux avec des nombres passent par `T("… {0} …", n)`.
  - `Services/Updater.cs` : mises à jour depuis les Releases GitHub. Pour tester : lancer la copie de debug avec
    la variable d'environnement `NACRE_VERSION_TEST=1.0` (vérifie au bout de 5 s et installe la dernière version).
- `release/` : modèles du zip (LISEZ-MOI, scripts `.cmd` d'installation, de désinstallation et de secours).
- `scripts/creer-release.ps1` : construit le zip dans `artifacts/`.
- `docs/captures/` : captures d'écran du README.

## Construire, lancer, tester

- Build : `dotnet build src/Nacre -c Debug`.
- Exe de debug : `src/Nacre/bin/Debug/net8.0-windows10.0.19041.0/Nacre.exe`.
- Copie installée : `%LOCALAPPDATA%\Programs\Nacre\Nacre.exe`. Une seule instance tourne à la fois :
  lancer `Nacre.exe --quitter` sur la copie installée avant de lancer celle de debug, puis relancer
  la copie installée à la fin.
- Modes utiles :
  - `--diagnostic <fichier>` : liste les jeux, les applis, le dock et les fenêtres ouvertes.
  - `--vitrine <dossier>` : réduit les fenêtres, ajoute des widgets de démo, prend 13 captures de l'écran
    (bureau, widgets en disposition, île, notifications, dock, son, réglages rapides, icônes cachées, applis, jeux, apparence, réglages de l'île, menu de jeux) avec musique et notifications de démo, puis quitte.
- Avant un test qui change les réglages, sauvegarder `settings.json` et le remettre après.
- Pour tester d'autres résolutions : changer la résolution juste le temps du test (ChangeDisplaySettings,
  sans l'enregistrer), et toujours la remettre ensuite dans un `finally`.
  Testé de 1280×720 à 3440×1440.

## Publier une version

1. Monter `<Version>` et `<InformationalVersion>` dans `src/Nacre/Nacre.csproj`, ainsi que le nom du zip
   et le numéro de version dans `README.md`.
2. `powershell -ExecutionPolicy Bypass -File scripts\creer-release.ps1` → `artifacts\Nacre-vX.YY.zip`.
3. Tester : extraire le zip, lancer `fichiers\installer.ps1 -SansPause`, vérifier que la version installée tourne.
4. Commit, push, puis `gh release create vX.YY artifacts/Nacre-vX.YY.zip --target v1-bureau --notes-file …`
   (notes en français : Nouveau, Corrigé, Installer).
5. La publication lance `.github/workflows/construire.yml` sur GitHub : une fois SignPath configuré
   (voir `docs/signature.md`), il remplace le zip par une version signée, après approbation dans SignPath.

## Où on en est

- Dernière version publiée : **v1.1** (langues, mises à jour automatiques, aperçu des fenêtres, clic droit dans la recherche).
- Limites connues et idées à venir : voir les sections correspondantes du `README.md`
  (entre autres : un seul écran géré, plusieurs écrans à venir).

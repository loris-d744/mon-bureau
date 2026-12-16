# Signer MonBureau gratuitement avec SignPath

But : faire disparaître l'avertissement bleu « Windows a protégé votre ordinateur ».
La SignPath Foundation signe gratuitement les projets open source. Le certificat est à son nom
(l'éditeur affiché sera « SignPath Foundation »).

Tout est déjà prêt dans le dépôt :

- `LICENSE` : licence open source MIT (obligatoire).
- `.github/workflows/construire.yml` : GitHub construit le zip lui-même, à partir du code
  (obligatoire : SignPath ne signe que ce qui est construit par GitHub).
  La signature ne s'active que quand les réglages SignPath existent (étape 4).
- `.signpath/artifact-configuration.xml` : ce qu'il faut signer (`MonBureau.exe`).
- README : section « Code signing policy » (rôles et données personnelles), demandée par SignPath.

## 1. Avant de faire la demande

- Activer la **double authentification** sur ton compte GitHub (obligatoire) :
  GitHub > Settings > Password and authentication > Two-factor authentication.
- Vérifier que la construction marche : onglet **Actions** du dépôt > **Construire MonBureau** >
  **Run workflow**. Au bout de quelques minutes, le zip apparaît en bas du résultat.

## 2. Faire la demande

Sur https://signpath.org/apply. Réponses utiles :

- Projet : MonBureau, https://github.com/loris-d744/mon-bureau
- Licence : MIT
- Construction : GitHub Actions (`.github/workflows/construire.yml`), sur les serveurs de GitHub
- Ce qui est signé : `MonBureau.exe` (programme autonome .NET 8, WPF)
- Ce que fait le programme : remplace la barre des tâches de Windows par un dock, des widgets et un menu de jeux.
- Équipe : une seule personne (toi), qui écrit le code, relit et approuve les signatures.

SignPath répond par e-mail. L'acceptation est à leur choix.

## 3. Une fois accepté : dans SignPath

- Activer la double authentification sur le compte SignPath aussi.
- Dans le projet SignPath : **Artifact configurations** > coller le contenu de `.signpath/artifact-configuration.xml`.
- Relier le projet au dépôt GitHub (« Trusted build system : GitHub.com »), comme SignPath l'explique.
- Créer un **jeton d'API** (API token) pour un utilisateur « CI ».

## 4. Une fois accepté : dans GitHub

Dépôt > Settings > Secrets and variables > Actions :

- Onglet **Secrets** > New repository secret : `SIGNPATH_API_TOKEN` = le jeton d'API de SignPath.
- Onglet **Variables** > New repository variable (valeurs lues dans SignPath) :
  - `SIGNPATH_ORGANIZATION_ID` : l'identifiant de l'organisation
  - `SIGNPATH_PROJECT_SLUG` : le nom court du projet (par ex. `MonBureau`)
  - `SIGNPATH_SIGNING_POLICY_SLUG` : la règle de signature (souvent `release-signing`)
  - `SIGNPATH_ARTIFACT_CONFIGURATION_SLUG` : le nom de la configuration de l'étape 3

Ne jamais mettre le jeton ailleurs que dans les Secrets de GitHub (le dépôt est public).

## 5. Ensuite, à chaque version

On publie comme d'habitude (`gh release create …`). GitHub reconstruit alors le zip, l'envoie à SignPath,
attend que tu **approuves la signature** dans SignPath (lien reçu par e-mail ou dans le résultat de la
construction), puis remplace le zip de la version par le zip signé.

Il faudra aussi ajouter cette ligne dans la section « Code signing policy » du README :

> Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)

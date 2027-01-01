# Publier une version

L'appli s'installe et se met à jour avec [Velopack](https://velopack.io). Un ami télécharge **un seul fichier**, `AtheiyaPlayerApp-win-Setup.exe`, la première fois. Ensuite le menu Compte propose « Mettre à jour vers x » quand une version plus récente est publiée : un clic, l'appli redémarre, la connexion et les réglages sont toujours là.

## À savoir
- **Où vivent les choses.** L'appli installée est dans `%LOCALAPPDATA%\AtheiyaPlayerApp` (remplacée à chaque mise à jour). Les données de l'utilisateur sont dans `%LOCALAPPDATA%\AtheiyaPlayer` (identifiant d'appareil, images, profil de connexion) et la session dans le Coffre de Windows : rien de tout ça n'est touché par une mise à jour. Ne jamais donner à `--packId` le nom `AtheiyaPlayer`, ce serait le même dossier que les données.
- **Taille.** Le premier téléchargement pèse environ 260 Mo (LibVLC en fait 300 Mo décompressés). Une mise à jour ne télécharge que la différence : moins d'1 Mo quand seul le code de l'appli change.
- **Avertissement Windows.** Tant que l'appli n'est pas signée, Windows affiche « éditeur inconnu » à la première installation : *Informations complémentaires*, puis *Exécuter quand même*. Une signature de code supprime l'avertissement mais coûte de l'argent.
- **Le numéro de version** est celui que tu donnes à `-p:Version` et `--packVersion` (les deux doivent être identiques). Il doit toujours augmenter.

## Une fois, sur ton PC
```powershell
dotnet tool install -g vpk --version 1.2.161 --add-source https://api.nuget.org/v3/index.json
gh auth login
```
`vpk` doit rester à la version de la bibliothèque Velopack du projet (1.2.161).

## À chaque version (exemple : 1.1.0)
```powershell
.\scripts\release.ps1 -Version 1.1.0
```
Le script lance les tests (rien n'est publié s'ils échouent), fait une compilation propre, publie le dossier autonome, récupère les versions déjà en ligne pour fabriquer la petite mise à jour (moins d'1 Mo), puis envoie `Setup.exe`, les paquets et les index dans une Release de ce dépôt (`CocaB1Frais/atheiya-player-releases`, public). Avec `-NoUpload`, il fabrique seulement le dossier `Releases`. Le numéro doit toujours augmenter.

## Brancher la mise à jour sur le dépôt
Dans `src/AtheiyaPlayer.App/Services/Updater.cs`, la constante `GithubRepoUrl` donne l'adresse du dépôt qui porte les Releases. Vide, **les mises à jour sont désactivées**.

**Un seul dépôt, public :** l'appli de tes amis ne peut pas lire une Release privée sans jeton, et un jeton glissé dans l'appli peut être extrait. Le dépôt est donc public, code et Releases ensemble. Son nom (`atheiya-player-releases`) est celui que les installations existantes interrogent : ne le renomme pas et ne le supprime pas sans publier d'abord une version qui pointe vers la nouvelle adresse.

## Mises à jour automatiques
À l'ouverture, `ShellPage.RefreshUpdateAsync` cherche une version et la télécharge sans rien afficher. `Updater.InstallAfterExit` l'installe à la fermeture de la fenêtre. Si le PC s'éteint avant, Velopack l'installe au lancement suivant. **Une version publiée arrive donc chez tout le monde sans leur accord : essaie-la avant.**

## Tester une mise à jour sans rien publier
Variable d'environnement `ATHEIYA_UPDATE_FEED` : un dossier ou une adresse qui contient les fichiers packés. L'appli doit avoir été **installée** avec `Setup.exe` (une version lancée depuis le code source ne se met jamais à jour).

Désinstaller : `%LOCALAPPDATA%\AtheiyaPlayerApp\Update.exe --uninstall`.

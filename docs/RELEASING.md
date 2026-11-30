# Publier une version

L'appli s'installe et se met à jour avec [Velopack](https://velopack.io). Un ami télécharge **un seul fichier**, `AtheiyaPlayerApp-win-Setup.exe`, la première fois. Ensuite le menu Compte propose « Mettre à jour vers x » quand une version plus récente est publiée : un clic, l'appli redémarre, la connexion et les réglages sont toujours là.

## À savoir
- **Où vivent les choses.** L'appli installée est dans `%LOCALAPPDATA%\AtheiyaPlayerApp` (remplacée à chaque mise à jour). Les données de l'utilisateur sont dans `%LOCALAPPDATA%\AtheiyaPlayer` (identifiant d'appareil, images, profil de connexion) et la session dans le Coffre de Windows : rien de tout ça n'est touché par une mise à jour. Ne jamais donner à `--packId` le nom `AtheiyaPlayer`, ce serait le même dossier que les données.
- **Taille.** Le premier téléchargement pèse environ 260 Mo (LibVLC en fait 300 Mo décompressés). Une mise à jour ne télécharge que la différence : moins d'1 Mo quand seul le code de l'appli change.
- **Avertissement Windows.** Tant que l'appli n'est pas signée, Windows affiche « éditeur inconnu » à la première installation : *Informations complémentaires*, puis *Exécuter quand même*. Une signature de code supprime l'avertissement mais coûte de l'argent.
- **Le numéro de version** est celui que tu donnes à `-p:Version` et `--packVersion` (les deux doivent être identiques). Il doit toujours augmenter.

## Une fois, sur ton PC
```powershell
dotnet tool install -g vpk --add-source https://api.nuget.org/v3/index.json
```

## À chaque version (exemple : 1.1.0)
```powershell
dotnet publish src/AtheiyaPlayer.App -c Release -r win-x64 --self-contained -p:Version=1.1.0 -o publish/1.1.0
vpk download github --repoUrl https://github.com/<proprietaire>/<depot> --outputDir Releases
vpk pack --packId AtheiyaPlayerApp --packTitle "Atheiya Player" --packVersion 1.1.0 --packDir publish/1.1.0 --mainExe AtheiyaPlayer.App.exe --outputDir Releases
```
La deuxième commande récupère les versions déjà publiées pour que Velopack fabrique la petite mise à jour (delta). Ensuite, envoie le contenu de `Releases` dans une *Release* GitHub (`vpk upload github` ou à la main sur le site) : `Setup.exe`, les `.nupkg`, `releases.win.json` et `RELEASES`.

## Brancher la mise à jour sur le dépôt
Dans `src/AtheiyaPlayer.App/Services/Updater.cs`, la constante `GithubRepoUrl` est vide : **les mises à jour sont désactivées tant qu'elle l'est**. Mets-y l'adresse du dépôt qui porte les Releases.

**Dépôt privé :** l'appli de tes amis ne peut pas lire une Release privée sans jeton, et un jeton glissé dans l'appli peut être extrait. Deux solutions : un second dépôt public qui ne contient que les fichiers des Releases (le code reste privé), ou héberger les fichiers de `Releases` sur un site à toi et utiliser `SimpleWebSource`.

## Tester une mise à jour sans rien publier
Variable d'environnement `ATHEIYA_UPDATE_FEED` : un dossier ou une adresse qui contient les fichiers packés. L'appli doit avoir été **installée** avec `Setup.exe` (une version lancée depuis le code source ne se met jamais à jour).

Désinstaller : `%LOCALAPPDATA%\AtheiyaPlayerApp\Update.exe --uninstall`.

# Atheiya Player

Client Windows pour ton serveur Jellyfin, avec connexion en un clic par Atheiya Auth.

## Installer
1. Ouvre la dernière version dans **Releases** (à droite sur cette page).
2. Télécharge **AtheiyaPlayerApp-win-Setup.exe** (environ 260 Mo) et lance-le.
3. Windows affiche « Windows a protégé votre ordinateur » parce que l'appli n'est pas signée : clique sur **Informations complémentaires**, puis **Exécuter quand même**.
4. Clique sur **Se connecter avec Atheiya Auth**.

## Mettre à jour
Rien à faire : à l'ouverture, l'appli télécharge la nouvelle version en silence et l'installe quand tu la fermes. Au lancement suivant, tu es à jour et toujours connecté. Pour l'avoir tout de suite, clique sur **Redémarrer pour passer en x**, en haut à droite. Sur un partage de connexion ou un forfait limité, l'appli ne télécharge rien sans ton clic.

Jusqu'à la 1.8.0, il faut le faire une fois à la main : icône du compte, puis **Mettre à jour vers x**.

## Désinstaller
Paramètres Windows, Applications, Atheiya Player.

## Reprendre le projet (développement)
Ce dépôt contient le code **et** les versions installables (onglet Releases).

```bash
git clone https://github.com/CocaB1Frais/atheiya-player-releases.git
cd atheiya-player-releases
dotnet test tests/AtheiyaPlayer.Core.Tests     # les tests du cœur
dotnet build AtheiyaPlayer.slnx -c Release     # l'appli (SDK .NET 10, Windows)
```

- Architecture, méthode et règles : `docs/2026-11-30-atheiya-player-design.md`, `docs/RELEASING.md`.
- **Suite du projet (demandes Seerr) : `docs/SEERR-HANDOFF.md`.**
- Publier une version envoie la mise à jour à tous les utilisateurs : demande d'abord l'accord du propriétaire.

Crédits des logiciels tiers : `THIRD-PARTY-NOTICES.md`. Aucune licence n'a encore été choisie pour le code : sans licence, tous les droits restent réservés au propriétaire.

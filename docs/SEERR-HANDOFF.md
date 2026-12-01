# Passation : terminer les demandes (Seerr) dans Atheiya Player

Ce document s'adresse à la personne qui gère le serveur (Portainer, authentik, Jellyfin) et à son Claude. Il dit où en est le projet,
ce qui bloque, ce qu'il faut faire côté serveur, puis côté appli. Lis-le en entier avant de toucher à quoi que ce soit.

> **Le but** : dans l'appli Windows « Atheiya Player », l'onglet **Demandes** doit permettre de chercher un film ou une série absent de
> la médiathèque et de le **demander** (Seerr), sans quitter l'appli. Tout le code de l'appli est déjà écrit. **Ce qui manque est
> côté serveur** : Seerr ne reconnaît pas les comptes Jellyfin.

---

## 1. Le projet en deux minutes

- **Appli** : client Windows natif pour le Jellyfin du groupe (`https://jellyfin.atheiya.com`, Jellyfin 12.2.0). WinUI 3, C# .NET 10,
  Windows App SDK 2.7, non packagée, autonome. Connexion par « Se connecter avec Atheiya Auth » (authentik, plugin SSO de Jellyfin).
- **Dépôt** : `atheiya-player` (privé ; le propriétaire du projet doit te donner l'accès). Les versions publiques sont dans
  `CocaB1Frais/atheiya-player-releases` (installeur et mises à jour automatiques, Velopack). Version actuelle : **1.5.1**.
- **Déjà fait** : parcours de la médiathèque, lecteur, tirage au sort en « ouverture de caisse », téléchargements hors ligne,
  animations, installeur et mise à jour en un clic.
- **À faire** : les **Demandes**. L'onglet a été **retiré de la barre** (commentaire dans `src/AtheiyaPlayer.App/ShellPage.xaml.cs`,
  cherche « Requests (Seerr) »). La page existe toujours dans le code.

## 2. Comment l'appli parle à Seerr (et pourquoi ça passe par Jellyfin)

L'appli **n'appelle jamais Seerr directement**. `seerr.atheiya.com` est derrière **authentik en forward-auth** : un client natif ne
peut pas passer. L'appli appelle donc Jellyfin, et c'est le plugin **Jellyfin Enhanced** qui relaie vers Seerr avec son adresse interne.

Routes du plugin utilisées (toutes exigent un jeton Jellyfin d'**utilisateur**, en-tête `Authorization: MediaBrowser ..., Token="..."`) :

| Route (sur `https://jellyfin.atheiya.com`) | Rôle | Réponse attendue |
|---|---|---|
| `GET /JellyfinEnhanced/jellyseerr/status` | Le lien Seerr est-il actif ? | `{"active":true}` |
| `GET /JellyfinEnhanced/jellyseerr/user-status` | Cet utilisateur est-il connu de Seerr ? | `{"active":true,"userFound":true}` |
| `GET /JellyfinEnhanced/jellyseerr/search?query=…&page=1` | Recherche | JSON de Seerr (`results[]`) |
| `GET /JellyfinEnhanced/jellyseerr/discover/trending?page=1` | Tendances (page vide) | JSON de Seerr |
| `POST /JellyfinEnhanced/jellyseerr/request` | Demande | `{"mediaType":"movie","mediaId":603}` ; série : `{"mediaType":"tv","mediaId":1399,"seasons":"all"}` |

Codes : `409` = déjà demandé, `403` = refusé (quota ou droits), `503` « Seerr integration is not configured or enabled » = lien inactif.

## 3. État actuel (mesuré le 1er décembre 2026)

Réglage du plugin Jellyfin Enhanced (Tableau de bord Jellyfin, Plugins, Jellyfin Enhanced, onglet Seerr) :

- Adresses (une par ligne) : `http://10.0.50.8:5055`, `http://10.0.50.8:5056`, `http://seerr:5055`.
- Clé API Seerr renseignée (Seerr, Réglages, Général). **Ne la copie jamais dans un fichier du dépôt ni dans un message.**
- Bouton « Test » : « Successfully connected to Seerr! ». Enregistré.
- « Auto import Jellyfin users to Seerr » : activé.

Réponses du serveur avec un jeton d'utilisateur :

```
/status       -> {"active":true}
/user-status  -> {"active":true,"userFound":false,"reason":"unlinked"}
```

Ce que disent les journaux de Jellyfin (Tableau de bord, Journaux, Jellyfin Enhanced) quand on clique « Import Users Now » :

```
Import failed at http://10.0.50.8:5055: UpstreamError 500 — Seerr returned 500 from http://10.0.50.8:5055/api/v1/user/import-from-jellyfin.
Import failed at http://10.0.50.8:5056: HtmlResponse 403 — Seerr returned non-JSON response (Content-Type: text/plain) ... reverse-proxy intercepted the request.
Connection error during bulk import at http://seerr:5055: Resource temporarily unavailable (seerr:5055)
No matching Jellyfin User ID found in the 8 users from http://10.0.50.8:5055
```

## 4. Le diagnostic

1. `:5055` est bien Seerr (JSON, 8 utilisateurs). `:5056` répond 403 en `text/plain` (c'est l'authentik/outpost ou un proxy : à ignorer),
   et le nom `seerr` ne se résout pas depuis le conteneur Jellyfin (à ignorer aussi). Ce bruit rouge est **normal**.
2. Le plugin retrouve l'utilisateur par son **identifiant Jellyfin** stocké dans Seerr. **Aucun des 8 comptes Seerr n'en a un** :
   ils ont été créés en local.
3. L'import automatique échoue en **500** sur `/api/v1/user/import-from-jellyfin`, et dans le profil Seerr d'un utilisateur, le menu
   « Link Account » ne propose que **Plex**.

**Conclusion (forte, pas prouvée jusqu'au bout)** : ce Seerr est configuré avec **Plex** comme serveur de médias, pas Jellyfin. Tant
qu'il en est ainsi, il ne peut ni importer ni lier des comptes Jellyfin. Pour confirmer, regarde dans Seerr : Réglages, Services/Plex
ou Jellyfin, et Réglages, Journaux (la ligne rouge qui apparaît à l'instant du clic sur « Import Users Now »).

## 5. Ce qu'il faut faire côté serveur (dans cet ordre)

**À faire avant tout** : sauvegarde le dossier de configuration de Seerr (le volume monté sur `/app/config`, contenant `settings.json`
et la base `db/db.sqlite3`). Les changements ci-dessous touchent les utilisateurs et les bibliothèques.

### Option A (recommandée) : passer Seerr sur Jellyfin

1. Vérifie dans la documentation de **ta version** de Seerr que le changement de type de serveur de médias est pris en charge, et ce
   qu'il fait aux utilisateurs et aux demandes existantes. Ne le suppose pas : lis-la. Si la bascule n'est pas possible sur une
   instance déjà configurée, passe à l'option B.
2. Réglages de Seerr, serveur de médias : choisis Jellyfin, renseigne l'adresse du Jellyfin (de préférence l'adresse interne, vue
   depuis le conteneur Seerr) et un compte administrateur Jellyfin. Relance la synchronisation des bibliothèques.
3. Importe les utilisateurs : Seerr, Utilisateurs, « Import Jellyfin Users » (ou, dans le plugin, « Import Users Now »).
4. Dans Seerr, vérifie les **droits** de chaque utilisateur importé (au minimum « Demander »), et les quotas si besoin.

### Option B : garder Plex

Il faut alors associer chaque compte Seerr à l'identifiant Jellyfin de la même personne (champ `jellyfinUserId` de la table `user`
de Seerr). Je n'ai **pas vérifié** que l'API de Seerr permette de l'écrire ; sinon c'est une modification directe de
`db.sqlite3` (Seerr arrêté, sauvegarde faite). C'est plus fragile : à n'utiliser que si l'option A est impossible.

### Option C (repli, sans toucher à Seerr)

Que l'onglet Demandes ouvre simplement `https://seerr.atheiya.com` dans le navigateur. Quelques lignes dans l'appli ; pas de
recherche dans l'appli.

### Vérifier que c'est réglé

Il faut un **jeton d'utilisateur** Jellyfin (pas une clé d'API : `user-status` doit savoir qui demande). Le plus simple : se connecter
à l'appli, dont le jeton est gardé dans le Coffre d'identifiants Windows, ressource `AtheiyaPlayer`. **N'affiche jamais ce jeton**
(attention : une erreur de `ConvertFrom-Json` sur ce mot de passe l'a déjà imprimé une fois ; ne l'analyse pas, c'est une chaîne brute).

```powershell
[void][Windows.Security.Credentials.PasswordVault,Windows.Security.Credentials,ContentType=WindowsRuntime]
$c = (New-Object Windows.Security.Credentials.PasswordVault).FindAllByResource("AtheiyaPlayer") | Select-Object -First 1
$c.RetrievePassword()
$h = @{ Authorization = "MediaBrowser Client=`"t`", Device=`"t`", DeviceId=`"t`", Version=`"1`", Token=`"$($c.Password)`"" }
foreach ($p in "status","user-status") {
  Invoke-RestMethod -Headers $h "https://jellyfin.atheiya.com/JellyfinEnhanced/jellyseerr/$p" | ConvertTo-Json -Compress
}
```

Résultat attendu : `{"active":true}` puis `{"active":true,"userFound":true}`. Tant que `userFound` est `false`, ne passe pas à la suite.

Teste aussi une recherche, et regarde la forme exacte de la réponse (voir §6) :

```powershell
Invoke-RestMethod -Headers $h "https://jellyfin.atheiya.com/JellyfinEnhanced/jellyseerr/search?query=matrix&page=1" | ConvertTo-Json -Depth 6
```

## 6. Ce qu'il reste à faire dans l'appli (une fois `userFound` à `true`)

Le code est écrit **d'après le format public de Seerr**, jamais testé contre le vrai serveur (la réponse a toujours été « inactif »).

1. **Vérifier les formes réelles** de la recherche, des tendances et de la demande, avec les commandes du §5. Fichiers :
   - `src/AtheiyaPlayer.Core/JellyfinClient.cs`, section « Seerr, through the Jellyfin Enhanced plugin » (`GetSeerrStatusAsync`,
     `SearchSeerrAsync`, `GetSeerrTrendingAsync`, `RequestSeerrAsync`, `ReadSeerrItems`).
   - `src/AtheiyaPlayer.Core/Seerr.cs` : `SeerrItem`, `SeerrAvailability` (statut Seerr : 2 en attente, 3 en traitement, 4 partiel,
     5 disponible), `SeerrRequestResult`.
   - Les tests sont dans `tests/AtheiyaPlayer.Core.Tests/SeerrTests.cs`. Si la vraie réponse diffère, **corrige le code et mets les
     tests à jour avec la vraie forme** (copie une réponse réelle, sans données personnelles).
2. **Tester dans l'appli** : titre déjà disponible (badge), titre déjà demandé (409), nouvelle demande, série (`seasons: "all"`),
   refus (403). Fichiers : `src/AtheiyaPlayer.App/Pages/RequestsPage.xaml(.cs)`, `ViewModels/SeerrCardVm.cs`, textes dans `Strings.cs`
   (`Requests…`, `Req…`, `Request…`, `SeerrOff…`).
3. **Remettre l'onglet dans la barre** : dans `ShellPage.xaml.cs`, rétablir
   `Add(Section.Requests, Fr.NavRequests, () => ShowPage(Section.Requests, typeof(RequestsPage), Fr.NavRequests));`
   avant la ligne de `Section.Downloads` (l'énumération `Section` contient encore `Requests`).
4. **Publier** (voir §8).

Message d'erreur à connaître : tant que Seerr est inactif ou que le compte n'est pas lié, la page affiche « Les demandes ne sont pas
encore activées sur le serveur. » (texte `SeerrOff` dans `Strings.cs`). C'est le comportement voulu, pas un bug.

## 7. Outils et méthode

**Prérequis** : Windows, SDK .NET 10 (`dotnet --version`), `gh` connecté (`gh auth login`), `vpk` 1.2.161
(`dotnet tool install -g vpk --version 1.2.161 --add-source https://api.nuget.org/v3/index.json`).

```bash
dotnet test tests/AtheiyaPlayer.Core.Tests          # 159 tests, doivent tous passer
dotnet build AtheiyaPlayer.slnx -c Release          # compilation
```

- **Architecture** : `AtheiyaPlayer.Core` (réseau, modèles, aucune interface, testé avec `FakeServer`) et `AtheiyaPlayer.App` (WinUI).
  Écris les tests du Core **avant** le code (TDD).
- **JSON** : pas de réflexion dans l'appli. On lit avec `JsonDocument` et on écrit avec `Utf8JsonWriter` (voir `JellyfinClient.cs`).
  N'ajoute pas `JsonSerializer.Deserialize<T>`.
- **Textes** : en français, centralisés dans `src/AtheiyaPlayer.App/Strings.cs` (classe `Fr`).
- **Animations** : maison, dans `src/AtheiyaPlayer.App/Services/Motion.cs` (animations de composition), pilotées par l'interrupteur
  « Animations » du menu du compte. N'utilise pas les transitions XAML intégrées : Windows les coupe quand « Afficher les
  animations » est désactivé.
- **Vérifier à l'écran** : l'appli se pilote avec UI Automation (`InvokePattern`, `ValuePattern`) et se capture avec `PrintWindow`
  (indicateur `PW_RENDERFULLCONTENT` = 2), ce qui marche **fenêtre au second plan**. Évite les clics et les frappes simulés : ils vont
  dans la fenêtre au premier plan, qui peut être celle de la personne. Ne tue pas l'appli installée si elle est ouverte.

## 8. Publier une version

`docs/RELEASING.md` et `scripts/release.ps1` :

```powershell
.\scripts\release.ps1 -Version 1.6.0            # tests, compilation propre, vpk, envoi sur GitHub
.\scripts\release.ps1 -Version 1.6.0 -NoUpload  # fabrique seulement
```

**Publier envoie la version à tous les amis** : demande l'accord du propriétaire avant. Le numéro doit être nouveau. Les données des
gens (connexion, réglages, téléchargements) sont dans `%LOCALAPPDATA%\AtheiyaPlayer`, séparées de l'appli : une mise à jour n'y touche pas.

## 9. Règles à ne pas enfreindre

- Ne tape **jamais** de clé d'API, de mot de passe ou de jeton dans un champ à la place de la personne, même si elle le demande :
  c'est à elle de le faire.
- N'écris aucun secret (clé Seerr, jeton Jellyfin, adresse e-mail) dans le dépôt, dans un message ou dans une capture.
- N'agis sur le serveur (Seerr, authentik, Jellyfin) qu'après sauvegarde, et dis exactement ce que tu changes.
- Si tu n'es pas sûr d'une fonction de Seerr, lis la documentation de la version installée avant de proposer une marche à suivre.

## 10. Après les Demandes (pas demandé pour l'instant)

Mini-lecteur (image dans l'image), police Inter embarquée, choix d'une licence pour le code, relecture indépendante des dernières
animations. Les téléchargements hors ligne sont faits ; il manque seulement le téléchargement d'une saison complète et la conservation
des sous-titres externes.

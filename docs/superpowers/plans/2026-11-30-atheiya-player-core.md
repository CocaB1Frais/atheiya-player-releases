# Atheiya Player, noyau : connexion, parcourir, lecture. Plan de construction

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Une app WinUI 3 où Willy se connecte à son Jellyfin d'un clic avec Atheiya Auth, parcourt sa bibliothèque et lance un film en Direct Play, de façon fluide.

**Architecture:** Deux projets. `Core` (bibliothèque .NET sans interface : client Jellyfin, session, connexion) testée en TDD avec un faux serveur HTTP. `App` (WinUI 3 non empaquetée) : pages, cache d'images, lecteur. Deux tests jetables en tête (connexion SSO et lecture 4K) décident de la voie de connexion et du moteur vidéo avant d'écrire l'interface.

**Tech Stack:** .NET (SDK 10 installé), WinUI 3 / Windows App SDK, WebView2, LibVLCSharp (libmpv en bascule), xUnit, Windows Credential Locker.

**Spec:** `docs/2026-11-30-atheiya-player-design.md`. Maquettes : https://claude.ai/artifact/MpkdjiHYjgEpLnBFTyRxNs (écrans Connexion, Page Atheiya, Connexion échouée, Accueil, Fiche film, Lecteur).

**Plans suivants (hors de celui-ci) :** 2 mini-lecteur et téléchargements, 3 Seerr, 4 Plex, 5 installeur et mises à jour.

## Global Constraints

- Windows 11 en priorité, Windows 10 22H2 en best effort.
- WinUI 3 / C#. Pas d'Electron, pas de WebView pour l'interface (WebView2 seulement pour la page de connexion Atheiya).
- Application non empaquetée MSIX.
- Serveur : `https://jellyfin.atheiya.com` (Jellyfin 12.2.0), adresse en réglage, pas d'écran de saisie. Un seul serveur.
- Connexion : bouton unique « Se connecter avec Atheiya Auth ». Connexion classique (nom d'utilisateur et mot de passe) affichée seulement après un échec. Code Quick Connect en lien après un échec. L'app garde la session, jamais le mot de passe. Jeton dans le Credential Locker.
- Interface en français, textes isolés dans `Strings/fr-FR/Resources.resw`.
- Charte : police Inter, boutons blancs en pilule, coins de 22 px, fond « minuit » dégradé de `#0e1226` vers `#07080f` avec lueurs indigo et violet, accent blanc. Verre dépoli : Mica et Acrylic.
- Performance : fenêtre utilisable en moins de 2 s à froid, rangées d'affiches à 60 images par seconde, moins de 400 Mo sur l'accueil, miniatures à la taille affichée avec cache disque.
- Lecture 4K HEVC HDR en Direct Play avec décodage matériel. HDR10 tel quel si l'écran est HDR, sinon conversion vers SDR. Pas de Dolby Vision, pas de passthrough TrueHD/Atmos, pas de mise en forme avancée ASS.
- Progression de lecture envoyée au serveur.

## Review Focus

- Jeton refusé (HTTP 401) en cours d'utilisation : retour à l'écran de connexion, sans plantage. Test dans la Task 4.
- Serveur injoignable au lancement : message clair et bouton Réessayer, pas d'écran vide. Test dans la Task 4.
- Fenêtre Atheiya fermée par l'utilisateur avant la fin : retour à l'écran de connexion sans message d'erreur. Test dans la Task 5.
- Film sans affiche ni image de fond : image de remplacement, pas de case vide ni d'exception. Test dans la Task 4.
- Flux qui ne démarre pas (fichier absent, codec refusé) : message et retour à la fiche, pas de lecteur noir figé. Test dans la Task 9.

## Structure des fichiers

```
atheiya-player/
  AtheiyaPlayer.sln
  src/AtheiyaPlayer.Core/          JellyfinClient.cs, JellyfinSession.cs, Models.cs, SsoSession.cs, Playback.cs
  src/AtheiyaPlayer.App/           App.xaml, MainWindow, Pages/ (Login, Home, Detail, Player), Services/ (CredentialStore, ImageCache),
                                   Theme/ (Tokens.xaml), Strings/fr-FR/Resources.resw, Assets/Fonts/Inter.ttf
  tests/AtheiyaPlayer.Core.Tests/  JellyfinClientTests.cs, SsoSessionTests.cs, FakeServer.cs
  spikes/                          Spike.App (jetable, supprimé à la Task 3)
  docs/spikes/                     toolchain.md, login.md, player.md
```

---

### Task 1: Outils, solution et dépôt

**Files:**
- Create: `AtheiyaPlayer.sln`, `src/AtheiyaPlayer.Core/`, `src/AtheiyaPlayer.App/`, `tests/AtheiyaPlayer.Core.Tests/`, `.gitignore`, `docs/spikes/toolchain.md`

**Interfaces:**
- Produces: `AtheiyaPlayer.Core` (classlib) référencée par `App` et `Core.Tests`. Une commande `dotnet build AtheiyaPlayer.sln -c Release` qui réussit.

- [ ] **Step 1:** `git init` dans `atheiya-player`, ajouter un `.gitignore` .NET (`bin/`, `obj/`, `.vs/`).
- [ ] **Step 2:** Installer les modèles WinUI : `dotnet new install Microsoft.WindowsAppSDK.WinUI.CSharp.Templates`, puis créer `src/AtheiyaPlayer.App` avec `dotnet new winui`. Régler `WindowsPackageType=None` et `WindowsAppSDKSelfContained=true` dans le `.csproj`. Garder la version de .NET et de Windows App SDK qui compile, quelle qu'elle soit.
- [ ] **Step 3:** Créer `Core` (`dotnet new classlib`) et `Core.Tests` (`dotnet new xunit`), les ajouter à la solution, référencer `Core` depuis `App` et `Core.Tests`.
- [ ] **Step 4:** Vérifier : `dotnet build AtheiyaPlayer.sln -c Release` doit finir sans erreur, et `dotnet run --project src/AtheiyaPlayer.App` doit ouvrir une fenêtre vide. Si la compilation WinUI échoue sans Visual Studio, essayer avec les Build Tools installés (`MSBuild` de `C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools`).
- [ ] **Step 5:** Noter dans `docs/spikes/toolchain.md` les versions retenues (SDK, .NET, Windows App SDK) et la commande qui marche.
- [ ] **Step 6: Commit** `chore: solution WinUI 3, Core et tests`

---

### Task 2: Test jetable A, connexion Atheiya dans une fenêtre intégrée

But : savoir comment l'app récupère la session Jellyfin après la connexion SSO. Décide la voie principale de connexion.

**Files:**
- Create: `spikes/Spike.App/` (projet WinUI jetable), `docs/spikes/login.md`

**Interfaces:**
- Produces: `docs/spikes/login.md` avec la méthode retenue parmi (a) lecture de `localStorage["jellyfin_credentials"]` dans WebView2 après arrivée sur `/web/`, (b) autre moyen trouvé, et un exemple anonymisé du JSON obtenu (sans jeton réel). Consommé par la Task 4 (`SsoSession`) et la Task 5.

- [ ] **Step 1:** Spike avec une fenêtre contenant un `WebView2` ouvert sur `https://jellyfin.atheiya.com/sso/OID/start/atheiya`. Profil WebView2 dédié sous `%LOCALAPPDATA%\AtheiyaPlayer\webview`.
- [ ] **Step 2:** Willy s'identifie à la main. À l'arrivée sur une URL commençant par `https://jellyfin.atheiya.com/web/`, exécuter `ExecuteScriptAsync("localStorage.getItem('jellyfin_credentials')")` et afficher la structure (clés seulement, jamais le jeton).
- [ ] **Step 3:** Relancer le spike : si la session Atheiya est encore active, la fenêtre doit arriver seule à `/web/` sans saisie. Noter le résultat.
- [ ] **Step 4:** Vérifier que le jeton obtenu marche : `GET /Users/Me` avec l'en-tête `Authorization: MediaBrowser Token="…"` répond 200.
- [ ] **Step 5:** Si (a) échoue, essayer le code Quick Connect (`POST /QuickConnect/Initiate`, validation dans Jellyfin web, `POST /Users/AuthenticateWithQuickConnect`) et noter lequel devient la voie principale.
- [ ] **Step 6:** Écrire `docs/spikes/login.md`. **Arrêt : montrer le résultat à Willy avant la Task 3 si la voie principale change.**
- [ ] **Step 7: Commit** `docs: résultat du test de connexion Atheiya`

---

### Task 3: Test jetable B, lecture 4K HEVC et choix du moteur vidéo

**Files:**
- Modify: `spikes/Spike.App/`
- Create: `docs/spikes/player.md`
- Delete (à la fin) : `spikes/`

**Interfaces:**
- Produces: `docs/spikes/player.md` avec le moteur retenu (`LibVLCSharp` ou `libmpv`), l'état HDR de l'écran de Willy (Paramètres Windows, Affichage, HDR) et les mesures. Consommé par la Task 9.

- [ ] **Step 1:** Ajouter `LibVLCSharp.WinUI` et `VideoLAN.LibVLC.Windows` au spike. Afficher une `VideoView` plein écran et lui donner l'URL `https://jellyfin.atheiya.com/Videos/{id}/stream?static=true&MediaSourceId={id}&api_key={jeton}` d'un film 4K HEVC choisi par Willy.
- [ ] **Step 2:** Mesurer pendant 5 minutes : images perdues (stats LibVLC), charge GPU de décodage (Gestionnaire des tâches), image saccadée à l'œil, couleurs HDR si l'écran est HDR.
- [ ] **Step 3:** Poser un bouton par-dessus la vidéo dans le XAML pour confirmer que les contrôles se superposent sans fenêtre transparente.
- [ ] **Step 4:** Lire un film avec plusieurs pistes audio et sous-titres : changer de piste au runtime.
- [ ] **Step 5:** Écrire `docs/spikes/player.md`. Si LibVLCSharp convient : le garder. Sinon : décider avec Willy avant de continuer (libmpv change l'architecture de la Task 9).
- [ ] **Step 6:** Supprimer `spikes/` de la solution et du disque.
- [ ] **Step 7: Commit** `docs: résultat du test de lecture, moteur vidéo retenu`

---

### Task 4: Core, client Jellyfin et session (TDD)

**Files:**
- Create: `src/AtheiyaPlayer.Core/JellyfinSession.cs`, `JellyfinClient.cs`, `Models.cs`, `SsoSession.cs`
- Test: `tests/AtheiyaPlayer.Core.Tests/FakeServer.cs`, `JellyfinClientTests.cs`, `SsoSessionTests.cs`

**Interfaces:**
- Produces (consommés par les Tasks 5 à 9) :
  ```csharp
  public sealed record JellyfinSession(string ServerUrl, string UserId, string AccessToken, string DeviceId);
  public interface ITokenStore { JellyfinSession? Load(); void Save(JellyfinSession s); void Clear(); }
  public sealed record MediaItem(string Id, string Name, string? Year, string Kind, double? ResumePercent);
  public sealed record ItemDetail(string Id, string Name, string? Overview, string? Year, int? RuntimeMinutes,
      bool DirectPlayable, string? Video, IReadOnlyList<Track> Audio, IReadOnlyList<Track> Subtitles, string MediaSourceId);
  public sealed record Track(int Index, string Label, bool IsDefault);
  public sealed record QuickConnectTicket(string Code, string Secret);
  public enum ImageKind { Primary, Backdrop }
  public sealed class SessionExpiredException : Exception;
  public sealed class ServerUnreachableException : Exception;

  public sealed class JellyfinClient(HttpClient http, string deviceId)
  {
      public JellyfinSession? Session { get; set; }
      public Task<string> GetServerNameAsync(CancellationToken ct);                       // GET /System/Info/Public
      public Task<JellyfinSession> LoginAsync(string user, string password, CancellationToken ct);  // POST /Users/AuthenticateByName
      public Task<QuickConnectTicket> StartQuickConnectAsync(CancellationToken ct);       // POST /QuickConnect/Initiate
      public Task<JellyfinSession?> PollQuickConnectAsync(QuickConnectTicket t, CancellationToken ct);
      public Task<IReadOnlyList<MediaItem>> GetResumeAsync(CancellationToken ct);
      public Task<IReadOnlyList<MediaItem>> GetLatestAsync(CancellationToken ct);
      public Task<ItemDetail> GetDetailAsync(string itemId, CancellationToken ct);
      public Uri? ImageUrl(string itemId, ImageKind kind, int maxHeight);                 // null si l'item n'a pas cette image
      public Uri DirectPlayUrl(string itemId, string mediaSourceId);
  }
  public static class SsoSession { public static JellyfinSession? TryParse(string credentialsJson, string serverUrl, string deviceId); }
  ```
  Les chemins exacts d'API se vérifient dans `https://jellyfin.atheiya.com/api-docs/openapi.json` avant d'écrire chaque appel (le serveur est en 12.2.0).

- [ ] **Step 1: Tests qui échouent.** Dans `FakeServer.cs`, un `HttpMessageHandler` qui répond selon des routes déclarées. Dans `JellyfinClientTests.cs` :
  - `LoginAsync_stores_user_and_token` : réponse `{ "User": {"Id":"u1"}, "AccessToken":"t1" }` donne `Session == new JellyfinSession(url,"u1","t1",deviceId)`.
  - `Request_sends_token_in_authorization_header` : un appel après connexion porte `Authorization: MediaBrowser … Token="t1"`.
  - `Http401_throws_SessionExpiredException` (pour Review Focus 1).
  - `ConnectionRefused_throws_ServerUnreachableException` (pour Review Focus 2).
  - `ImageUrl_returns_null_when_item_has_no_image` (pour Review Focus 4) et `ImageUrl_includes_maxHeight_when_present`.
  - `GetDetailAsync_marks_directplayable_and_lists_tracks` : un item avec deux pistes audio et une piste de sous-titres donne `Audio.Count == 2`, `Subtitles.Count == 1`.
  - `PollQuickConnectAsync_returns_null_until_authenticated`.
  Dans `SsoSessionTests.cs` : `TryParse_returns_session_for_valid_credentials_json` et `TryParse_returns_null_for_empty_or_malformed_json`, avec un exemple du format relevé à la Task 2.
- [ ] **Step 2:** `dotnet test tests/AtheiyaPlayer.Core.Tests` : tout doit échouer (types absents).
- [ ] **Step 3:** Implémenter `Core` pour faire passer les tests. `HttpRequestException` de connexion devient `ServerUnreachableException`, un 401 devient `SessionExpiredException`. `deviceId` est un GUID fixe par installation, fourni par l'appelant.
- [ ] **Step 4:** `dotnet test tests/AtheiyaPlayer.Core.Tests` : tout doit passer.
- [ ] **Step 5: Commit** `feat(core): client Jellyfin, session et connexion`

---

### Task 5: Connexion, écrans Vitrine et échec

**Files:**
- Create: `src/AtheiyaPlayer.App/Pages/LoginPage.xaml(.cs)`, `Services/CredentialStore.cs` (implémente `ITokenStore` avec `Windows.Security.Credentials.PasswordVault`), `Services/AuthService.cs`, `Theme/Tokens.xaml`, `Strings/fr-FR/Resources.resw`, `Assets/Fonts/Inter.ttf`
- Test: `tests/AtheiyaPlayer.Core.Tests/SsoSessionTests.cs` (cas annulation)

**Interfaces:**
- Consumes: `JellyfinClient`, `ITokenStore`, `SsoSession.TryParse` (Task 4), méthode retenue à la Task 2.
- Produces:
  ```csharp
  public enum SignInOutcome { Success, Cancelled, Failed }
  public sealed class AuthService(JellyfinClient client, ITokenStore store)
  {
      public Task<SignInOutcome> SignInWithAtheiyaAsync(Func<Task<string?>> openSsoWindow, CancellationToken ct); // le délégué renvoie le JSON de credentials, ou null si fermé
      public Task<SignInOutcome> SignInWithPasswordAsync(string user, string password, CancellationToken ct);
      public Task<JellyfinSession?> RestoreAsync(CancellationToken ct);   // charge la session, vérifie son jeton
      public void SignOut();
  }
  ```

- [ ] **Step 1: Test qui échoue** (projet `Core.Tests`, `AuthService` placé dans `Core` pour être testable, seule `CredentialStore` reste dans `App`) : `SignInWithAtheiya_returns_Cancelled_when_window_closed_without_credentials` (délégué renvoie `null`, résultat `Cancelled`, aucun appel à `store.Save`). Autres cas : `Failed_when_json_unparseable`, `Success_saves_session`, `Restore_returns_null_when_stored_token_is_rejected_401`.
- [ ] **Step 2:** Lancer les tests : ils échouent. Déplacer `AuthService` dans `Core`, l'implémenter, relancer : ils passent.
- [ ] **Step 3:** Écrire `Tokens.xaml` (couleurs, rayon 22, police Inter) et `LoginPage` selon la maquette « Vitrine » : mosaïque d'affiches floues derrière une carte en verre (Acrylic), grande icône, un bouton blanc en pilule « Se connecter avec Atheiya Auth ». Aucun lien « autrement » au départ.
- [ ] **Step 4:** Le bouton ouvre une fenêtre WebView2 (profil dédié, méthode de la Task 2) et appelle `SignInWithAtheiyaAsync`. `Cancelled` ramène à l'écran de départ sans message. `Failed` affiche la vue d'échec de la maquette : message clair, champs nom d'utilisateur et mot de passe, bouton « Se connecter » (`SignInWithPasswordAsync`), bouton « Réessayer avec Atheiya Auth », lien « Utiliser un code » (Quick Connect).
- [ ] **Step 5:** Vérifier à la main avec Willy : connexion réussie, session conservée après redémarrage, fermeture de la fenêtre Atheiya sans erreur, connexion classique après un échec provoqué (réseau coupé).
- [ ] **Step 6: Commit** `feat(app): écran de connexion Atheiya et connexion classique de secours`

---

### Task 6: Coque de l'app, navigation et cache d'images

**Files:**
- Create: `src/AtheiyaPlayer.App/MainWindow.xaml(.cs)`, `Services/ImageCache.cs`, `Services/Navigation.cs`
- Test: `tests/AtheiyaPlayer.Core.Tests/ImageCacheTests.cs` (le cache est dans `Core`)

**Interfaces:**
- Produces:
  ```csharp
  public sealed class ImageCache(HttpClient http, string directory)
  {
      public Task<string?> GetPathAsync(Uri url, CancellationToken ct);   // renvoie le chemin du fichier en cache, le télécharge si absent, null si l'URL est null ou le téléchargement échoue
  }
  ```

- [ ] **Step 1: Test qui échoue** : `GetPathAsync_downloads_once_then_reads_from_disk` (deux appels, un seul téléchargement), `GetPathAsync_returns_null_on_http_error`.
- [ ] **Step 2:** Lancer, voir échouer, implémenter (nom de fichier = hash de l'URL), relancer, voir passer.
- [ ] **Step 3:** `MainWindow` avec fond Mica, barre du haut en pilule (Accueil, Films, Séries, Demandes, Téléchargements, avatar). Navigation vers `HomePage`, `DetailPage`, `PlayerPage`. Au lancement : `RestoreAsync`, sinon `LoginPage`. Sur `SessionExpiredException` n'importe où : `SignOut` et retour à la connexion (Review Focus 1). Sur `ServerUnreachableException` au lancement : message et bouton « Réessayer » (Review Focus 2).
- [ ] **Step 4:** Mesurer le démarrage à froid avec `Stopwatch` du début de `Main` jusqu'au premier affichage. Noter la valeur dans `docs/spikes/toolchain.md`. Cible : moins de 2 s.
- [ ] **Step 5: Commit** `feat(app): coque, navigation et cache d'images`

---

### Task 7: Accueil

**Files:**
- Create: `src/AtheiyaPlayer.App/Pages/HomePage.xaml(.cs)`

**Interfaces:**
- Consumes: `JellyfinClient.GetResumeAsync`, `GetLatestAsync`, `ImageUrl`, `ImageCache.GetPathAsync`.

- [ ] **Step 1:** Héros plein écran (premier élément de `GetLatestAsync`, image `Backdrop`, repli sur un dégradé si `ImageUrl` est `null`), rangée « Reprendre la lecture » (cartes 300 x 170 avec barre de progression), rangée « Ajoutés récemment » (affiches 176 x 264). Les rangées sont des `ItemsRepeater` dans un `ScrollViewer` pour la virtualisation.
- [ ] **Step 2:** Les images se chargent via `ImageCache` à la taille affichée (`maxHeight` pris de la taille de la carte), jamais en pleine résolution. Un item sans image affiche un dégradé de remplacement avec son titre (Review Focus 4).
- [ ] **Step 3:** Vérifier à la main : défilement horizontal et vertical fluide. Mesurer les images par seconde avec l'outil de performance de Windows (WPR) ou `Stopwatch` sur le rendu, cible 60. Mesurer la mémoire du processus sur l'accueil, cible sous 400 Mo.
- [ ] **Step 4: Commit** `feat(app): accueil avec héros et rangées`

---

### Task 8: Fiche film

**Files:**
- Create: `src/AtheiyaPlayer.App/Pages/DetailPage.xaml(.cs)`

**Interfaces:**
- Consumes: `JellyfinClient.GetDetailAsync` (`ItemDetail`, `Track`).
- Produces: navigation vers `PlayerPage` avec `PlayerArgs(string ItemId, string MediaSourceId, int? AudioIndex, int? SubtitleIndex, double ResumePercent)`.

- [ ] **Step 1:** Mise en page de la maquette : affiche, titre, année, durée, badge « Direct Play » (visible seulement si `DirectPlayable`), boutons Lecture, Télécharger (désactivé, plan 2), Ma liste (désactivé). Choix de l'audio et des sous-titres parmi `Audio` et `Subtitles`, valeurs par défaut = pistes marquées `IsDefault`.
- [ ] **Step 2:** Si le détail ne se charge pas, afficher le message d'erreur et un bouton de retour.
- [ ] **Step 3:** Vérifier à la main avec un film sans sous-titres (liste vide, option « Aucun ») et un film à plusieurs pistes audio.
- [ ] **Step 4: Commit** `feat(app): fiche film`

---

### Task 9: Lecteur

**Files:**
- Create: `src/AtheiyaPlayer.App/Pages/PlayerPage.xaml(.cs)`, `src/AtheiyaPlayer.Core/Playback.cs`
- Test: `tests/AtheiyaPlayer.Core.Tests/PlaybackReporterTests.cs`

**Interfaces:**
- Consumes: `PlayerArgs` (Task 8), `JellyfinClient.DirectPlayUrl`, moteur retenu à la Task 3.
- Produces:
  ```csharp
  public sealed class PlaybackReporter(JellyfinClient client, string itemId, string mediaSourceId)
  {
      public Task StartAsync(long positionTicks, CancellationToken ct);       // POST /Sessions/Playing
      public Task ProgressAsync(long positionTicks, bool paused, CancellationToken ct); // POST /Sessions/Playing/Progress
      public Task StopAsync(long positionTicks, CancellationToken ct);        // POST /Sessions/Playing/Stopped
  }
  ```

- [ ] **Step 1: Tests qui échouent** dans `PlaybackReporterTests.cs` : `StartAsync_posts_item_and_position`, `ProgressAsync_includes_paused_flag`, `StopAsync_posts_final_position`, `Reporter_swallows_network_errors` (une panne réseau pendant la lecture n'interrompt pas le film).
- [ ] **Step 2:** Lancer, voir échouer, implémenter dans `Core`, relancer, voir passer.
- [ ] **Step 3:** `PlayerPage` : vidéo plein écran, contrôles de la maquette (barre en bas, −10 s / pause / +10 s, volume, sous-titres, audio, plein écran) superposés. Reprise à `ResumePercent`. `ProgressAsync` toutes les 10 s et à chaque pause. `StopAsync` à la sortie.
- [ ] **Step 4:** Si le flux ne démarre pas (événement d'erreur du lecteur ou aucune image après 10 s) : message « Lecture impossible » et retour automatique à la fiche (Review Focus 5). Test à la main avec une URL volontairement invalide.
- [ ] **Step 5:** Vérifier à la main : 4K HEVC en Direct Play sans image perdue visible, changement de piste audio et de sous-titres, reprise après fermeture et réouverture, progression visible dans Jellyfin web.
- [ ] **Step 6: Commit** `feat(app): lecteur Direct Play avec reprise et progression`

---

### Task 10: Passe de performance et critères d'acceptation

**Files:**
- Modify: selon les mesures. Create: `docs/spikes/perf.md`

- [ ] **Step 1:** Mesurer et noter dans `docs/spikes/perf.md` : démarrage à froid (cible moins de 2 s), images par seconde du défilement de l'accueil (cible 60), mémoire sur l'accueil (cible moins de 400 Mo), lecture 4K HEVC HDR sans image perdue visible.
- [ ] **Step 2:** Pour chaque cible manquée, trouver la cause avec un profil (WPR ou `dotnet-trace`) avant de corriger, et corriger.
- [ ] **Step 3:** Revoir avec Willy, sur son PC : un clic de connexion, parcours, lecture. Lister ce qui gêne.
- [ ] **Step 4: Commit** `perf: mesures et corrections du noyau`

---

## Auto-relecture

- **Couverture du design :** connexion (Tasks 2, 4, 5), moteur vidéo (3, 9), accueil/fiche/lecteur (7, 8, 9), progression et reprise (9), performance (6, 7, 10), charte (5). Hors plan, par choix : mini-lecteur, téléchargements, Seerr, Plex, installeur (plans suivants).
- **Types :** `JellyfinSession`, `ITokenStore`, `AuthService`, `PlayerArgs`, `PlaybackReporter` portent les mêmes noms partout. `AuthService` et `ImageCache` sont dans `Core` pour être testables.
- **Risque connu :** la Task 2 peut changer la voie de connexion principale, et la Task 3 le moteur vidéo. Les Tasks 5 et 9 sont écrites pour la voie la plus probable et se corrigent après ces deux résultats.

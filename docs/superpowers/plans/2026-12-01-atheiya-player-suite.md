# Atheiya Player, suite (plan 3)

**Goal:** library tiles with a random picture, a "Au hasard" button, a one-click update (Velopack), notices for sharing. Seerr requests are a separate step that waits for the server side to be enabled.

**Decisions validated by Willy (mockups 2026-12-01):** tiles = A (backdrop of a random title of the library, redrawn each time the menu opens, gradient while loading or when none); "Au hasard" button in each library respecting "Non vus"; update = integrated Velopack (Setup.exe once, in-app "Mettre à jour", login and settings kept); Seerr = through Jellyfin Enhanced (needs enabling on the server); GitHub repo private. Branch renamed build/core -> main.

## Global Constraints
- Core stays UI-free with tests first (RED then GREEN); App work is verified by hand on the real server (UI Automation + screenshots).
- Nothing is pushed or published to GitHub without Willy's explicit go; no repository is created by me.
- Texts in `Strings.cs` (class `Fr`), French.

## Review Focus
- Une bibliothèque sans aucun titre ou sans image de fond : la tuile garde son dégradé et son nom, pas de case vide ni d'exception.
- « Au hasard » dans une bibliothèque vide, ou avec « Non vus » quand tout est vu : message « Aucun titre », pas de page blanche.
- Menu Bibliothèques ouvert puis fermé vite : les images en cours de chargement sont annulées, pas de plantage.
- Vérification de mise à jour sans réseau ou sans publication : aucun message d'erreur, la pastille n'apparaît pas.
- Mise à jour installée : la connexion Atheiya et les réglages sont toujours là après le redémarrage.

---

### Task 1: Core, tirage au sort
**Files:** `src/AtheiyaPlayer.Core/JellyfinClient.cs`, `tests/AtheiyaPlayer.Core.Tests/LibraryTests.cs`.
- [ ] **Step 1 (RED):** test `GetRandomAsync_asks_for_one_random_item_of_the_library` (query has sortBy=Random, limit=1, parentId, includeItemTypes; `onlyUnplayed` adds filters=IsUnplayed; empty result returns null) and `GetRandomAsync_without_a_library_searches_everywhere`. Run, expect FAIL (method missing).
- [ ] **Step 2 (GREEN):** `GetRandomAsync(Library library, bool onlyUnplayed, CancellationToken)` on top of `GetItemsAsync`; for the Favoris pseudo-library use favorites only. Run all tests.
- [ ] **Step 3: Commit** `feat(core): titre au hasard`.

### Task 2: Tuiles avec image au hasard
**Files:** `src/AtheiyaPlayer.App/Controls/LibrariesPanel.xaml(.cs)`, `ViewModels/LibraryTileVm.cs`.
- [ ] **Step 1:** each tile asks `GetRandomAsync` once when the panel opens, loads its backdrop (`ImageUrl(id, Backdrop, 640)` through `ImageCache`) and shows it under the gradient with a dark fade and the name on top; cancel on close.
- [ ] **Step 2:** verify on the real server: 7 tiles get a picture, differ between two openings, a failure leaves the gradient. Commit `feat(app): tuiles des bibliothèques avec image au hasard`.

### Task 3: Bouton « Au hasard »
**Files:** `Pages/LibraryPage.xaml(.cs)`, `Strings.cs`.
- [ ] **Step 1:** pill button next to the title; click opens the item through `Navigation.OpenItem`; with "Non vus" active only unplayed titles; empty result shows « Aucun titre » (Review Focus 2).
- [ ] **Step 2:** verify on Films, then with "Non vus". Commit `feat(app): bouton Au hasard`.

### Task 4: Version, Velopack, bouton Mettre à jour
**Files:** `AtheiyaPlayer.App.csproj` (Version, Velopack package), `Program.cs` (custom entry point calling `VelopackApp.Build().Run()` first), `Services/Updater.cs`, `ShellPage` account menu, `Strings.cs`, `docs/RELEASING.md`.
- [ ] **Step 1:** version 1.0.0 in the project; custom `Main` (DISABLE_XAML_GENERATED_MAIN) with Velopack first.
- [ ] **Step 2:** `Updater` checks the feed (address in one constant, empty = disabled) at launch and from the menu; no network or no release = silent (Review Focus 4). Account menu shows « Version x » and, when newer exists, a "Mettre à jour vers y" item that downloads with progress then restarts.
- [ ] **Step 3:** `docs/RELEASING.md`: the commands to build, pack and publish a version.
- [ ] **Step 4: Commit** `feat(app): mise à jour intégrée (Velopack)`.

### Task 5: Essai d'installation et de mise à jour en local
- [ ] **Step 1:** pack 1.0.0 and 1.0.1 into a local folder; run Setup.exe 1.0.0 (installs under %LOCALAPPDATA%), sign in, check the menu offers 1.0.1 from the local feed, update, check the login is still there (Review Focus 5); uninstall afterwards and say so.
- [ ] **Step 2: Commit** the fixes found.

### Task 6: Crédits, Seerr, relecture finale
- [ ] **Step 1:** `THIRD-PARTY-NOTICES.md` (LibVLC LGPL, LibVLCSharp, Windows App SDK, Velopack), About line in the menu. No LICENSE file until Willy picks one.
- [ ] **Step 2:** re-read `/JellyfinEnhanced/jellyseerr/status`; if still inactive, record "Seerr waits for the server side" and stop there.
- [ ] **Step 3:** whole-branch review by a fresh reviewer (Review Focus of the three plans verbatim), one fix pass, rulings and deferred minors to Willy.

# Atheiya Player, idées rapides (plan 4)

**Goal:** the three quick ideas Willy chose: a "Prochains épisodes" row on the home page, default audio and subtitle languages, and a home page that refreshes when he comes back to the window. (Mini-lecteur, hors ligne and Seerr are separate plans.)

## Global Constraints
- Core stays UI-free, tests first (RED then GREEN); App work verified by hand on the real server.
- Nothing is published without Willy's go (a release goes to his public releases repo only when he asks or already approved it for this plan's result).
- Texts in `Strings.cs`, French.

## Review Focus
- Aucune série en cours : la rangée « Prochains épisodes » n'apparaît pas (pas de rangée vide ni d'erreur).
- Épisode sans image ou série sans nom : la carte garde un dégradé et un titre.
- Langue préférée absente du fichier : on retombe sur la piste par défaut du serveur, jamais sur « aucune piste » ni sur une erreur.
- Sous-titres réglés sur « Aucun » : le film démarre sans sous-titres même si le serveur en marque un par défaut.
- Retour sur la fenêtre pendant que l'accueil charge déjà : un seul chargement à la fois, pas de rangées en double.

### Task 1: Core, prochains épisodes
**Files:** `JellyfinClient.cs`, `Models.cs` (none), `tests/.../SeriesTests.cs`.
- [ ] RED: tests `GetNextUpAsync_all_series_returns_cards_named_after_the_series` (query `/Shows/NextUp` with userId and limit, no seriesId; item Name = series name, Year = "S2 · É4", Kind Episode) and `..._returns_empty_when_nothing_is_in_progress`. Watch fail.
- [ ] GREEN: `GetNextUpAsync(int limit, CancellationToken)` returning `IReadOnlyList<MediaItem>`. Commit.

### Task 2: Core, langues préférées
**Files:** `Models.cs` (Track gets `Code`, ItemDetail picks), `JellyfinClient.cs` (ReadTrack), `tests/.../DetailInfoTests.cs`.
- [ ] RED: tests for `Track.Code` read from `Language`, `ItemDetail.AudioIndexFor(code)` (matching track, falls back to default when absent or code null), `SubtitleIndexFor(pref)` (code = match, "none" = null, null = server default, absent language falls back to default). Watch fail.
- [ ] GREEN, commit.

### Task 3: App, accueil (prochains épisodes + actualisation)
**Files:** `Pages/HomePage.xaml(.cs)`, `Strings.cs`.
- [ ] Row "Prochains épisodes" after "Reprendre la lecture" (hidden when empty); refresh the home page when the window is activated more than 60 s after the last load, one load at a time.
- [ ] Verify on the real server. Commit.

### Task 4: App, réglage des langues
**Files:** `Services/Preferences.cs`, `ShellPage`, `Pages/DetailPage.xaml.cs`, `Pages/SeriesPage.xaml.cs`, `Strings.cs`.
- [ ] Account menu: "Langue audio" (Automatique, Français, English, Japonais) and "Sous-titres" (Automatique, Aucun, Français, English); saved in the data folder; used wherever a default track is chosen.
- [ ] Verify on a film with several tracks. Commit.

### Task 5: Relecture finale
- [ ] Fresh reviewer, Review Focus above, one fix pass, then a release if Willy wants it.

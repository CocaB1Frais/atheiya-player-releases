# Atheiya Player, parcourir : bibliothèques, fiche complète, séries, qualité. Plan de construction

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (the user chose native execution). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Parcourir toutes les bibliothèques du Jellyfin de Willy, ouvrir une fiche film complète ou une série avec ses épisodes, changer la qualité pendant la lecture, avec favoris, vu/non vu et recherche.

**Architecture:** Même découpage que le plan 1. `Core` reçoit les nouveaux appels du serveur, testés en TDD avec le faux serveur HTTP. `App` reçoit les pages. Les types existants gagnent des champs optionnels en fin de liste pour ne casser aucun appel.

**Tech Stack:** inchangée (.NET 10, WinUI 3, LibVLCSharp, xUnit).

**Spec:** `docs/2026-11-30-atheiya-player-design.md`, dont la section « Évolutions après les premiers essais ». Maquettes validées : https://claude.ai/artifact/JKzx7xtFVNMmAHbTtmYuSk (fiche A, navigation N3, page bibliothèque, accueil par bibliothèque, menu qualité, animation, série A).

**Reste du plan 1 absorbé ici :** la tâche 10 (passe de performance) et la relecture finale de toute la branche, faites à la fin de ce plan (tâche 13), une fois toutes les pages en place.

## Global Constraints

- Contraintes du plan 1 (Windows 11, WinUI 3 non empaquetée, interface en français dans `Strings.cs`, charte Atheiya, un seul serveur `https://jellyfin.atheiya.com`, Direct Play par défaut, progression envoyée au serveur) : toujours valables.
- Cibles de performance : démarrage utilisable en moins de 2 s, défilement des rangées et des grilles à 60 images par seconde, moins de 400 Mo sur l'accueil.
- Les bibliothèques viennent du serveur (`/UserViews`), jamais d'une liste codée en dur. Musique, livres, télévision en direct et photos ne sont pas affichés.
- Toute page ouverte par `Frame.Navigate` a son fichier XAML (une page sans XAML fait planter l'app).
- Tout JSON est lu avec `JsonDocument` et écrit avec `Utf8JsonWriter` (pas de sérialiseur par réflexion).
- Un `VideoView` se crée dans le code, jamais dans le XAML.
- Les animations de l'app sont activées par défaut et se coupent dans le menu du compte. Elles ne suivent pas « Afficher les animations » de Windows, désactivé sur le PC de Willy qui a demandé de la douceur.
- Un défaut visible sur une capture de Willy (cadre coupé, espace vide) est un défaut du plan : vérifier chaque page à plusieurs largeurs de fenêtre (900, 1280, 1920 px).

## Review Focus

- Bibliothèque vide : message « Aucun titre », pas de page blanche. Test dans la tâche 7.
- Pagination : faire défiler jusqu'au bout charge la page suivante une seule fois, sans doublons, et s'arrête au total annoncé par le serveur. Test dans les tâches 1 et 7.
- Conversion refusée ou impossible sur le serveur : message, retour automatique à « Original » à la même seconde, pas de lecteur figé. Test dans la tâche 11.
- Personne sans photo dans la distribution : pastille avec les initiales, pas de case vide. Test dans les tâches 2 et 9.
- Recherche avec une apostrophe ou une esperluette (« L'été & co ») : l'adresse est correctement échappée et la recherche aboutit. Test dans la tâche 1.

## Structure des fichiers (ajouts)

```
src/AtheiyaPlayer.Core/    Library.cs (Library, ItemQuery, ItemPage), Series.cs (Season, Episode), Quality.cs (StreamQuality), JellyfinClient.cs (modifié)
src/AtheiyaPlayer.App/     Pages/ LibraryPage, SeriesPage, SearchPage, DetailPage (refonte), HomePage (rangées par bibliothèque), PlayerPage (réglages)
                           Controls/ LibrariesPanel (tuiles), Services/ Animations.cs, Navigation.cs (modifié)
tests/AtheiyaPlayer.Core.Tests/  LibraryTests.cs, DetailInfoTests.cs, SeriesTests.cs, QualityTests.cs
```

---

### Task 1: Core, bibliothèques, liste d'items, genres, recherche (TDD)

**Files:** Create `src/AtheiyaPlayer.Core/Library.cs`. Modify `JellyfinClient.cs`, `Models.cs`. Test `tests/AtheiyaPlayer.Core.Tests/LibraryTests.cs`.

**Interfaces:**
- Produces:
  ```csharp
  public sealed record Library(string Id, string Name, string Kind);   // Kind = CollectionType: "movies", "tvshows", "music", ... or ""
  public sealed record ItemQuery(string? ParentId = null, string? SearchTerm = null, string SortBy = "SortName", bool Descending = false,
      bool OnlyUnplayed = false, bool OnlyFavorites = false, string? Genre = null, string? NameStartsWith = null,
      IReadOnlyList<string>? Types = null, int StartIndex = 0, int Limit = 60);
  public sealed record ItemPage(IReadOnlyList<MediaItem> Items, int Total);
  // MediaItem gains trailing optional fields: bool Played = false, bool IsFavorite = false
  // JellyfinClient:
  Task<IReadOnlyList<Library>> GetLibrariesAsync(CancellationToken ct);            // GET /UserViews?userId=
  Task<ItemPage> GetItemsAsync(ItemQuery q, CancellationToken ct);                 // GET /Items?userId=&recursive=true&enableTotalRecordCount=true&...
  Task<IReadOnlyList<string>> GetGenresAsync(string? parentId, CancellationToken ct); // GET /Genres?userId=&parentId=
  Task<IReadOnlyList<MediaItem>> GetLatestAsync(string? parentId, CancellationToken ct); // existing GetLatestAsync(ct) calls it with null
  ```
  Query parameters (names checked in the server's `openapi.json`): `parentId`, `searchTerm`, `sortBy`, `sortOrder` (`Ascending`/`Descending`), `filters` (`IsUnplayed`, `IsFavorite`, comma separated), `genres`, `nameStartsWith`, `includeItemTypes`, `startIndex`, `limit`. Response `{Items, TotalRecordCount}`.

- [ ] **Step 1: Failing tests** (`LibraryTests.cs`, with `FakeServer`): `GetLibrariesAsync_reads_id_name_and_collection_type` (two views, `CollectionType` "movies" and "tvshows"; a view without `CollectionType` gets Kind ""), `GetItemsAsync_sends_paging_sort_and_filters` (query `StartIndex=60, Limit=60, SortBy="DateCreated", Descending=true, OnlyUnplayed=true, OnlyFavorites=true, Genre="Drame", NameStartsWith="A", ParentId="p1"` gives a request whose query string contains `startIndex=60`, `limit=60`, `sortBy=DateCreated`, `sortOrder=Descending`, `filters=IsUnplayed,IsFavorite` (either order escaped consistently), `genres=Drame`, `nameStartsWith=A`, `parentId=p1`), `GetItemsAsync_returns_total_from_TotalRecordCount` (page of 2 items, total 130), `GetItemsAsync_escapes_the_search_term` (`SearchTerm="L'été & co"` yields `searchTerm=L%27%C3%A9t%C3%A9%20%26%20co` in the raw query), `GetItemsAsync_reads_played_and_favorite_flags` (`UserData.Played`, `UserData.IsFavorite`), `GetGenresAsync_returns_names`, `GetLatestAsync_with_parent_sends_parentId`.
- [ ] **Step 2:** `dotnet test tests/AtheiyaPlayer.Core.Tests` fails (types missing). Expected: compilation errors.
- [ ] **Step 3:** Implement the records and the four methods. Reuse `ReadItem`; extend it to read `UserData.Played` and `UserData.IsFavorite`. Build the query string with a small list of `name=value` pairs joined by `&`, each value `Uri.EscapeDataString`.
- [ ] **Step 4:** Tests pass. Expected: all green (45 existing plus the new ones).
- [ ] **Step 5: Commit** `feat(core): bibliothèques, liste d'items paginée, genres, recherche`

---

### Task 2: Core, infos complètes d'un titre, similaires, favori et vu (TDD)

**Files:** Modify `Models.cs`, `JellyfinClient.cs`. Test `DetailInfoTests.cs`.

**Interfaces:**
- Produces:
  ```csharp
  public sealed record Person(string Id, string Name, string? Role, string Type, string? ImageTag);   // Type: "Actor", "Director", "Writer", ...
  public sealed record ExternalLink(string Name, string Url);
  // ItemDetail gains trailing optional fields, all default null/false:
  //   string? OriginalTitle, string? Tagline, double? CommunityRating, double? CriticRating, string? OfficialRating,
  //   IReadOnlyList<string>? Genres, IReadOnlyList<string>? Tags, IReadOnlyList<string>? Studios,
  //   IReadOnlyList<Person>? People, IReadOnlyList<ExternalLink>? Links, bool IsFavorite = false, bool Played = false,
  //   int? ChildCount   // seasons for a series
  Task<IReadOnlyList<MediaItem>> GetSimilarAsync(string itemId, CancellationToken ct);   // GET /Items/{id}/Similar?userId=&limit=12
  Task SetFavoriteAsync(string itemId, bool favorite, CancellationToken ct);             // POST or DELETE /UserFavoriteItems/{id}?userId=
  Task SetPlayedAsync(string itemId, bool played, CancellationToken ct);                 // POST or DELETE /UserPlayedItems/{id}?userId=
  Uri? PersonImageUrl(Person p, int maxHeight);                                          // null without ImageTag
  ```

- [ ] **Step 1: Failing tests:** `GetDetailAsync_reads_titles_ratings_and_lists` (JSON with `OriginalTitle:"The Pursuit of Happyness"`, `Taglines:["Pour son fils, un homme tentera l'impossible."]`, `CommunityRating:7.9`, `CriticRating:67`, `OfficialRating:"FR-TP"`, `Genres:["Drame"]`, `Tags:["biography","happiness"]`, `Studios:[{"Name":"Columbia Pictures"}]` gives the matching fields), `GetDetailAsync_reads_people_and_external_links` (two people, one with `PrimaryImageTag`, one without; `ExternalUrls:[{"Name":"IMDb","Url":"https://imdb.test/x"}]`), `PersonImageUrl_is_null_without_a_tag_and_sized_with_one` (Review Focus 4), `GetDetailAsync_reads_favorite_and_played`, `GetSimilarAsync_returns_items`, `SetFavoriteAsync_posts_to_add_and_deletes_to_remove` and the same for `SetPlayedAsync` (method and path `/UserFavoriteItems/i1`, `/UserPlayedItems/i1`, `userId` in the query), and `GetDetailAsync_tolerates_missing_optional_fields` (the existing minimal item still parses; new lists are null or empty, not an exception).
- [ ] **Step 2:** Run: compilation errors. **Step 3:** Implement. Read `Taglines[0]`, `People`, `ExternalUrls`, `Studios[].Name`. **Step 4:** Tests pass. 
- [ ] **Step 5: Commit** `feat(core): infos complètes, similaires, favori, vu`

---

### Task 3: Core, séries, saisons, épisodes, prochain épisode (TDD)

**Files:** Create `Series.cs`. Modify `JellyfinClient.cs`. Test `SeriesTests.cs`.

**Interfaces:**
- Produces:
  ```csharp
  public sealed record Season(string Id, string Name, int Number);
  public sealed record Episode(string Id, int Season, int Number, string Name, string? Overview, int? RuntimeMinutes, double? ResumePercent, bool Played);
  Task<IReadOnlyList<Season>> GetSeasonsAsync(string seriesId, CancellationToken ct);                       // GET /Shows/{id}/Seasons?userId=
  Task<IReadOnlyList<Episode>> GetEpisodesAsync(string seriesId, string seasonId, CancellationToken ct);    // GET /Shows/{id}/Episodes?userId=&seasonId=&fields=Overview
  Task<Episode?> GetNextUpAsync(string seriesId, CancellationToken ct);                                      // GET /Shows/NextUp?userId=&seriesId=&limit=1
  // Episode images: ImageUrl(episodeId, ImageKind.Primary, h) works once the episode was read through ReadItem.
  ```

- [ ] **Step 1: Failing tests:** `GetSeasonsAsync_reads_number_and_name` (a "Spéciaux" season has `IndexNumber` 0), `GetEpisodesAsync_reads_numbers_overview_runtime_progress_played` (`ParentIndexNumber`, `IndexNumber`, `Overview`, `RunTimeTicks` 25200000000 gives 42, `UserData.PlayedPercentage`, `UserData.Played`), `GetEpisodesAsync_returns_empty_for_a_season_without_episodes` (Review Focus: no exception), `GetNextUpAsync_returns_null_when_nothing_is_left` (`Items` empty), `GetNextUpAsync_returns_the_first_episode`.
- [ ] **Step 2-4:** Run (fail), implement, run (pass). **Step 5: Commit** `feat(core): saisons, épisodes, prochain épisode`

---

### Task 4: Core, qualités de lecture et adresse du flux (TDD)

**Files:** Create `Quality.cs`. Modify `JellyfinClient.cs`, `Playback.cs`. Test `QualityTests.cs`, `PlaybackReporterTests.cs`.

**Interfaces:**
- Produces:
  ```csharp
  public sealed record StreamQuality(string Key, string Label, int? MaxBitrate);   // MaxBitrate null = original file
  public static class StreamQualities {
      public static readonly StreamQuality Original = new("original", "Original", null);
      public static readonly StreamQuality P1080 = new("1080", "1080p", 8_000_000);
      public static readonly StreamQuality P720 = new("720", "720p", 4_000_000);
      public static readonly StreamQuality P480 = new("480", "480p", 1_500_000);
      public static IReadOnlyList<StreamQuality> All { get; }                       // Original, P1080, P720, P480
      public static StreamQuality Auto(bool directPlayable);                        // Original when directPlayable, else P1080
  }
  Uri StreamUrl(string itemId, string mediaSourceId, StreamQuality quality, int? audioStreamIndex, int? subtitleStreamIndex, long startTicks);
  // PlaybackReporter(client, itemId, mediaSourceId, string playMethod = "DirectPlay"); ReportPlaybackAsync gains string playMethod.
  ```
  `Original` returns the existing Direct Play address (`/Videos/{id}/stream?static=true&...`) and ignores the indexes (the player switches tracks itself). Any other quality returns the HLS address `/Videos/{id}/master.m3u8` with: `MediaSourceId`, `VideoCodec=h264`, `AudioCodec=aac`, `MaxStreamingBitrate`, `TranscodingMaxAudioChannels=2`, `SegmentContainer=ts`, `MinSegments=1`, `BreakOnNonKeyFrames=true`, `StartTimeTicks`, `AudioStreamIndex` when given, `SubtitleStreamIndex` and `SubtitleMethod=Encode` when a subtitle is given, and `api_key`. (`master.m3u8` answers 401 without a token on Willy's server, so the route exists; whether it can convert is checked in Task 11.)

- [ ] **Step 1: Failing tests:** `StreamUrl_original_is_the_direct_play_address` (contains `static=true`, `api_key=t1`), `StreamUrl_720p_is_an_hls_address_with_the_bitrate` (contains `/Videos/i1/master.m3u8`, `MaxStreamingBitrate=4000000`, `VideoCodec=h264`, `SegmentContainer=ts`), `StreamUrl_carries_position_and_tracks` (`StartTimeTicks=123`, `AudioStreamIndex=1`, `SubtitleStreamIndex=3`, `SubtitleMethod=Encode`), `StreamUrl_without_subtitles_has_no_subtitle_parameters`, `Auto_is_original_when_direct_playable_else_1080p`, `Reporter_sends_the_play_method` (`"PlayMethod":"Transcode"` in the Start body).
- [ ] **Step 2-4:** Run (fail), implement, run (pass). **Step 5: Commit** `feat(core): qualités de lecture et adresse du flux HLS`

---

### Task 5: App, navigation N3, panneau Bibliothèques, routage des titres

**Files:** Modify `ShellPage.xaml(.cs)`, `Services/Navigation.cs`, `Strings.cs`. Create `Controls/LibrariesPanel.xaml(.cs)`, `Pages/LibraryPage.xaml` (stub completed in task 7), `Pages/SeriesPage.xaml` (stub completed in task 10), `Pages/SearchPage.xaml` (stub completed in task 12).

**Interfaces:**
- Consumes: `GetLibrariesAsync`, `Library` (task 1).
- Produces: `Navigation.OpenItem(MediaItem item)` (opens `SeriesPage` for Kind "Series", `DetailPage` otherwise, parameter = item id); `Navigation.OpenLibrary(Library lib)` (parameter = the `Library`); `Navigation.OpenFavorites()` (parameter = `new Library("favorites", Fr.NavFavorites, "")` with `OnlyFavorites`); `Navigation.OpenSearch()`.

- [ ] **Step 1:** Pill: Accueil, Bibliothèques ▾, Demandes, Téléchargements. Right side: search button (loupe) then avatar. « Bibliothèques » opens a flyout with a 5-column grid of tiles (gradient from the library name hash, name at the bottom, ellipsis for long names, tooltip with the full name), one per library whose Kind is in `movies`, `tvshows`, `homevideos`, `mixed` or empty, plus a Favoris tile. The list is read once per session from the server.
- [ ] **Step 2:** Sections other than Accueil and Bibliothèques keep the « bientôt disponible » page (Demandes, Téléchargements: later plans). The pill highlights Bibliothèques while a library, series or detail page is open.
- [ ] **Step 3:** Verify (the saved session restores automatically): launch the app, screenshot at 1280 and 900 px; open the panel through UI Automation; check the tiles match the libraries the server returns (compare with `GetLibrariesAsync` names logged once in `%LOCALAPPDATA%\AtheiyaPlayer\libraries.txt`, then remove that log line). Expected: no clipped button, nothing hidden.
- [ ] **Step 4: Commit** `feat(app): navigation en pilule avec panneau Bibliothèques`

---

### Task 6: App, animation de réorganisation

**Files:** Create `Services/Animations.cs`. Test: manual and measured.

**Interfaces:**
- Produces: `static class Animations { public static void SmoothReflow(UIElement element); }` — gives the element an implicit Offset animation (about 350 ms, ease-out) when its position changes, and none when `new UISettings().AnimationsEnabled` is false.

- [ ] **Step 1:** Implement with Composition implicit animations (`ElementCompositionPreview.SetImplicitAnimation(element, "Offset", animation)`), applied to each grid item when it is prepared (`ItemsRepeater.ElementPrepared`).
- [ ] **Step 2:** Verified in task 7 on the library grid (resize the window by script: `AppWindow.Resize` from 1600 to 900 px and back, capture frames from `FrameMeter`). Expected: no frame over 50 ms and posters moving, not jumping.
- [ ] **Step 3: Commit** `feat(app): réorganisation animée avec respect de « réduire les animations »`

---

### Task 7: App, page bibliothèque

**Files:** Complete `Pages/LibraryPage.xaml(.cs)`. Modify `Strings.cs`.

**Interfaces:**
- Consumes: `GetItemsAsync`, `GetGenresAsync`, `ItemQuery`, `Animations.SmoothReflow`, `ImageCache`, `CardVm`.

- [ ] **Step 1:** Header (library name, count from `Total`), filter chips (Genre ▾ flyout from `GetGenresAsync`, Non vus, Favoris), « Trier : … ▾ » flyout (Ajoutés récemment: `DateCreated` descending; Titre: `SortName`; Année: `ProductionYear` descending; Note: `CommunityRating` descending), grid of 176 × 264 posters (`ItemsRepeater` with `UniformGridLayout`, minimum item width 176, spacing 18, stretching to the page width), A to Z index on the right (`#` for non-letters: `NameStartsWith` with the letter; `#` clears the filter).
- [ ] **Step 2:** Paging: load 60 items; when the last 12 items are about to be shown (`ElementPrepared` index), load the next page once (a flag prevents a second load), append, stop when `Items.Count >= Total` (Review Focus 2). Changing a filter, sort or letter resets the list and scrolls to the top.
- [ ] **Step 3:** A poster shows a watched check when `Played` and a heart when `IsFavorite`. A click calls `Navigation.OpenItem`. An empty result shows « Aucun titre » (Review Focus 1). Network errors use `Navigation.RunAsync`.
- [ ] **Step 4:** Verify on the real server with Anime: screenshots at 900, 1280, 1920 px, no clipped control; scroll to the bottom by UI Automation and count items against `Total`, no duplicates; resize script from task 6 for the animation; `perf.log` during scrolling (target: 60 fps, no frame over 33 ms except the first).
- [ ] **Step 5: Commit** `feat(app): page bibliothèque avec grille, filtres, tri, index A-Z et pagination`

---

### Task 8: App, accueil par bibliothèque

**Files:** Modify `Pages/HomePage.xaml(.cs)`.

- [ ] **Step 1:** After the existing hero and « Reprendre la lecture » row, one row per browsable library: « Derniers ajouts · {name} » from `GetLatestAsync(library.Id, ct)`, posters 176 × 264, a « Tout voir » link opening the library. A library with no items shows no row. Rows load in the background one after another so the first screen appears at once.
- [ ] **Step 2:** The hero uses the first item of the first library that has one, with the Atheiya backdrop.
- [ ] **Step 3:** Verify with the real server: screenshot, startup time (`startup-ms.txt`, target under 2 s), memory on the home page (target under 400 Mo), scrolling frame rate (`perf.log`).
- [ ] **Step 4: Commit** `feat(app): accueil avec une rangée par bibliothèque`

---

### Task 9: App, fiche film complète (maquette A)

**Files:** Rewrite `Pages/DetailPage.xaml(.cs)`. Modify `ViewModels/PlayerArgs.cs`, `Strings.cs`.

**Interfaces:**
- Consumes: `ItemDetail` (tasks 2), `GetSimilarAsync`, `SetFavoriteAsync`, `SetPlayedAsync`, `PersonImageUrl`, `StreamQualities`.
- Produces: `PlayerArgs(ItemDetail Detail, StreamQuality Quality, int? AudioStreamIndex, int? SubtitleStreamIndex, double ResumePercent)` (replaces the old record; indexes are Jellyfin stream indexes, null = default audio / no subtitles). Consumed by task 11.

- [ ] **Step 1:** Layout of the mockup, filling the full width: backdrop 420 px with fade; poster 270 × 405 on the left; to its right the title, original title in italics, tagline, a line with year, runtime, classification box, ★ community rating, press rating, « Se terminera à HH:mm » (now plus remaining runtime, from the resume point), and language badges from the audio tracks; badges Direct Play and video; buttons Lecture or Reprendre, Recommencer, Marquer vu (check, filled when played), Favori (heart, filled when favorite), plus; a 2 × 2 grid of selectors: Vidéo (read-only), Qualité (Auto, Original, 1080p, 720p, 480p), Audio, Sous-titres. Below: synopsis and tag chips on the left, Infos (réalisateur, scénariste, studios, genre, liens IMDb et TMDB opening the browser) on the right, then « Distribution et équipe » (round photos 84 px, name, role; initials when no photo), then « Titres similaires ».
- [ ] **Step 2:** Responsive: below 900 px wide the poster moves above the info and the grids go to one column (`AdaptiveTrigger`), with `Animations.SmoothReflow` on the blocks. No control is ever clipped: text wraps, selectors stretch.
- [ ] **Step 3:** Favori and Marquer vu call the server and update at once; on error they revert and show a message. Lecture or Reprendre opens the player with the selected quality, audio and subtitles.
- [ ] **Step 4:** Verify on the real film from Willy's capture (À la recherche du bonheur): compare every field with the Jellyfin web page, screenshots at 900, 1280, 1920 px, toggle favorite and played and check them in Jellyfin web, then revert them. Expected: same information as the web page, nothing clipped, no big empty area.
- [ ] **Step 5: Commit** `feat(app): fiche film complète`

---

### Task 10: App, page d'une série (maquette A)

**Files:** Complete `Pages/SeriesPage.xaml(.cs)`.

**Interfaces:** Consumes `GetDetailAsync`, `GetSeasonsAsync`, `GetEpisodesAsync`, `GetNextUpAsync`.

- [ ] **Step 1:** Hero as the mockup (title, years, seasons, rating, classification), button « Reprendre S{s} · É{e} » from `GetNextUpAsync` (« Lecture » on the first episode when nothing was started, hidden when nothing is left), mark watched and favorite buttons. Season chips (Saison 1, 2, …, Spéciaux for number 0). Episode list: 200 × 112 thumbnail with progress bar, « {n}. {name} », overview (two lines), runtime, check when played.
- [ ] **Step 2:** Choosing an episode opens its detail page (`DetailPage` works for an episode: it has a media source). A season with no episodes shows « Aucun épisode » (no exception).
- [ ] **Step 3:** Verify with a real series of the Anime or Séries TV library: seasons and episodes match Jellyfin web; screenshots at 900 and 1280 px.
- [ ] **Step 4: Commit** `feat(app): page d'une série avec saisons et épisodes`

---

### Task 11: App, réglages du lecteur : qualité, audio, sous-titres

**Files:** Modify `Pages/PlayerPage.xaml(.cs)`, `Strings.cs`.

**Interfaces:** Consumes `PlayerArgs` (task 9), `StreamUrl`, `StreamQualities`, `PlaybackReporter(…, playMethod)`.

- [ ] **Step 1: Risk check first (before the rest of the task).** Using the player with `StreamQualities.P720` on a real film, confirm the server converts and LibVLC plays the HLS stream, and note the delay before the first image. Expected: the film plays at 720p. If the server cannot convert (error, nothing after 15 s), stop and tell Willy: the quality menu then offers only « Original », and the rest of this task is reduced to audio and subtitles.
- [ ] **Step 2:** One settings button (gear) replaces the separate audio and subtitle buttons: a flyout with three sections, Qualité (check on the current one), Audio, Sous-titres (« Aucun » plus the tracks, labels from `ItemDetail.Audio` and `Subtitles`).
- [ ] **Step 3:** Original (Direct Play): audio and subtitle choices switch the LibVLC track of the same rank, as today. Any other quality, or a change of audio or subtitle while converting: stop the stream and start `StreamUrl(...)` again at the current position (`StartTimeTicks`), keep the volume, resume paused/playing state. The reporter is recreated with `playMethod` `"Transcode"` or `"DirectPlay"`.
- [ ] **Step 4:** Failure: if the new stream gives an error or no image within 10 s, show « Impossible de changer la qualité », go back to Original at the same position, and keep playing (Review Focus 3).
- [ ] **Step 5:** Verify: switch Original to 720p to 480p to Original during a film and check position continuity (within 3 s), audio switching in both modes, subtitle on and off, no crash, `crash.log` empty; check Jellyfin web's activity list shows the play method.
- [ ] **Step 6: Commit** `feat(app): réglages du lecteur avec qualité, audio et sous-titres`

---

### Task 12: App, recherche

**Files:** Complete `Pages/SearchPage.xaml(.cs)`.

**Interfaces:** Consumes `GetItemsAsync` with `SearchTerm`, `Types` = `["Movie", "Series"]`.

- [ ] **Step 1:** A search box (focused on open), results grid as in the library page, query sent 350 ms after the last key press and cancelled when the text changes. Empty text shows nothing; no result shows « Aucun résultat ».
- [ ] **Step 2:** Verify with « L'été » and « & » (Review Focus 5) and a title that exists. Expected: results appear, no exception.
- [ ] **Step 3: Commit** `feat(app): recherche`

---

### Task 13: Performance, acceptation, relecture finale

**Files:** `docs/spikes/perf.md` (create).

- [ ] **Step 1:** Measure on the real server and write in `docs/spikes/perf.md`: startup (`startup-ms.txt`), frame rate while scrolling the home page and a long library (`perf.log` with `ATHEIYA_PERF=1`), memory on the home page, 4K playback frame losses over 5 minutes. Targets: startup under 2 s, 60 fps, under 400 Mo, no lost frames.
- [ ] **Step 2:** For each missed target, profile before changing anything, then fix.
- [ ] **Step 3:** Walk through every screen at 900, 1280 and 1920 px and list anything clipped, empty or abrupt. Fix it.
- [ ] **Step 4:** Whole-branch review by a fresh reviewer on the most capable model (the Review Focus lines of the two plans verbatim), fix findings in one pass.
- [ ] **Step 5: Commit** `perf: mesures et corrections`

---

## Auto-relecture

- **Couverture :** chaque remarque de Willy a sa tâche : fiche remplie et cadres coupés (9), infos Atheiya (2, 9), qualité en lecture (4, 11), animation (6, 7, 9), sections vides et toutes les bibliothèques (1, 5, 7, 8), séries (3, 10), favoris, vu et recherche (2, 9, 12). Hors plan : musique, Demandes, Téléchargements, Seerr, Plex, installeur, police Inter à embarquer.
- **Types :** `MediaItem` et `ItemDetail` gagnent des champs optionnels en fin de liste (aucun appel existant à changer). `PlayerArgs` est remplacé en tâche 9 et consommé en tâche 11. `ItemQuery` et `ItemPage` (tâche 1) sont consommés par les tâches 7 et 12. `StreamQuality` (tâche 4) est consommé par les tâches 9 et 11.
- **Risque connu :** la conversion HLS n'est pas garantie sur le serveur de Willy. La tâche 11 la vérifie en premier et prévoit le repli.

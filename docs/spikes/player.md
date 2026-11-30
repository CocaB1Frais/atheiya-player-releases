# Test B : lecture 4K HEVC et choix du moteur vidéo (2026-11-30)

**Décision : LibVLCSharp pour la première version.** À revoir (libmpv) seulement si Willy trouve le rendu HDR décevant.

Versions : `LibVLCSharp.WinUI` 3.10.2, `VideoLAN.LibVLC.Windows` 3.0.24 (LibVLC 3), Windows App SDK 2.7.0.

## Mesures

Film choisi automatiquement par le test : un film de la bibliothèque, MKV, HEVC 3840 px, HDR10, 2 pistes audio, 7 pistes de
sous-titres. La bibliothèque scannée (300 films récents) contient 34 films 4K, tous en HEVC. Plages HDR : HDR10 13,
HDR10+ 1, Dolby Vision avec repli HDR10 12, Dolby Vision avec repli HDR10+ 7, SDR 1.

- Lecture en Direct Play (`/Videos/{id}/stream?static=true`), 300 secondes continues : **0 image perdue**, 7178 images
  affichées en 299 s, soit 24 images par seconde stables.
- Décodage matériel : moteur « Video Decode » de la RTX 5070 à environ 7 %, processeur à environ 7 % (compteurs Windows,
  échantillon pendant la lecture). Le décodage est donc fait par la carte graphique.
- Mémoire du processus pendant la lecture 4K : environ 490 Mo (tampon vidéo compris).
- Un bouton XAML posé par-dessus la vidéo est visible et cliquable (capture d'écran). Les contrôles de l'app pourront donc
  se superposer à l'image sans fenêtre transparente.
- Changement de piste audio et de sous-titres pendant la lecture : acceptés (`SetAudioTrack` et `SetSpu` renvoient vrai,
  la piste active change).
- Écran : les deux écrans actifs de Willy savent faire du HDR, mais le HDR est **désactivé dans Windows**.

## Réserve sur la qualité d'image

Avec le HDR de Windows désactivé, LibVLC 3 affiche le HDR10 converti en SDR. Sur la capture d'écran, l'image est
correcte mais un peu plate. Je n'ai pas comparé avec mpv, donc je ne sais pas ce que le rendu mpv apporterait. Les
contenus Dolby Vision se lisent ici par leur couche HDR10 de repli. Si Willy trouve les couleurs ternes, la bascule vers
libmpv change l'architecture du lecteur (fenêtre native séparée, contrôles dans une fenêtre transparente).

## Pièges pour le vrai projet

- Le modèle WinUI de .NET 10 désactive COM intégré. LibVLCSharp (SharpDX) plante alors au premier affichage
  (« Built-in COM has been disabled via a feature switch »). Ajouter `<BuiltInComInteropSupport>true</BuiltInComInteropSupport>`
  dans le `.csproj` de `App`.
- Mettre `LibVLCSharp.Platforms.Windows.VideoView` dans le XAML fait planter le compilateur XAML (erreur WMC9999). La
  créer dans le code (`new VideoView()` puis l'insérer dans la grille) fonctionne.
- La création de `LibVLC` se fait dans l'événement `VideoView.Initialized`, avec `e.SwapChainOptions`.
- Les statistiques de lecture : `media.Statistics` est une propriété (champs `LostPictures`, `DisplayedPictures`).

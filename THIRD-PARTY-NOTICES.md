# Logiciels tiers

Atheiya Player utilise les composants suivants, chacun sous sa propre licence.

| Composant | Licence | Rôle |
|---|---|---|
| **LibVLC** (VideoLAN, paquet `VideoLAN.LibVLC.Windows` 3.0.24) | LGPL-2.1 ou plus récente | Lecture vidéo. Livré sous forme de DLL et de modules séparés (dossier `libvlc`), que tu peux remplacer par une autre version. Code source : https://code.videolan.org/videolan/vlc |
| **LibVLCSharp** | LGPL-2.1 | Interface .NET de LibVLC. https://github.com/videolan/libvlcsharp |
| **Windows App SDK / WinUI 3** (Microsoft) | Licence Microsoft (voir le paquet `Microsoft.WindowsAppSDK`) | Interface de l'application |
| **WebView2** (Microsoft) | Licence Microsoft (voir le paquet `Microsoft.Web.WebView2`) | Fenêtre de connexion Atheiya Auth |
| **Velopack** | MIT | Installation et mises à jour. https://github.com/velopack/velopack |

Jellyfin est un projet indépendant (GPL-2.0, https://jellyfin.org). Cette application est un client non officiel de ton serveur Jellyfin et n'est affiliée ni à Jellyfin, ni à VideoLAN, ni à Microsoft.

Les textes complets des licences sont fournis avec chaque paquet NuGet et sur les sites ci-dessus. Aucune licence n'est encore choisie pour le code d'Atheiya Player lui-même : tous droits réservés tant que ce n'est pas décidé.

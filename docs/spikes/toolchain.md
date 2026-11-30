# Outils : ce qui compile (2026-11-30)

- .NET SDK 10.0.404. Cible de l'app : `net10.0-windows10.0.26100.0`. Windows App SDK 2.7.0 (version du modèle `winui`).
- Modèle : `Microsoft.WindowsAppSDK.WinUI.CSharp.Templates`, installé avec
  `dotnet new install Microsoft.WindowsAppSDK.WinUI.CSharp.Templates --nuget-source https://api.nuget.org/v3/index.json`.
  Les sources NuGet de la machine ne contiennent que le dossier hors ligne de Visual Studio : un `nuget.config` à la racine
  du dépôt ajoute nuget.org pour ce projet seulement.
- Le modèle produit une app empaquetée. Réglé dans le `.csproj` : `WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`,
  `EnableMsixTooling=false`, `EnableWinAppRunSupport=false`, `PublishTrimmed=False`, une seule plateforme `x64`.
- Solution au format `.slnx` (nouveau format de .NET 10).
- Commande qui marche : `dotnet build AtheiyaPlayer.slnx -c Release` (0 avertissement, 0 erreur, 40 s).
  Ne pas ajouter `-p:Platform=x64` : la solution ne connaît pas cette configuration.
- L'exécutable se lance : `src/AtheiyaPlayer.App/bin/Release/net10.0-windows10.0.26100.0/win-x64/AtheiyaPlayer.App.exe`.
  Fenêtre vide, répond, 128 Mo de mémoire (référence de départ).
- Les Build Tools de Visual Studio 2022 sont installés. Je n'ai pas vérifié si le build marche sans eux.

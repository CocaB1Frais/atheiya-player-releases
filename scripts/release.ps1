<#
.SYNOPSIS
  Fabrique une version d'Atheiya Player et, sauf -NoUpload, la publie dans une Release GitHub.
.EXAMPLE
  .\scripts\release.ps1 -Version 1.1.0            # fabrique et publie
  .\scripts\release.ps1 -Version 1.1.0 -NoUpload  # fabrique seulement (dossier Releases)
Prérequis : `dotnet tool install -g vpk --version 1.2.161 --add-source https://api.nuget.org/v3/index.json`, et `gh auth login` pour publier.
#>
param(
  [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
  [string]$ReleasesRepo = 'https://github.com/CocaB1Frais/atheiya-player-releases',
  [switch]$NoUpload
)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
  $token = $null
  if (-not $NoUpload) {
    # Sans jeton, PowerShell 5.1 supprime l'argument vide et --token avalerait l'option suivante : on s'arrête avant.
    $token = gh auth token
    if (-not $token) { throw "GitHub n'est pas connecté : lance d'abord « gh auth login »." }
  }

  dotnet test tests/AtheiyaPlayer.Core.Tests
  if ($LASTEXITCODE) { throw 'Les tests échouent : rien n''est publié.' }

  # Compilation propre : évite de publier des pages XAML supprimées depuis.
  # Sans symboles de débogage : sinon l'exe et les dll gardent le chemin de ce PC (nom de session Windows compris) et la Release est publique.
  Remove-Item "publish/$Version" -Recurse -Force -ErrorAction SilentlyContinue
  dotnet clean AtheiyaPlayer.slnx -c Release | Out-Null
  dotnet publish src/AtheiyaPlayer.App -c Release -r win-x64 --self-contained "-p:Version=$Version" -p:DebugType=none -p:DebugSymbols=false -o "publish/$Version"
  if ($LASTEXITCODE) { throw 'La publication a échoué.' }

  # Repart d'un dossier vide : une ancienne fabrication locale (par exemple avec -NoUpload) ne doit pas se mélanger aux versions en ligne.
  Remove-Item Releases -Recurse -Force -ErrorAction SilentlyContinue
  if (-not $NoUpload) {
    # Récupère les versions déjà publiées pour que vpk fabrique la petite mise à jour (delta). Première version : rien à récupérer.
    vpk download github --repoUrl $ReleasesRepo --token $token -o Releases
    if ($LASTEXITCODE) { Write-Warning 'Aucune version précédente récupérée : cette Release sera complète (260 Mo) et sans mise à jour partielle.' }
  }
  vpk pack --packId AtheiyaPlayerApp --packTitle 'Atheiya Player' --packVersion $Version --packDir "publish/$Version" --mainExe AtheiyaPlayer.App.exe --icon src/AtheiyaPlayer.App/Assets/AppIcon.ico -o Releases
  if ($LASTEXITCODE) { throw 'vpk pack a échoué.' }

  if ($NoUpload) { Write-Host "Fabriqué dans Releases (rien n'a été publié)."; return }
  vpk upload github --repoUrl $ReleasesRepo --token $token --publish --releaseName "Atheiya Player $Version" --tag "v$Version" -o Releases
  if ($LASTEXITCODE) { throw "L'envoi a échoué : rien n'est publié (vérifie sur GitHub qu'il ne reste pas une Release en brouillon, et que le numéro $Version est nouveau)." }
  Write-Host "Publié : $ReleasesRepo/releases/tag/v$Version"
}
finally { Pop-Location }

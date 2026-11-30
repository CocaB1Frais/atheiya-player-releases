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
Set-Location (Split-Path $PSScriptRoot -Parent)

dotnet test tests/AtheiyaPlayer.Core.Tests
if ($LASTEXITCODE) { throw 'Les tests échouent : rien n''est publié.' }

# Compilation propre : évite de publier des pages XAML supprimées depuis.
Remove-Item "publish/$Version" -Recurse -Force -ErrorAction SilentlyContinue
dotnet clean AtheiyaPlayer.slnx -c Release | Out-Null
dotnet publish src/AtheiyaPlayer.App -c Release -r win-x64 --self-contained "-p:Version=$Version" -o "publish/$Version"
if ($LASTEXITCODE) { throw 'La publication a échoué.' }

# Récupère les versions déjà publiées pour que vpk fabrique la petite mise à jour (delta). Première version : rien à récupérer.
if (-not $NoUpload) {
  vpk download github --repoUrl $ReleasesRepo --token (gh auth token) -o Releases
}
vpk pack --packId AtheiyaPlayerApp --packTitle 'Atheiya Player' --packVersion $Version --packDir "publish/$Version" --mainExe AtheiyaPlayer.App.exe --icon src/AtheiyaPlayer.App/Assets/AppIcon.ico -o Releases
if ($LASTEXITCODE) { throw 'vpk pack a échoué.' }

if ($NoUpload) { Write-Host "Fabriqué dans Releases (rien n'a été publié)."; return }
vpk upload github --repoUrl $ReleasesRepo --token (gh auth token) --publish --releaseName "Atheiya Player $Version" --tag "v$Version" -o Releases
Write-Host "Publié : $ReleasesRepo/releases/tag/v$Version"

# Atheiya Player : design

Nom provisoire. Document de design, version à valider.
Maquettes : https://claude.ai/artifact/MpkdjiHYjgEpLnBFTyRxNs (direction A, 9 écrans, sombre et clair).

## Intention

Willy a un serveur Jellyfin (`https://jellyfin.atheiya.com`, Jellyfin 12.2.0) et regarde ses films et séries.
Swiftly Player (client Jellyfin open source en Rust) lui plaît pour son principe, mais il est lent sur Windows.
Il veut un client Windows **natif, fluide et simple**, avec le niveau de finition d'une app Apple, et une
connexion directe avec son compte Atheiya (authentik, `https://auth.atheiya.com`).

Utilisateur principal : Willy, sur son PC Windows 11 (RTX 5070). Il veut pouvoir partager l'app avec des proches
qui ont un compte sur le même serveur (livraison par installeur .exe).

## Objectifs

1. Parcourir sa bibliothèque et lancer la lecture sans attente visible.
2. Connexion Atheiya en un clic, sans que l'app voie le mot de passe (sauf en connexion classique de secours).
3. Lecture en Direct Play (aucune conversion) de films 4K HEVC HDR, avec choix audio et sous-titres.
4. Reprise de lecture synchronisée avec le serveur.
5. Téléchargements hors ligne.
6. Mini-lecteur Picture in Picture flottant.
7. Demandes de contenu via Seerr, et serveur Plex en plus de Jellyfin.
8. Installeur .exe avec mises à jour.

## Hors périmètre

Autres plateformes (Mac, Linux, mobile, TV), musique, télévision en direct, fonctions d'administration du serveur,
télécommande façon Apple TV. Ajoutables plus tard, rien n'est prévu pour elles.

## À éviter absolument

Défilement qui saccade, démarrage lent, mot de passe saisi dans l'app par défaut, consommation mémoire d'une
app web empaquetée, interface qui ressemble à un site web dans une fenêtre.

## Contraintes

- Windows 11 en priorité. Windows 10 (22H2) en best effort. Choix de l'assistant.
- WinUI 3 / C# (choix de Willy). Pas d'Electron, pas de WebView pour l'interface.
- Interface en français. Les textes sont isolés pour pouvoir ajouter l'anglais plus tard. Choix de l'assistant.
- Aucune dépendance au réseau local : tout passe par les URL publiques de Willy.
- Rendu fidèle aux maquettes : verre dépoli obtenu avec Mica et Acrylic, proche mais pas identique au HTML.

## Design visuel (direction A : Apple TV, charte Atheiya)

Reprend la charte déjà appliquée à son Jellyfin web : police Inter, boutons blancs en pilule, coins de 22 px,
fond « minuit » (dégradé `#0e1226` vers `#07080f`, lueurs indigo et violet), accent blanc.
Barre du haut en pilule : Accueil, Films, Séries, Demandes, Téléchargements. Avatar en haut à droite : compte, serveurs
(Jellyfin, Plex), Seerr, réglages, déconnexion. Affiches XXL (176 x 264), héros plein écran, lecteur plein écran avec
barre de contrôle en bas. Thème clair prévu en option. Écrans maquettés : connexion, page Atheiya, accueil, fiche film,
lecteur, demandes, téléchargements, mini-lecteur, menu compte.

## Connexion

Le serveur Jellyfin utilise le plugin SSO (fournisseur `atheiya`, client OIDC `jellyfin`), avec Quick Connect
activé. Le formulaire local est masqué, les applis TV passent par LDAP.

Voies proposées, dans cet ordre :
1. **Se connecter avec Atheiya** (principale) : une fenêtre WebView2 ouvre
   `/sso/OID/start/atheiya`. Willy s'identifie sur authentik. L'app récupère la session Jellyfin créée par le plugin.
   **Non validé** : la façon exacte de récupérer le jeton (lecture des identifiants que la page web écrit, ou appel
   direct au plugin) se décide par un test avant tout le reste.
2. **Code Quick Connect** (secours) : code à 6 chiffres à valider depuis Jellyfin web.
3. **Connexion classique** (nom d'utilisateur et mot de passe, LDAP) : affichée seulement après un échec. Choix de
   Willy.

Écran de connexion : Willy ne veut pas une copie de la page de son Jellyfin web. Il veut un bouton unique qui connecte
avec Atheiya Auth, dans une interface plus belle et plus simple, façon Apple. Style choisi : **Vitrine** (affiches
floues derrière une carte en verre, grande icône, un seul bouton). Un clic connecte. Si la session Atheiya est encore active dans WebView2, la fenêtre se
ferme seule et l'utilisateur arrive directement sur l'accueil.

**Si la connexion échoue** : un message clair apparaît et la connexion classique (nom d'utilisateur et mot de passe) est
proposée au même endroit, avec un bouton pour réessayer Atheiya Auth et un lien vers le code Quick Connect. Elle
n'apparaît jamais avant un échec (choix de Willy). Les autres écrans (accueil, fiche, lecteur, demandes,
téléchargements, mini-lecteur, menu compte) sont validés tels quels. Cette voie
passe par l'annuaire LDAP déjà utilisé par ses applis TV. L'app ne garde que la session, jamais le mot de passe.
Ceci remplace la décision précédente « pas de mot de passe dans la première version ».

Le jeton est gardé dans le coffre Windows (Credential Locker). Aucun secret n'est embarqué dans l'app.

## Approches étudiées pour la lecture vidéo

| Approche | Pour | Contre |
|---|---|---|
| LibVLCSharp dans un panneau WinUI | Contrôles XAML posés par-dessus la vidéo, MKV, HEVC, sous-titres ASS | HDR moins bon que mpv |
| libmpv dans une fenêtre native | Meilleure qualité, HDR | Fenêtre native non recouvrable par XAML : fenêtre de contrôles transparente, fragile |
| MediaPlayerElement (Windows) | Le plus simple | Mauvais en MKV, ASS, multi-audio |

**Retenue : LibVLCSharp, à valider** par un test de lecture 4K HEVC du serveur de Willy (étape 1 de la livraison, pas
encore fait). Si le rendu ne convient pas, bascule vers libmpv avant d'écrire l'interface du lecteur. Choix de
l'assistant, pas de Willy.

Niveau de qualité visé : HDR10 envoyé tel quel si l'écran est HDR, sinon conversion vers SDR. Dolby Vision, passthrough
TrueHD/Atmos et mise en forme avancée des sous-titres ASS ne sont pas des objectifs de la première version.

## Performance (objectifs mesurables, choix de l'assistant)

- Fenêtre utilisable en moins de 2 s après le lancement, à froid.
- Défilement des rangées d'affiches à 60 images par seconde sur ce PC.
- Images : cache disque, miniatures à la taille affichée, chargement différé.
- Lecture 4K HEVC HDR en Direct Play avec décodage matériel, sans image perdue visible.
- Mémoire raisonnable pour une app native : cible sous 400 Mo sur l'accueil.

## Fonctions

- **Parcourir** : accueil (héros, reprise, ajouts récents), films, séries, recherche, fiche avec audio, sous-titres,
  qualité, distribution, badge Direct Play.
- **Lecture** : reprise, progression envoyée au serveur, pistes audio et sous-titres, saut de 10 s, Picture in Picture.
- **Téléchargements** : fichier original (ou qualité choisie), dossier configurable, espace utilisé, lecture hors ligne.
- **Demandes (Seerr)** : recherche, état par titre (disponible, demandé, approuvé), bouton Demander. Willy a un
  Seerr ou Jellyseerr, adresse à fournir.
- **Plex** : ajout d'un serveur Plex depuis le menu compte, parcourir et lire sa bibliothèque.

## Ordre de livraison (choix de l'assistant)

1. Test de connexion Atheiya et de lecture 4K (décide la voie de connexion et le moteur vidéo).
2. Coque de l'app, connexion, accueil, fiche, lecteur Jellyfin.
3. Mini-lecteur et téléchargements.
4. Demandes Seerr.
5. Plex.
6. Installeur et mises à jour.

## Décisions de l'assistant après relecture (à vérifier par Willy)

- **Un seul serveur.** L'app est liée à `jellyfin.atheiya.com`, l'adresse est un réglage et non un écran de saisie au
  premier lancement. Plex est une seconde source, dans un mode séparé accessible depuis le menu compte, pas mélangée à
  l'accueil Jellyfin.
- **Téléchargements : fichier original uniquement** dans la première version (Jellyfin ne fournit pas de copie
  transcodée téléchargeable proprement). Jellyfin seulement, pas Plex. La progression de lecture faite hors ligne est
  mise en file et envoyée au retour du réseau. Un fichier téléchargé se lit même si le jeton a expiré ou sans réseau.
- **Installeur : application non empaquetée MSIX**, installeur .exe avec mises à jour automatiques (outil à choisir par le
  constructeur, Velopack en piste). WebView2 est fourni par Windows 11. Les composants VLC sont embarqués.
- **Reprise sur plusieurs appareils** : la progression est celle du serveur, pas stockée dans l'app.

## Laissé au constructeur

Structure de la solution, client Jellyfin (SDK officiel ou appels directs), bibliothèque d'images et de cache,
outil d'installeur et de mise à jour, format de stockage des téléchargements, tests.

## Réponses de Willy à la relecture

- **Signature** : il accepte l'avertissement SmartScreen. Pas de certificat. Le guide d'installation explique les deux
  clics à faire.
- **Seerr et Plex** : il ne sait pas encore comment ils sont protégés, il va regarder. Ces deux briques sont donc
  reportées après la connexion et le lecteur (étapes 4 et 5). Le constructeur prévoit les deux cas : connexion par
  compte Jellyfin ou plex.tv, ou passage par la fenêtre Atheiya si Seerr est derrière authentik.
- **Écran HDR** : il ne sait pas. L'assistant le vérifie sur sa machine pendant le test de l'étape 1.

## Questions encore ouvertes pour Willy

- Adresse de son Seerr / Jellyseerr et de son Plex (plus tard, avant l'étape 4).
- Nom définitif de l'app.

## Évolutions après les premiers essais (2026-11-30, soir)

Willy a essayé l'app sur ses vraies données (connexion Atheiya, accueil, fiche, lecture : tout marche) et a demandé des
changements. Propositions visuelles validées une par une : https://claude.ai/artifact/JKzx7xtFVNMmAHbTtmYuSk

**Ce qui change par rapport au design de départ**

- **Bibliothèques.** L'app montre toutes les bibliothèques du Jellyfin de Willy (Films, Séries TV, Anime, Dessin Anime, Films
  Animation, Films Animation Japonais, Documentaires, …) lues sur le serveur, pas une liste fixe. Musique reste hors périmètre.
  Le bouton « Atheiya » de Jellyfin web est son accueil : l'app garde « Accueil ».
- **Navigation (choix N3).** Barre en pilule : Accueil, Bibliothèques ▾, Demandes, Téléchargements, plus loupe et avatar. « Bibliothèques »
  ouvre un panneau de tuiles (une par bibliothèque, plus Favoris).
- **Page bibliothèque.** Grille d'affiches qui remplit la largeur, filtres (genre, non vus, favoris), tri, index A à Z.
- **Accueil.** Reprendre la lecture, puis « Derniers ajouts » pour chaque bibliothèque.
- **Fiche film (choix A, page complète qui défile).** Occupe toute la largeur et reprend les infos de Jellyfin web : titre original, accroche,
  notes (publique et presse), classification, heure de fin, langues, étiquettes, réalisateur, scénariste, studios, genres, liens IMDb et
  TMDB, distribution avec photos, titres similaires. Boutons : Lecture ou Reprendre, Recommencer, Marquer vu, Favori, plus. Plus de
  cadre coupé : la mise en page s'adapte à la largeur de la fenêtre.
- **Série (choix A, liste d'épisodes).** Saisons en pastilles, une ligne par épisode (vignette, progression, résumé, durée), « Reprendre S2 · É4 ».
- **Qualité pendant la lecture (remplace « original seulement »).** Menu réglages du lecteur : Qualité, Audio, Sous-titres. Qualités : Auto,
  Original (Direct Play, sans conversion), 1080p, 720p, 480p. Les qualités inférieures font convertir la vidéo par le serveur (flux HLS) et
  relancent l'image à la même seconde. Un sous-titre choisi pendant une conversion est incrusté dans l'image.
  Risque : on ne sait pas encore si le serveur de Willy sait convertir. À vérifier avant le reste du lecteur.
- **Ajouts.** Favoris, marquer vu ou non vu (fiche et affiches), recherche (loupe).
- **Animation.** Au redimensionnement de la fenêtre, les affiches glissent vers leur nouvelle place (environ 350 ms), sans animation si le
  système demande moins de mouvement.

**Toujours hors périmètre** : musique, mini-lecteur et téléchargements (plan suivant), Seerr, Plex, installeur.

**Plan** : `docs/superpowers/plans/2026-11-30-atheiya-player-browse.md`.

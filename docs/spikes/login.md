# Test A : connexion Atheiya dans une fenêtre intégrée (2026-11-30)

**Résultat : la voie principale marche.** Méthode retenue : (a) lecture de `localStorage["jellyfin_credentials"]`
dans WebView2 une fois la fenêtre arrivée sur `https://jellyfin.atheiya.com/web/`.

## Ce qui a été observé

- Première fois : la fenêtre ouvre `https://jellyfin.atheiya.com/sso/OID/start/atheiya`, arrive sur la page authentik
  (`auth.atheiya.com/if/flow/iam-authentication/`). Willy s'identifie. Le parcours passe par
  `jellyfin.atheiya.com/sso/OID/redirect/atheiya` puis `jellyfin.atheiya.com/web/index.html`.
- Deuxième lancement, sans rien saisir : la session Atheiya étant encore active dans le profil WebView2, la fenêtre
  passe directement de `/sso/OID/redirect/atheiya` à `/web/index.html`, sans page de connexion visible. C'est le
  comportement « un clic » voulu.
- À l'arrivée sur `/web/`, `localStorage["jellyfin_credentials"]` existe tout de suite (pas besoin d'attendre). Le jeton
  qu'il contient est accepté : `GET /Users/Me` avec l'en-tête `Authorization: MediaBrowser Token="..."` répond **200**.
- Le code Quick Connect (étape 5 du plan) n'a pas été nécessaire. Il reste le lien de secours prévu dans le design.

## Forme du JSON (valeurs remplacées)

```json
{"Servers":[{"DateLastAccessed":1700000000000,"LastConnectionMode":2,"ManualAddress":"https://jellyfin.atheiya.com",
"manualAddressOnly":true,"Name":"Atheiya","Id":"<serveur, 32 car.>","LocalAddress":"http://172.18.0.6:8096",
"AccessToken":"<jeton, 32 car.>","UserId":"<utilisateur, 32 car.>"}]}
```

`Id` est l'identifiant du serveur, pas celui de l'utilisateur. Pour `JellyfinSession` : `ServerUrl = ManualAddress`,
`UserId = UserId`, `AccessToken = AccessToken`.

## Pièges notés pour la suite

- Dans le projet WinUI, `System.Text.Json` en mode réflexion est désactivé : `JsonSerializer.Deserialize<T>` lève
  « Reflection-based serialization has been disabled ». Utiliser `JsonDocument`, ou un générateur de sources
  (`JsonSerializerContext`). Valable pour `App`. `Core` doit rester utilisable des deux façons : il utilisera
  `JsonDocument` pour ne pas dépendre du réglage.
- Le profil WebView2 garde la session authentik. Il doit être dédié à l'app
  (`%LOCALAPPDATA%\AtheiyaPlayer\webview`) et supprimé à la déconnexion.
- Le test jetable a laissé un profil dans `%LOCALAPPDATA%\AtheiyaPlayerSpike`. À supprimer à la fin de la tâche 3.

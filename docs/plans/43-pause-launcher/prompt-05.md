# Prompt 05 — Launcher : pause en jeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : section « Côté launcher » du contrat. Toute la séquence est dans `EngineSession` (`Host`) ; la fenêtre ne fait qu'obéir à `State` et `PausedPage`.
  - `EngineSession` : `Launch` crée le `LauncherLink` et passe `{link}` ; `Update` lit le lien (`paused`, `resumed`, `ended`, `state`) ; `Options`, `IsLinked`, `PausedPage` ; `Resume`, `Restart`, `Quit`, `NewSession` dans l'ordre du contrat (`WindowFocus.BringToFront(GameWindow)` avant l'envoi) ; lien rompu ou jeu sorti : retour au comportement du plan 25. Fichier scindé en `EngineSession.Link.cs` s'il dépasse 300 lignes.
  - Arguments par défaut de Godot : `-- --session {session} --link {link}` ; réglages enregistrés sans `{link}` : laissés tels quels (partie non liée).
  - Launcher : pages Partie et Retour de force liées à `EngineSession.Options` au lieu de `data.Options` (un seul point de liaison, repris quand `State` change) ; mention par `OptionDescriptor.Apply` ; page Commandes, test d'effet et sortie FFB inactifs hors `Ready` ; en `Paused` : fenêtre et boutons du contrat, page de `PausedPage` ; `resumed` : fenêtre rendue selon la variante du prompt 01.
  - Aucune règle dans le launcher : pas de type du lien, pas de `Process`, pas de P/Invoke (« frontière : launcher »).
  - Résultat attendu : en partie, Échap ouvre le launcher par-dessus le jeu ; un réglage y est appliqué par le jeu et visible à la reprise ; « Nouvelle partie » relance le jeu avec la requête de la page Partie.
  - Comportements touchés : lancement et fin de partie du launcher, lecture seule pendant une partie, suspension des périphériques.
- Fichiers de départ : `src/RacingGame.Host/Session/EngineSession.cs`, `EngineLaunch.cs`, `Link/LauncherLink.cs`, `Link/RemoteOptionCatalog.cs`, `src/RacingGame.Launcher/` (fenêtre principale, pages Partie et Retour de force, lecteur d'options, `LauncherKeys`), `src/RacingGame.Physics.Headless/LinkScenarios.cs` (`session liée`).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=lien :|options :|frontière|architecture` ; fin de prompt : mêmes scénarios, build du launcher et du client.
- Porte d'essai (règle commune) : depuis le launcher, Porsche 911 GT3 Cup, Imola, Moza R12. Échap : launcher plein écran devant ; ABS + 1 et gain FFB − 10 % ; « Reprendre » : Godot devant, décompte, volant repris sans action, ABS et gain appliqués. Bouton « réglages FFB » du volant : page Retour de force. « Recommencer » : nouvel essai. Launcher tué pendant la pause : Échap reprend dans Godot. « Quitter le jeu » : launcher en `Ready`, réglages de la partie affichés.
- Critère de sortie : `session liée` vert, essai confirmé.

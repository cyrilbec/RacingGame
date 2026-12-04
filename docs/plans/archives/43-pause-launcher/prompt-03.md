# Prompt 03 — Lien : tube, messages et options à distance

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : sections « Tube » et « Types » du contrat ; rien de la pause (prompt 04) ni d'`EngineSession` (prompt 05).
  - `Link/LinkMessages.cs` : sérialisation d'un message par ligne, contexte JSON source-generated (compatible NativeAOT : aucune réflexion), champ `type` en tête ; ligne inconnue ou mal formée ignorée, journal `Warning` une fois.
  - `Link/LauncherLink.cs` et `Link/GameLink.cs` : tube du contrat ; lecture par une tâche de fond (`ReadLineAsync`), messages remis par une `ConcurrentQueue` vidée par `TryRead` depuis le thread appelant ; écriture depuis le thread appelant, sérialisée par un verrou ; tube rompu : `IsConnected` faux, aucune exception hors de la classe ; `Dispose` arrête la tâche et ferme le tube sans bloquer plus de 1 s.
  - Poignée de main : `hello` à la connexion du jeu, `welcome` en réponse ; version différente → lien fermé des deux côtés.
  - `GameHost` : `HostOptions.LinkName` non nul → connexion dans `Start` (délai 5 s, échec = mode autonome) ; dans `Tick`, sur le thread principal : messages lus, `set` appliqué par `Options.Set` puis `setResult`, `state` envoyé après `welcome`, après chaque `set` et quand `Options.Revision` a changé depuis le dernier envoi. Aucun message : aucune allocation (comparaison d'un entier).
  - `Link/RemoteOptionCatalog.cs` : comportement du contrat ; instantané remplacé en bloc à chaque `state` (pas d'état à moitié lu).
  - Résultat attendu : aucun changement en jeu sans `LinkName` ; avec un lien, un catalogue distant voit et règle les options du jeu.
  - Comportements touchés : démarrage et arrêt de `GameHost` (durée de `Start` inchangée sans lien), catalogue d'options.
- Fichiers de départ : `src/RacingGame.Host/Link/` (surfaces du prompt 02), `GameHost.cs` (`Start`, `Dispose`), `GameHost.Tick.cs`, `GameHost.Compose.cs`, `Options/OptionCatalog.cs` (`Revision`, `Set`, table statique des descripteurs), contexte JSON existant de `Host` (grep `JsonSerializerContext`), `src/RacingGame.Physics.Headless/LinkScenarios.cs`.
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=lien : protocole|lien : dialogue|lien : options|options :|architecture` ; fin de prompt : mêmes scénarios, `./tools/native/publish-host.ps1` (le lien doit compiler en NativeAOT sans avertissement de trimming).
- Critère de sortie : `protocole`, `dialogue`, `options à distance` verts ; « options : » inchangés ; publication native sans nouvel avertissement.

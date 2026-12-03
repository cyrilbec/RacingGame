# Prompt 10 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-api-c.md](contrat-api-c.md), [contrat-composition-native.md](contrat-composition-native.md).

- Objectif : relire `git diff main...HEAD` (hors `docs/plans/`) et corriger les défauts d'interop, de durée de vie et de thread. Aucune fonctionnalité nouvelle.
- Points à vérifier, un par un, avec le fichier et la ligne de chaque constat :
  1. Aucun export ne laisse sortir d'exception ; chaque chemin d'erreur rend un code et renseigne `rg_last_error`.
  2. Poignées : `GCHandle` libéré exactement une fois ; usage après `destroy` → `-1`, jamais d'accès mémoire libéré. Bloc de `rg_session_info` libéré une fois.
  3. Pointeurs de fonctions (`is_key_down`, `log`) : jamais appelés après `destroy` (un thread de l'hôte peut-il journaliser pendant ou après `Dispose` ?).
  4. Thread : `Tick`, touches, actions et événements uniquement sur le thread du moteur côté Unreal comme dans le banc ; le rappel `log` passe par une file.
  5. Ordre d'arrêt de `NativeHost.Dispose` identique au client Godot (`Flush` des contrôles, hôte, contrôles), retour de force relâché à la fermeture (volant sans couple résiduel).
  6. Repères : aucune conversion d'axes écrite à la main hors `EngineCoordinates` et la transformation racine de l'import ; unités (cm, rad, km/h) cohérentes dans le HUD et la caméra.
  7. Disposition : `rg_frame_view_size` contrôlé par le banc et par Unreal avant tout `tick`.
  8. Godot : aucun fichier de `src/RacingGame.Client` modifié (`git diff --stat main...HEAD -- src/RacingGame.Client`) ; aucune empreinte régénérée (`git diff --stat main...HEAD -- '*fingerprints*'`).
- Ne pas modifier `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` ni ses seuils : un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1` après chaque correction C# ; `tools/unreal/build.ps1` et `test.ps1` après une correction C++ Unreal ; `tools/native/run-bench.ps1` après une correction du banc ou de l'interop ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : chaque point coché ou corrigé ; liste des corrections (fichier, ligne, raison) dans le compte rendu.
- Acquis à proposer : nombre de corrections ; point resté ouvert, s'il y en a.

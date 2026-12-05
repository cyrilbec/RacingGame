# Prompt 03 — États de capture de la route

Modèle : Haiku, thinking low.

Contrats à lire : [contrat-capture-route.md](contrat-capture-route.md).

- Objectif et périmètre : états `gomme`, `humide`, `mouille`, ensemble `route`, paramètre `-RoadDebug` dans le script de planches. Côté client, lecture de `-rgroaddebug=` seulement au prompt 04.
- Fichiers de départ : `tools/unreal/capture-track-render.ps1` (`param` l.3-13, `$states` l.29, `$etats` l.31-36, requête l.112-118, arguments l.133), `src/clients/RacingGame.Client.Unreal/README.md` (ligne « Planche de rendu »).
- Scénarios d'itération : aucun ; `capture-track-render.ps1 -Tag p03 -State route -Quality Moyen`.
- Critère de sortie : trois états capturés sans erreur ; le journal de `mouille` contient la requête avec `initialWater` 3 et `rubberLevel` 1 (ligne de session de l'hôte) ; `stats.txt` complet.

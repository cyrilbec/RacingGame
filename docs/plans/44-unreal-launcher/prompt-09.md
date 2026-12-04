# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : finalisation seulement (pas de fonctionnalité). Validation complète (`AGENTS.md`) : suite headless complète puis `./tools/verify-quick.ps1` complet ; `./tools/native/publish-host.ps1`, `./tools/native/run-bench.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1` (Unreal absent : validation partielle signalée) ; corrections éventuelles (code délicat : sous-agent `sonnet` demandé explicitement) ; archivage du plan (`docs/plans/README.md`, « Fin de prompt et fin de plan »).
- Porte d'essai (règle commune), Moza R12, depuis le launcher :
  - moteur Unreal, Porsche 911 GT3 Cup, Imola, « Lancer » : partie démarrée, volant lié et calibré, couple présent ;
  - Échap : launcher devant ; gain FFB − 10 % ; « Reprendre » : Unreal devant, décompte, gain appliqué ; « Quitter le jeu » : launcher prêt ;
  - Godot et Unreal en même temps (Godot lancé par F5, Unreal par le launcher) : aucun des deux ne refuse de démarrer, chacun garde ses réglages ; le volant répond dans la fenêtre au premier plan ;
  - Mercedes-AMG GT3 dans Unreal après `./tools/unreal/import-content.ps1 -Vehicle <id>` ; sans import : message « Contenu non importé » à l'écran.
- Critère de sortie : validation complète verte, essai confirmé, plan archivé, essais restants listés dans le compte rendu.

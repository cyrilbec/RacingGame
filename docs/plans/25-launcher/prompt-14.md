# Prompt 14 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : finalisation seulement (pas de fonctionnalité). Validation complète (`AGENTS.md`), plus `tools/native/publish-host.ps1`, `tools/unreal/build.ps1` et `tools/unreal/test.ps1` (Unreal absent : validation partielle signalée) ; corrections éventuelles (code délicat : sous-agent `sonnet` demandé explicitement) ; archivage du plan (`docs/plans/README.md`, « Fin de prompt et fin de plan »).
- Essais en jeu à demander à l'utilisateur : depuis le launcher, Porsche 911 GT3 Cup, Imola, pluie, 40 L, 2 adversaires Mercedes-AMG GT3, Lancer ; la spéciale démarre sans menu, adversaires sur la grille ; Échap : ABS +1 appliqué en roulant ; Quitter ; le launcher repasse en écriture avec la nouvelle valeur d'ABS. Pendant cette partie : launcher sur Unreal, Mercedes-AMG GT3, Imola, qualité Bas, Lancer ; les deux jeux tournent ensemble. Puis Godot seul : menu de départ, choix mémorisés. Puis `tools/export-godot.ps1` et lancement de l'exécutable exporté.
- Critère de sortie : `./tools/verify-quick.ps1` complet vert, plan archivé, essais restants listés dans le compte rendu.

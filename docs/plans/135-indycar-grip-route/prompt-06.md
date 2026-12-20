# Prompt 06 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-essai.md](contrat-essai.md).

- Documentation : `docs/force-feedback.md` (indicateur `ratio98`, scénarios `IndyGripRoute`, option `roadProfile`), `content/vehicles/indycar_2026_road/SPECIFICATIONS.md` (valeurs et retour au témoin : retirer le bloc `physicsModel.roadProfile`), README concernés. Distinguer mesure, estimation et impression de pilote.
- Contrôles ciblés : `./tools/test.ps1 -Palier unit -Only RoadProfilePatch`, puis `-Only TireBrush`, `-Only TireContactSlope` et `-Only KerbTeeth` ; `-Palier reference -Only IndyGripRoute`, `-Only FfbColumn` et `-Only FfbIndy` ; puis les paliers `unit,architecture` et `reference` entiers, et le banc. Consigner tout `AVERT`.
- Aucune fonctionnalité nouvelle. Une correction délicate est confiée à un sous-agent `sonnet`.
- Archiver selon `docs/plans/README.md` quand tous les prompts sont faits. L'essai en jeu du contrat se fait avant la fusion (`/launch-plan`, « Finalisation ») ; son verdict s'inscrit dans la feuille « Essai 135 ».
- Critère de sortie : contrôles verts ou échecs préexistants signalés, plan archivé.

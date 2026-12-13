# Prompt 02 — Conversion des scénarios de l'ancien mode

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : chaque ligne de l'inventaire au sort `converti` ou `réécrit` (prompt 02) tourne en mode `physicsModel` et passe. Le solveur n'est pas modifié.
- Fichiers de départ : ceux de la colonne « Fichier et symbole » de l'inventaire, et seulement eux. Source de modèle pour un `VehicleSpecs` construit en code : le manifeste livré le plus proche de l'intention du scénario, chargé comme dans les autres scénarios du même fichier, ou `src/RacingGame.Physics.Headless/variants/2024_porsche_992_gt3_r.physicsmodel.json`. Ne pas inventer de bloc `physicsModel`.
- `converti` : même intention, même manœuvre. Une valeur attendue qui ne tient plus est réajustée à la valeur mesurée en mode `physicsModel` si l'intention du contrôle reste vraie (sens, ordre de grandeur, invariant). Un invariant qui ne tient plus = `Bloqué (invariant : <contrôle>)`, sans réajuster.
- `réécrit` : intention conservée, mesure différente ; une phrase de justification dans le commentaire du contrôle.
- Grilles mixtes (`ParcGrilleMixte`) et AMG historique (`ParcAmg`) : la grille devient entièrement `physicsModel`, en gardant le mélange des quatre voitures.
- Ne pas toucher aux lignes de sort `supprimé` ni aux causes `ITireForceModel` : prompts 03 et 06.
- Scénarios d'itération : `RG_ONLY` = les fragments des lignes traitées, puis `Empreinte du mode nouveau` (inchangée). Contrôle final : refaire l'épreuve temporaire du prompt 01 (exception si `PhysicsModel` absent) avec ces seuls fragments : aucun échec ; retirer la modification.
- Critère de sortie : colonne « fait » remplie pour chaque ligne traitée ; liste des seuils réajustés (avant → après) dans le compte rendu.

# Prompt 01 — Glissement des gouttes (modèle)

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-gouttes.md](contrat-gouttes.md).

- Objectif : coder dans `WindscreenWater` la surcharge de `Step`, les specs et les lois du contrat. Seul le modèle est touché : ni client, ni shader.
- Fichiers de départ :
  - `src/RacingGame.Physics/Presentation/WindscreenWater.cs` (149 lignes, à lire en entier ; `Step` ~l. 70-128) ;
  - `src/RacingGame.Physics.Headless/WindscreenScenarios.cs` (helpers `Require`, `Dt`, `Level` l. 1-30) ;
  - `src/RacingGame.Physics.Headless/Program.cs` l. 435 (`Run("pare-brise mouillé : …", WindscreenScenarios.Verify)`).
- Scénario : ajouter `WindscreenScenarios.VerifyDrops()` et l'inscrire juste après la l. 435 avec `Run("pare-brise : glissement des gouttes (vitesse, vent, mouvements de la caisse)", WindscreenScenarios.VerifyDrops);`.
  - Chaque cas fait tourner un `WindscreenWater` neuf, un balai, angle fixe 0, course 0 à 1,2 rad, 20 mm/h, 4 s à `Dt`.
  - Air et force spécifique (repère de la caisse) des cas, avec ce qu'il faut vérifier :
    - arrêt : air 0, force (0, 0, 9,81) ; `DropVelocityGlass.Y` < −0,03 et `SmallDropVelocityGlass` = 0 ;
    - freinage à 1 g : force (−9,81, 0, 9,81) ; descente plus de 3 fois plus rapide qu'à l'arrêt ;
    - virage à gauche à 1,5 g : force (0, 14,7, 9,81) ; `DropVelocityGlass.X` > 0,1 ;
    - vent latéral : air (−40, −10, 0) ; `DropVelocityGlass.X` > 0,05 ;
    - 10 m/s : air (−10, 0, 0) ;
    - 50 m/s : air (−50, 0, 0) ; `SmallDropVelocityGlass.Length()` > 0,1 et `DropOffsetGlass.Y` (montée) plus grand qu'à 10 m/s ;
    - entrées NaN : aucune sortie non finie ;
    - après `Reset` : vitesses et déplacements nuls.
  - Ajouter au contrôle d'allocation existant (fin de `Verify`) une boucle sur la nouvelle surcharge.
- Scénarios d'itération : `RG_ONLY="pare-brise"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : les deux scénarios « pare-brise » passent, `Verify` est inchangé à part le contrôle d'allocation, le headless complet est vert.
- Acquis à proposer : noms exacts des membres ajoutés, et vitesses mesurées dans les cas arrêt, freinage et 50 m/s.

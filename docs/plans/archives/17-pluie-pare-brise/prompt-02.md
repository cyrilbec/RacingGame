# Prompt 02 — Eau poussée par les balais (modèle)

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-balais.md](contrat-balais.md).

- Objectif : coder dans `WindscreenWater` la charge de la lame, le dépôt en fin de course, le temps depuis le passage et le remplissage par l'écoulement, comme le dit le contrat. Seul le modèle est touché.
- Fichiers de départ :
  - `src/RacingGame.Physics/Presentation/WindscreenWater.cs` : boucle des balais dans `Step` (`for (int b = 0; b < _bladeCount; b++)`), calcul de `_unswept`, `Reset` ; les membres du prompt 01 sont dans « Acquis ».
  - `src/RacingGame.Physics.Headless/WindscreenScenarios.cs` et `Program.cs` (lignes `Run("pare-brise …")`).
- Scénario : ajouter `WindscreenScenarios.VerifyBlades()`, inscrit après `VerifyDrops` avec `Run("pare-brise : eau poussée par les balais (charge, dépôt, traces, remplissage)", WindscreenScenarios.VerifyBlades);`.
  - Préparation : un balai, course 0 à 1,2 rad, 20 mm/h, 30 s de pluie à angle 0 (`Dt` = 1/400). Ensuite, angle de 0 à 1,2 en 0,5 s, puis de 1,2 à 0 en 0,5 s. Air nul.
  - À vérifier :
    - `BladeLoad(0)` > 0,3 à mi-course aller ;
    - au premier pas retour, `BladeLoad(0)` < 0,05, `EdgeWater(0, true)` > 0,2 et `BladeDirection(0)` = −1 ;
    - `SinceWipe(0)` < 0,6 sur tous les secteurs à la fin du retour, et > 1 sur tous après 1 s de plus à l'arrêt ;
    - remplissage : après un seul aller (0 à 1,2), la couverture moyenne des secteurs 2 s plus tard est plus grande sous une force spécifique de freinage (−9,81, 0, 9,81) qu'au repos (0, 0, 9,81) ;
    - `EdgeWater` < 0,05 après 30 s sans balayage ;
    - le contrôle d'allocation couvre les nouvelles lectures.
- Les contrôles existants de `Verify` (en particulier balais rapides < 0,3 et balais arrêtés > 0,8) doivent rester verts sans changer leurs seuils. S'ils échouent, signaler l'écart de mesure dans le compte rendu.
- Scénarios d'itération : `RG_ONLY="pare-brise"` ; fin de prompt : headless complet.
- Critère de sortie : les trois scénarios « pare-brise » passent et le headless complet est vert.
- Acquis à proposer : noms exacts des lectures, et charge mesurée à mi-course.

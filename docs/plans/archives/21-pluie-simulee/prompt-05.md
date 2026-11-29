# Prompt 05 — Branchement du rendu simulé

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-rendu.md](contrat-rendu.md).

- Objectif : remplacer le rendu analytique par la carte de hauteur des gouttes et la texture du film (vide pour l'instant), sans repli. Premier incrément visible en jeu : gouttes qui arrivent, s'accrochent, les grosses glissent.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/WindscreenRain.cs` (`Create` l. 57-88, `ConfigureBlades` l. 90-106, lectures de vérification l. 108-117, `Step` l. 136-143, `Push` l. 145-198) ; nouveau `src/RacingGame.Client/Vehicle/WindscreenDropRaster.cs` (`SubViewport`, `MultiMesh`, film, envois ; ajouté sous le nœud `model`) ; `VehicleView.Cockpit.cs` (`DriveWindscreen`, l. 88-121) ; `tools/verify_rain_render.gd` (l. 92-130, `coherent`) ; shaders du prompt 01.
- À faire : repère vitre et balais du contrat rendu ; `WindscreenWater` construit avec `WindscreenGlass` et `WindscreenDropSpecs` (`Capacity` et `TexW` des « Acquis » du prompt 01) ; `Step` avec force spécifique ; calque `WindscreenGlass.gdshader` posé quand la vitre est mouillée, retiré et `SubViewport` désactivé quand elle est sèche (`Count` = 0 et film < 1e-9 m³) ; zéro allocation managée par image (tableaux préalloués). Supprimer `WindscreenRain.gdshader` et ses uniformes ; mettre à jour `docs/portage-moteur.md` § 2.6 (table des uniformes du nouveau shader).
- Vérification Godot : `verify_rain_render.gd` adapté (contrat rendu : `drops == instances`, surcoût GPU ≤ 1,0 ms) ; les contrôles de couverture du modèle par secteurs (`model_swept`, `model_unswept`) restent.
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=pare-brise` ; puis le seul script Godot `verify_rain_render.gd` (exception du plan) ; fin de prompt : headless complet.
- Critère de sortie : `verify_rain_render.gd` `PASS` avec la ligne `INFO  Pare-brise simulé` ; capture `artifacts/pluie/pare-brise-arrete.png` montrant des gouttes ; aucun nouvel échec headless. Essai en jeu à lister : Porsche, vue intérieure, pluie forte, à l'arrêt puis à 50 km/h.

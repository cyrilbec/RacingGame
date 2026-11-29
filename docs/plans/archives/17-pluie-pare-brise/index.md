# Chantier « pluie-pare-brise » — index

Orchestrateur : Haiku, thinking low

Objectif : les gouttes du pare-brise glissent selon la vitesse, le vent et les mouvements de la caisse, et les balais poussent l'eau (bord net, bourrelet, dépôt en fin de course, traces, remplissage), sans coût notable.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 17-pluie-pare-brise

## Règles communes

- Branche `feature/pluie-pare-brise`, tirée de `main` à jour avant le prompt 01.
- `WindscreenWater` reste pur (sans Godot), sans allocation par pas ; les surcharges et membres existants gardent leur comportement. Les contrôles existants de `WindscreenScenarios.Verify` ne changent pas.
- Ne lire que les fichiers et lignes cités par le prompt et ses contrats ; les formules et valeurs des contrats sont à recopier, pas à recalculer.
- Validation : exception à `AGENTS.md` ; ce plan : `RG_ONLY="pare-brise"` puis headless complet à chaque prompt. Le prompt 04 lance aussi `./tools/verify-quick.ps1` complet (seul Godot compile le shader) ; le prompt 05, la validation finale.

## Contrats figés

- [contrat-gouttes.md](contrat-gouttes.md) : specs, surcharge de `Step` et lois de glissement des deux tailles de gouttes.
- [contrat-balais.md](contrat-balais.md) : eau portée par la lame, dépôt en fin de course, temps depuis le passage, remplissage.
- [contrat-shader.md](contrat-shader.md) : uniformes du shader, alimentation côté client, rendu attendu.

## Acquis

- Prompt 01 : WindscreenWaterSpecs.InclinationRad/PinningMps2/MobilitySeconds/MaxDropSpeedMps ; surcharge Step(dt, rain, air, specificForce, angles, sweepMin, sweepMax, spray) ; lectures DropVelocityGlass, SmallDropVelocityGlass, DropOffsetGlass, SmallDropOffsetGlass, RenewPhase.
- Prompt 01 : WindscreenScenarios.VerifyDrops inscrit dans Program.cs ; FlowDirectionGlass dérivé de la vitesse des grosses gouttes.
- Prompt 02 : lectures WindscreenWater SinceWipe(int), BladeLoad(int), BladeDirection(int), EdgeWater(int blade, bool maxSide) ; scénario VerifyBlades inscrit après VerifyDrops ; helper FillAfterSweep.
- Prompt 03 : uniformes poussés par WindscreenRain.Push (big/small_offset, big/small_velocity, renew_phase, blade_*, edge_water, since_wipe) ; time_s et flow supprimés.
- Prompt 03 : WindscreenRain.Step(dt, air, specificForce) ; VehicleView.SetWind(Vector3) ; InclinationRad réglé par la pente des bornes.
- Prompt 04 : shader à une boucle sur les balais, 2 lectures de screen_tex, aucun discard ajouté ; bord net, bourrelet, dépôt, traces et coupe calculés dans fragment.
- Prompt 04 : big_velocity et small_velocity sont en cellules par unité de temps (drop_layer reçoit des coordonnées décalées et divisées par la cellule).

## Prompts

- [Prompt 01 — Glissement des gouttes (modèle)](prompt-01.md) — Fait (non validé : tests différés à la demande)
- [Prompt 02 — Eau poussée par les balais (modèle)](prompt-02.md) — Fait (non validé : tests différés à la demande) — dépend de 01
- [Prompt 03 — Branchement client et uniformes](prompt-03.md) — Fait (non validé : tests différés à la demande) — dépend de 02
- [Prompt 04 — Shader : glissement, traînées, balais](prompt-04.md) — Fait (non validé : shader non compilé, tests différés à la demande) — dépend de 03
- [Prompt 05 — Finalisation](prompt-05.md) — Bloqué (échec : archivage refusé, « Permission denied » sur git mv ; docs faites) — dépend de 04

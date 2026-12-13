# Contrat — option « barrières de pneus déformables »

Lu par le prompt 04. Modèle : option `simulation.tracksidePhysics` du plan 113 (archive `docs/plans/archives/113-collisions-bord-de-piste/contrat-option.md`), déjà codée.

- Identifiant : `simulation.tireBarriers`, groupe `simulation`, libellé « Barrières de pneus déformables », `OptionKind.Toggle`, `OptionApply.NextStart`, déclarée dans `OptionCatalog.Simulation.cs` juste après `simulation.tracksidePhysics`.
- Stockage : `SimulationSettings.TireBarriers` (`bool`, défaut `true`) dans `src/RacingGame.Frontend/Settings/SimulationSettings.cs` ; fichier ou champ absent = `true`.
- Écriture : `ControlsService.SetTireBarriers(bool)` sur le modèle de `ControlsService.SetTracksidePhysics(bool)`.
- Transport : même chemin que `TracksidePhysics` jusqu'au chargement de la spéciale (champ ou paramètre voisin, jamais d'état statique), puis `TireBarrierManifest.Load(..., includeTireBarriers)`.
- Effet, option coupée : les objets du manifeste dont le profil a la famille `tireBarrier` sont ignorés comme s'ils n'étaient pas dans le fichier : leurs `replaceObstacles` restent intacts (pas de découpe, pas de butée ajoutée), aucune définition de barrière (`ConfigureTireBarriers([])`), aucun diagnostic. Objets `mobile` et `rigid` inchangés. `simulation.tracksidePhysics` coupée l'emporte (rien n'est chargé).
- Garantie : scénario `TireBarrierOptionOff` (nouveau, `src/RacingGame.Physics.Headless/TireBarrierOptionScenarios.cs`) : Sebring option coupée contre Sebring chargé d'un manifeste en mémoire dont on a retiré les objets `tireBarrier` (texte JSON filtré dans le scénario, `sourcesSha256` inchangé) ; même impact que `ChocPneus` à 27,78 m/s ; empreintes `BitHasher` égales sur 2 000 pas.
- `OptionsScenarios.ExpectedIds` (`src/RacingGame.Physics.Headless/OptionsScenarios.cs:~23`) contient `simulation.tireBarriers`.
- Documentation : `docs/ARCHITECTURE.md`, procédure « Ajouter une option » (~163) suivie ; pas de nouvelle règle.

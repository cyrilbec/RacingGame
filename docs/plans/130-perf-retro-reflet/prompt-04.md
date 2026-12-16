# Prompt 04 — Godot : sonde de carrosserie au rythme du planning

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section B), [contrat-preuves.md](contrat-preuves.md).

- Objectif : la sonde est relancée à sa création puis seulement sur `ProbeDue`, par la technique du verdict du prompt 02 (ligne « Acquis » : `T0` ou `T1`), sans écriture de propriété par image.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleView.Cockpit.cs` (`CreateReflectionProbe`, `UpdateBodyProbe`, `_bodyProbeFrame`, `BodyProbeInterval`), `src/clients/RacingGame.Client.Godot/Assembly/RenderScheduleState.cs`, `src/clients/RacingGame.Client.Godot/Assembly/RenderQualitySettings.cs` (`BodyProbeDistance`, `BodyProbeLodThreshold`), `tests/godot/verify_mirror_schedule.gd` (créé au prompt 03), `tools/test.ps1`.
- Test d'abord : étendre `verify_mirror_schedule.gd` : après les 120 images, lire `ProbeState()` (clés `refreshes`, `frames`) et vérifier : sonde 0 : `refreshes` = 1 ; sonde 1 : `refreshes` = `frames` plus ou moins 1 ; sonde 2 : `frames / 2` plus ou moins 2 ; sonde 6 : `frames / 6` plus ou moins 2. Ajouter `VehicleView.ProbeState()` (compteurs seuls) et le cas `2 0` dans `tools/test.ps1` ; les cas `1 1`, `2 6`, `3 2` du prompt 03 couvrent les autres. Ce test passe déjà si le planning du 128 est respecté : garde-fou (preuve 5). Cas falsifiable (preuve 15) : poser d'abord `idle_writes` dans le code de la base (incrémenté à chaque écriture de `UpdateMode` hors image due), vérifier que `idle_writes` = 0 échoue (> 0), puis corriger.
- Implémenter la section B : `_probePending`, relance sur `ProbeDue`, technique `T0` ou `T1`, suppression de `_bodyProbeFrame` et de `BodyProbeInterval` s'il reste lu (il disparaît déjà peut-être avec le 128 : vérifier par grep). `RenderQualitySettings.BodyProbeDistance` et `BodyProbeLodThreshold` ne changent pas.
- Si le verdict est `T0`, le comportement visible ne change pas : le prompt n'ajoute alors que `ProbeState`, le test et la suppression des écritures par image.
- Contrôle : `./tools/test.ps1 -Palier unit,architecture` ; `./tools/test.ps1 -Palier godot -Only verify_mirror_schedule` (une instance Godot). Preuves 5 et 15. Le coût mesuré est prouvé au prompt 07.
- Une phrase dans la doc client Godot (même section que le prompt 03) : relance de la sonde par `ProbeDue`, technique retenue.

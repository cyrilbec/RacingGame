# Prompt 03 — Rendu des émissions dans Godot

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-publication.md](contrat-publication.md).

- **Résultat attendu** : fumée, vapeur, gerbe, poussière et projections affichées par roue à partir des seules masses publiées. `WheelDust` et la requête de surface du client disparaissent.
- **Fichiers** : nouveau `Client/Vehicle/VehicleTireEmissions.cs`, un `IVehicleVisualExtension` ([contrat](../../../src/RacingGame.Client/Vehicle/IVehicleVisualExtension.cs)) : émetteurs créés dans `AttachWheel`, différence des compteurs dans `Present`, références remises à zéro dans `Reset`, enregistré dans `VehicleView._Ready`. Supprimés : `Client/Vehicle/WheelDust.cs`, le bloc `dustWeight` et le paramètre `dust` de `VehicleView.Wheels.cs`, et `VehicleView._track` s'il n'a plus de lecteur. La logique de conversion (reste, `n`, plafond, remise de référence) est une classe pure sans Godot, testée en headless dans `PresentationScenarios.cs`.
- **Contrôle Godot** : nouveau `tools/verify_tire_emissions.gd` lancé par `verify.ps1` et indexé dans `tools/README.md`. Il vérifie : quatre roues équipées ; aucune particule à l'arrêt ni en roulage sur bitume sec ; particules de fumée à l'avant pendant un blocage scripté ; aucune émission au premier rendu après un reset.
- **Sortie** : dernier prompt du plan, seul à valider : `dotnet build src/RacingGame.Client -c Debug`, puis `./tools/verify-quick.ps1` complet (Godot indisponible : `-HeadlessOnly` et le signaler). Docs : `src/RacingGame.Client` (README ou section rendu concernée), `docs/ARCHITECTURE.md` (puce « Émissions des pneus » complétée côté client). Fin de plan selon `docs/plans/README.md`. Essais en jeu à lister pour l'utilisateur : blocage, burnout, mouillé, sortie dans le gravier ; réglage des `m_p` si la densité visuelle ne convient pas.

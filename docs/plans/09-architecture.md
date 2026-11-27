# Chantier « architecture » — découpage du solveur et du client

Orchestrateur : Sonnet, thinking medium

## Objectif

L'architecture des projets est saine : aucune dépendance circulaire, Godot confiné au client, contrat du solveur minimal (`IVehicleSimulation`). La dette est à l'intérieur des projets :

- `VehicleSimulator` fait tout : environ 3 400 lignes en 15 fichiers `partial` et environ 124 champs d'état partagés. Le découpage en fichiers ne sépare pas les responsabilités : aucun sous-système n'est testable ni remplaçable seul.
- Des valeurs par défaut sont dupliquées : couples de freinage `?? 760f` / `?? 560f` à quatre endroits (client et solveur), seuils d'alarme `112f` / `145f` recopiés dans le client alors que `VehicleSystemSpecs` les définit déjà ; le client recalcule la répartition de freinage.
- Trois classes du client sont trop grosses : `ControlsHost` (992 lignes, 64 champs), `VehicleView` (842 lignes), `RacingGameRoot` (515 lignes, 34 champs).
- `docs/ARCHITECTURE.md` ne suit plus le code : la référence `Physics.Headless → AI` manque au tableau et au diagramme, `AI` est absent du diagramme.

Résultat attendu : **comportement identique au bit près** pour tous les véhicules et fréquences, aucune allocation supplémentaire par pas, API publique de `VehicleSimulator` inchangée, sous-systèmes extraits dans des classes qui possèdent leur état.

## Faits établis (2026-11-27)

Champs de `VehicleSimulator` par fichier et lectures depuis un autre fichier `partial` :

| Fichier | Lignes | Champs | Lus ailleurs |
|---|---|---|---|
| `VehicleSimulator.cs` (cœur) | 584 | 36 | 30 (roues, pneus, suspension) |
| `Tires` | 471 | 6 | 5 |
| `Aerodynamics` | 354 | 9 | 4 (cœur, `Contract`) |
| `Chassis` | 310 | 0 | — |
| `Drivetrain` | 300 | 10 | 1 |
| `Suspension` | 217 | 3 | 3 |
| `DriverAids` | 198 | 11 | 5 (`_tractionTorqueFraction` lu par `Engine`, `SteeringCues`, `Systems`) |
| `Engine` | 189 | 11 | 4 |
| `SteeringCues` | 181 | 10 | 0 |
| `Shifting` | 163 | 8 | 4 (vers `Drivetrain`, `Engine`) |
| `Systems` | 162 | 8 | 3 (`_fuelKg` lu par `Fuel`) |
| `Steering` | 137 | 8 | 5 |
| `Fuel` | 78 | 4 | 0 |

Des sous-systèmes sont déjà des objets (`_engineDynamics`, `_engineLimiter`, `_pitCap`, `_chassis`, `_bodyResponse`) : le chantier prolonge cette direction.

Conflits avec les plans actifs : le plan [07](07-ffb-physique-pure.md) réécrit `VehicleSimulator.SteeringCues.cs`, le plan [08](08-cinematique-suspension.md) modifie `VehicleSimulator.Steering.cs` et la suspension. Ce chantier ne touche donc ni aux indices de direction, ni à la direction, ni à la suspension, ni aux pneus (voir « Suite »). Le plan [04](04-mercedes-amg-gt3.md) touche le client (`RacingGameRoot`, véhicules) : rebaser avant les prompts 07 et 08.

## Règles communes (à inclure dans chaque prompt)

- Branche `feature/architecture` créée depuis `main`. Commit à la fin de chaque prompt, chemins explicites.
- **Refactorisation pure** : l'empreinte du solveur (prompt 01) reste identique pour chaque véhicule, manœuvre et fréquence. Ne jamais régénérer la référence pendant ce chantier. Une empreinte différente est un bogue du prompt en cours, pas un changement de comportement.
- Garder l'ordre exact des opérations flottantes : déplacer le code, ne pas le réécrire ni « simplifier » une formule, ne pas regrouper des termes, ne pas changer `float` en `double` ni l'inverse.
- Aucune allocation par pas : les composants sont des `sealed class` créées au `Reset` ou à la construction, tableaux préalloués, pas d'interface ni de méthode virtuelle dans le chemin de `Step`, pas de LINQ ni de fermeture.
- API publique de `VehicleSimulator` (`IVehicleSimulation`, `IPhysicsTelemetrySource`, méthodes et propriétés publiques) inchangée. Les composants sont `internal` à `RacingGame.Physics`.
- Validation : `$env:RG_ONLY="Empreinte"` pendant l'itération, puis `./tools/verify-quick.ps1 -HeadlessOnly` en fin de prompt.
- Mettre à jour dans le même commit `src/RacingGame.Physics/README.md` (organisation du solveur) et, si une frontière change, `docs/ARCHITECTURE.md`.
- Compte rendu : fichiers, lignes retirées de `VehicleSimulator*`, empreintes identiques (oui/non), allocations par pas avant/après.

## Contrats

### Empreinte du solveur (prompt 01)

- Scénario `SolverFingerprintScenarios` dans `RacingGame.Physics.Headless`, libellés commençant par « Empreinte ».
- Pour chaque véhicule de `src/RacingGame.Client/vehicles` et chaque fréquence 400 et 1 000 Hz, une suite de manœuvres scriptées en boucle ouverte, entrées reproductibles, qui exerce tous les sous-systèmes : départ arrêté et passages montants, rétrogradages, freinage fort (ABS), accélération en virage (antipatinage), virage à la limite, haute vitesse (aéro), limiteur de stand, consommation de carburant, contact de barrière, arrêt et redémarrage du moteur si le véhicule le permet.
- À chaque pas, hacher en SHA-256 les bits (`BitConverter.SingleToInt32Bits`, `DoubleToInt64Bits`) de tout `VehicleFrame` (état, présentation, sortie FFB, télémétrie de passage de rapport) et de `PhysicsTelemetry` lue par `IPhysicsTelemetrySource`, dans un ordre de champs fixe écrit à la main (pas de réflexion).
- Référence versionnée : `src/RacingGame.Physics.Headless/fingerprints/solver.json` (véhicule, fréquence, manœuvre → empreinte, nombre de pas). Option `--update-fingerprints` pour la régénérer, réservée aux changements de comportement voulus hors de ce chantier, et documentée comme telle.
- Le scénario mesure aussi les octets alloués par pas (`GC.GetAllocatedBytesForCurrentThread` autour de la boucle de `Step`, après une mise en route) et le temps par pas ; il échoue si les allocations dépassent la valeur de référence enregistrée dans le même fichier.
- Limite connue : l'empreinte dépend du runtime .NET et du processeur. Si elle diffère sur une autre machine sans changement de code, comparer avant et après sur la même machine avec `git stash`.

### Composants du solveur (prompts 03 à 06)

- Dossier `src/RacingGame.Physics/Simulation/`, espace de noms `RacingGame.Physics` (pas de nouveau `using` chez les appelants).
- Un composant possède ses champs d'état, expose `Reset(...)` et ses méthodes de pas avec des entrées explicites (paramètres ou `in` struct) et des sorties en propriétés en lecture seule. Il ne référence pas `VehicleSimulator`.
- `VehicleSimulator` reste l'orchestrateur : il appelle les composants dans l'ordre actuel et leur passe ce dont ils ont besoin. Le fichier `partial` correspondant disparaît ou ne garde que l'orchestration.

## Prompt 01 — Empreinte du solveur au bit près — À faire

Modèle : Sonnet, thinking medium

Écrire `SolverFingerprintScenarios` selon le contrat, enregistrer la référence sur l'état actuel de `main`, l'ajouter à `Program.cs` et à `src/RacingGame.Physics.Headless/README.md` (tableau des scénarios, option `--update-fingerprints`). Vérifier la sensibilité : une perturbation volontaire de 1 ulp sur un paramètre de manœuvre change l'empreinte (puis l'annuler). Vérifier la reproductibilité : deux exécutions de suite donnent la même empreinte. Rapporter le nombre de pas couverts, le temps d'exécution et les allocations par pas.

## Prompt 02 — Valeurs par défaut uniques et documentation alignée — À faire

Modèle : Haiku, thinking low

Sans changement de comportement (empreinte identique) :

- Exposer dans `RacingGame.Physics` les valeurs par défaut des couples de freinage (une seule définition, par exemple propriétés calculées sur `VehicleSpecs`) et la répartition de freinage par défaut ; remplacer les quatre `?? 760f` / `?? 560f` (`RacingGameRoot.cs`, `VehicleSimulator.Cockpit.cs`, deux dans `VehicleSimulator.DriverAids.cs`).
- Dans `RacingGameRoot`, ne plus recopier `112f` / `145f` ni `60f` (limiteur de stand) : lire les défauts de `VehicleSystemSpecs` et de la spécification du limiteur, ou les exposer s'ils manquent.
- Déplacer `[assembly: InternalsVisibleTo("RacingGame.Physics.Headless")]` de `BrushTireDeformation.cs` vers `RacingGame.Physics.csproj` (`<InternalsVisibleTo Include=... />`).
- `docs/ARCHITECTURE.md` : ajouter `AI` au tableau des dépendances de `Physics.Headless` et au diagramme (`AI --> Session`, `Headless --> AI`).

## Prompt 03 — Systèmes du véhicule : carburant, thermique, trappe — À faire

Modèle : Sonnet, thinking medium

Extraire `Fuel` et `Systems` (carburant, températures d'eau et d'huile, trappe de carburant, `_pitCap`) dans un composant `VehicleSystemsModel`. `_fuelKg` devient une propriété du composant. Les lectures depuis `Engine` et le cœur passent par ses propriétés. Point de vigilance : `_steeringReferenceCompression` (direction) et `_localWheelOffsets` (cœur) sont lus par `Fuel` : les passer en paramètre, ne pas les déplacer.

## Prompt 04 — Groupe motopropulseur : moteur, boîte, transmission — À faire

Modèle : Sonnet, thinking medium

Extraire `Engine`, `Shifting` et `Drivetrain` dans un composant `PowertrainModel` qui englobe `_engineDynamics` et `_engineLimiter`. États partagés aujourd'hui (`_engagedGear`, `_shiftTargetGear`, `_shiftPhase`, `_engineRunning`, `_previousWheelDriveTorques`) : internes au composant, exposés en lecture au cœur et à `Systems`. Les vitesses angulaires des roues et l'inertie (`_wheelAngularSpeed`, `_wheelInertiaKgM2`) restent au cœur et sont passées en paramètre. Si l'extraction en un seul composant dépasse environ 500 lignes, séparer la boîte (`GearboxModel`) du moteur.

## Prompt 05 — Aides à la conduite : ABS et antipatinage — À faire

Modèle : Sonnet, thinking medium

Extraire `DriverAids` dans `DriverAidsModel`. `_tractionTorqueFraction`, `_absPressure` et les états de cycle ABS deviennent des propriétés en lecture. `VehicleSimulator.SteeringCues.cs` ne change que pour lire ces propriétés (modification minimale, en raison du plan 07). Utiliser les défauts de freinage introduits au prompt 02.

## Prompt 06 — Aérodynamique — À faire

Modèle : Sonnet, thinking medium

Extraire `Aerodynamics` dans `AerodynamicsModel` (atmosphère, ouvertures, télémétrie aéro, accélération latérale précédente). `_atmosphere` est lu par `Contract` et les autres par le cœur : propriétés en lecture. `_chassis` reste au cœur et est passé en paramètre.

## Prompt 07 — ControlsHost : réglages de cockpit et commande testable — À faire

Modèle : Sonnet, thinking medium

Résultat attendu : `ControlsHost` sous 500 lignes, comportement en jeu inchangé.

- Extraire les réglages de cockpit et de caméra (`AdjustCockpit`, `AdjustSeat`, `AdjustFov`, `SetInteriorFov`, `ResetFov`, `SetViewMotion`, rétroviseurs, `CommitCameraChange`, `MarkCameraDirty`, `FlushCamera`) dans une classe du client dédiée.
- Déplacer la logique pure de construction de la commande (`PublishDriving`, `GatePedals`, grilles et rapports maintenus : `HeldGears`, `IsHeldGate`, `HeldGateActions`, `BlockHeld`, `MatchesGate`) vers `RacingGame.Controls` si elle ne dépend pas de Godot, avec des scénarios headless dans `ControlsScenarios` qui couvrent le comportement actuel (verrous de grille, pédales bloquées à la prise de focus, rapports maintenus).
- Vérifications Godot : `tools/verify_controls_ui.gd`, `verify_controls_simulator.gd`, `verify_free_camera.gd`, `verify_center_mirror.gd`. Mettre à jour `src/RacingGame.Client/controls.md` et `src/RacingGame.Controls/README.md`.
- Essais en jeu : volant et pédalier, boîte en H, réglages du siège et des rétroviseurs.

## Prompt 08 — RacingGameRoot et VehicleView : assemblage — À faire

Modèle : Sonnet, thinking medium

Rebaser d'abord sur le plan 04 s'il a été fusionné.

- `RacingGameRoot` : extraire le chargement du véhicule et la configuration du tableau de bord (méthodes privées autour de la ligne 400) et le pipeline audio (`LoadStudioBank`, `ResolveBank`) dans des classes d'assemblage du client ; `_Ready` et `_Process` ne gardent que l'ordre des étapes. Conserver la règle de `docs/ARCHITECTURE.md` : sortie du jeu sur toute exception de chargement, scène à moitié construite libérée.
- `VehicleView` : séparer par responsabilité visible (roues et déformation, tableau de bord, éléments mobiles du cockpit) sans changer le rendu.
- Vérifications Godot : `verify_dashboard_display.gd`, `verify_dashboard_leds.gd`, `verify_tire_deformation.gd`, `verify_wiper.gd`, `verify_stage_replay.gd`. Mettre à jour « Couplages à surveiller » de `docs/ARCHITECTURE.md`.
- Essais en jeu : chargement de la Porsche à Imola, vue intérieure (tableau de bord, essuie-glaces, rétroviseurs), son moteur FMOD.

## Prompt 09 — Bilan, validation complète et archivage — À faire

Modèle : Haiku, thinking low

`./tools/verify-quick.ps1` complet. Section « Bilan » en tête de ce plan : lignes de `VehicleSimulator*` avant/après, composants créés, allocations et temps par pas avant/après, empreintes identiques. Mettre à jour `docs/ARCHITECTURE.md` (organisation interne du solveur, renvoi vers `src/RacingGame.Physics/README.md`). Archiver le plan avec `git mv` vers `archives/` et corriger les liens.

## Décisions

- **Pas de renommage de `RacingGame.Physics`.** Le projet contient aussi des dynamiques de présentation (`Presentation/`), le tableau de bord et `TripleBuffer` ; il joue le rôle de noyau déterministe. Le renommage touche tous les `using` et les références sans gain fonctionnel. Documenter ce rôle dans `src/RacingGame.Physics/README.md` au prompt 09.
- **`FreeCameraRig` reste dans `RacingGame.Controls`** : sans dépendance à Godot, il est vérifié par `ControlsScenarios` en headless.
- **Pas de framework de test.** Le runner headless et `RG_ONLY` restent l'outil de validation.

## Suite (hors de ce chantier)

Après les plans 07 et 08 : extraire les indices de direction (`SteeringCues`), la direction, la suspension et les pneus, puis regrouper l'état par roue du cœur (`_wheelAngularSpeed`, `_suspensionCompression`, glissements, saturation) dans un état de roue. Ces parties concentrent la plupart des lectures croisées (30 des 36 champs du cœur) : à planifier une fois l'empreinte du prompt 01 en place.

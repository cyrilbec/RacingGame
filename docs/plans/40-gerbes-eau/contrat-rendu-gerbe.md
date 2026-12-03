# Contrat — rendu Godot de la gerbe

Le client applique `FrameView.SprayCars`, `SprayPuffs`, `SprayPuffCount` ; il ne calcule aucune masse. Repère moteur Godot ; `forward` = −Z local de la caisse.

## Nœud

- `src/RacingGame.Client/Gameplay/SprayView.cs` (`Node3D`, un seul pour toutes les voitures), créé et alimenté comme `RainParticles` (`RacingGameRoot.cs` ~160, `RacingGameRoot.Presentation.cs` ~46). Positions des roues : API de lecture ajoutée à `VehicleView` (joueur) et `OpponentVehicleView` (adversaires) : `Vector3 WheelContactPosition(int wheel)` = centre de roue − rayon le long de l'axe vertical de la caisse.
- Trois émetteurs partagés, `LocalCoords = false`, sans ombre, maillage et matériau de `_puffMesh` (`VehicleTireEmissions.cs` ~71) : `SprayBow` (Amount 3000, durée 0,6 s), `SprayJet` (Amount 4000, durée 0,5 s) ; gravité (0, −9,8, 0).
- Nuage : `MultiMeshInstance3D` de `MaxSprayPuffs` quads en billboard, non éclairé, transparence alpha, `ProximityFade` 1 m ; couleur par instance.

## Particules d'étrave et de jet

- Par voiture et par roue, accumulateur de masse : `+= débit·dt` ; nombre émis = `floor(acc / m_p)`, `m_p` = 0,5 kg (étrave) et 0,3 kg (jet) ; plafond 64 par émetteur et par image (excédent perdu, comme `EmissionParticleBudget`). Voitures à plus de 80 m de la caméra : rien émis, accumulateur remis à 0.
- `V` = `SprayCarView.Velocity`, `s = |V|`, `side` = ± axe latéral de la caisse (roue gauche +, droite −).
- Étrave (roues avant seulement ; une roue arrière avec débit d'étrave l'émet aussi) : origine `contact + forward·0,9·R + side·0,15` ; vitesse `0,3·V + side·(2 + 0,15·s) + up·(1 + 0,05·s)` ; jitter ±15 %.
- Jet : origine `contact − forward·0,4·R + up·0,6·R` ; vitesse `0,85·V + up·0,08·s` ; jitter ±15 %.

## Nuage

- Instance `k < SprayPuffCount` : position `Position`, échelle `2,5·RadiusMeters`, couleur (0,85, 0,88, 0,92), alpha `(1 − e^(−OpticalDepth))·0,8`, atténué linéairement de 1 à 0 entre 100 et 150 m de la caméra ; instances au-delà de `SprayPuffCount` : alpha 0 (`VisibleInstanceCount`).

## Remplacement

- L'émetteur `TireSpray` de `VehicleTireEmissions` (et son `SprayBudget`) est retiré ; `EquippedWheels` ne le compte plus. Vapeur, fumée, poussière inchangées.
- Vérification : propriété `SprayView.VisiblePuffs` (= instances visibles) et `SprayView.EmittedCount` ; `tools/verify_tire_emissions.gd` contrôle que `SprayView` existe et que `VisiblePuffs == 0` au sec.

# Prompt 02 — Sol meuble : enfoncement, compactage, bulldozing, fond plat

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-types.md](contrat-types.md), [contrat-catalogue.md](contrat-catalogue.md).

Fichier principal : `src/RacingGame.Physics/VehicleSimulator.Soil.cs`. `ComputeTireForces` et le contact de roue n'ont qu'un point d'appel chacun.

1. **Enfoncement par roue** `_sinkageMeters[wheel]`. La pression de contact vaut p = Fz / (b · L) (largeur et longueur d'empreinte tirées du modèle de pneu ; à défaut, p ≈ pression de gonflage). L'enfoncement d'équilibre suit Bekker, z_eq = (p / (k_c/b + k_φ))^(1/n). Il est réduit par la vitesse, z_eq / (1 + v / SpeedReliefMps), augmenté par le glissement, × (1 + SlipSinkageGain · |κ|), et borné par `LayerDepthMeters`. z suit z_eq avec `SinkTimeConstantSeconds`. Hors sol meuble, z revient à 0 en 0,1 s environ. Chaque grandeur est pondérée par les poids du patch (transitions).
2. **Hauteur de contact** : la roue repose z plus bas que la surface interrogée. La caisse descend, et les points de contact du châssis (`VehicleSpecs`, contact caisse-terrain dans `VehicleSimulator.Chassis.cs`) touchent le sol meuble. Le frottement du fond plat vaut alors `ChassisFriction` sur cette surface : c'est l'échouage.
3. **Résistance de compactage** R_c = b · (k_c/b + k_φ) · z^(n+1) / (n+1), opposée à la vitesse de roulement.
4. **Bulldozing** : une force de poussée passive du sol ∝ `BulldozingCoefficient` · ρ · g · b · z² est opposée à la vitesse du point de contact, en longitudinal et en latéral. Elle est appliquée au niveau du sol, ce qui crée un couple de roulis : une glisse latérale dans le gravier peut faire basculer la voiture. Une roue bloquée qui avance pousse un bourrelet ; ce mécanisme remplace l'ancien « digging ».
5. Les forces 3 et 4 sont ajoutées **après** `ClampGrip` : elles ne dépendent pas de l'adhérence du pneu. Retirer `RollingResistance` et `LateralPlowDrag` de la voie hors piste, et supprimer les champs devenus inutiles de `SurfacePhysicsProfile`.
6. Télémétrie par roue : `SinkageMeters`, `SoilResistanceNewtons`. Rejeu : l'enfoncement fait partie de l'état sérialisé si le rejeu sauvegarde l'état des roues (vérifier dans `docs/replay.md`).
7. Scénarios `SoilScenarios.cs` (Porsche, pas fixe) :
   - Gravier, entrée à 150 km/h en ligne droite, sans action : décélération moyenne entre 0,5 et 1,1 g, arrêt entre 50 et 150 m, enfoncement entre 0,04 et 0,12 m.
   - Sable à la même vitesse : arrêt plus court que sur le gravier.
   - Arrêté dans le sable, plein gaz en 1re pendant 5 s : vitesse inférieure à 2 m/s (voiture échouée).
   - Herbe : enfoncement inférieur à 0,02 m.
   - Gravier avec 30° de dérive à 100 km/h : forces finies, déterministes sur deux exécutions, roulis plus fort qu'avec une glisse identique sur l'herbe.
   - Asphalte seul : forces identiques bit à bit avant et après le prompt (comparer à une trace de référence enregistrée au début du prompt).
8. Doc : `docs/PHYSICS.md` (section « Surfaces hors piste », sous-section « Sol meuble »), `src/RacingGame.Physics/README.md`, `docs/replay.md` si le rejeu change.

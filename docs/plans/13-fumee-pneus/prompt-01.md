# Prompt 01 — Modèle d'émission dans le solveur

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-modele.md](contrat-modele.md).

- **Résultat attendu** : à chaque pas, chaque roue en contact a des débits d'émission (gomme, vapeur, eau, poussière, projections) calculés par `TireEmissionModel` selon la surface, lisibles dans `WheelTelemetry.Emission`. Les cumuls sont tenus mais pas encore publiés.
- **Fichiers** : nouveaux `Physics/Simulation/TireEmissionModel.cs`, `Physics/Contracts/TireEmission.cs` (`TireEmissionRates` seul), `Physics.Headless/TireEmissionScenarios.cs`. Modifiés : `VehicleSimulator.Tires.cs` (appel), `VehicleSimulator.cs` (champ, `Reset`), `VehicleSimulator.Contract.cs` et `Contracts/PhysicsTelemetry.cs` (télémétrie), `Physics.Headless/Program.cs`.
- **Scénarios** (Porsche 992 GT3 R, surfaces plates synthétiques du type voulu ; libellés commençant par « émissions : ») :
  - roulage à 100 km/h sur bitume sec, sans glissement : tous les débits < 1e-6 kg/s ;
  - blocage sans ABS de 1,5 s à 180 km/h : fumée avant > 0 avant 0,2 s, fumée arrière nulle ; masse de fumée ≤ masse arrachée par le plat (profondeur × aire de référence × 1 150 kg/m³) ;
  - freinage ABS fort à 180 km/h : fumée < 5 % de celle du blocage ;
  - burnout à l'arrêt (frein avant serré, plein gaz, 1er rapport, 4 s) : fumée arrière croissante après l'échauffement, fumée avant nulle ;
  - même blocage sur `TarmacWet` avec 1 mm d'eau : fumée nulle, vapeur > 0 ; en roulage à 100 km/h, gerbe = `ρ_w · h · w · V` à 5 % près ;
  - gravier, roulage à 80 km/h : projections et poussière > 0 sans patinage ; patinage à plein gaz : projections au moins doublées ;
  - terre avec 1 mm d'eau : poussière < 10 % de la terre sèche à vitesse égale ;
  - roue en l'air (saut) : débits nuls, cumuls figés ; `Reset` : cumuls à zéro ;
  - même flux de commandes deux fois : cumuls identiques au bit près.
- **Contrôles** : empreinte du solveur inchangée ; 0 octet par pas ; coût à 4 000 Hz (sur le modèle du scénario « plats de pneu : coût par pas ») < 3 % ; scénario « architecture » vert (composant, 500 lignes).
- **Sortie** : scénarios « émissions : … » verts (`RG_ONLY`) ; pas de validation complète (réservée au prompt 03). Docs : `src/RacingGame.Physics/README.md` (liste des composants) et `docs/tire-model.md` (nouvelle section « Émissions : fumée, vapeur, projections », équations et table). Compte rendu : débits mesurés du blocage, du burnout, du gravier et du mouillé.

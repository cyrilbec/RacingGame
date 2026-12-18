# Prompt 03 — Phase 2 · Grip transitoire et combiné

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-physique.md](contrat-physique.md).

Partir de src/RacingGame.Physics/Components/Tires/DiscreteBrushModel.cs (Step), tests/RacingGame.Physics.Tests/Pneus/TireBrushScenarios.cs (Curves) et content/vehicles/indycar_2026_road/vehicle.json (physicsModel). Protéger IndyGripRouteTests.cs, Curves et leurs seuils.

1. Rejouer G2 en isolant forces latérale et longitudinale, moment de brosse, torsion, fraction de charge en glisse et longueur de relaxation. Comparer les deux sens et les deux vitesses de rampe, à pression et charge fixes.
2. Séparer pente à petite dérive, plateau, retard et retour. Faire varier isolément raideur de carcasse, cisaillement puis frottement dans les bornes documentées. Si deux réglages se compensent, garder les valeurs initiales. Corriger la cause prouvée après test rouge.
3. Repasser G1 et V1 au freinage puis à la remise des gaz, avec primaires et alternés, froid, optimum et usure contrôlée. Vérifier que la traction et le freinage ne se dégradent pas pour gagner de l’allègement. Ne jamais viser une chute de couple imposée.

Itération sur unit avec TireBrush et reference avec IndyGripRoute. Livrer les courbes avant/après, les paramètres retenus ou écartés et leur justification dans SPECIFICATIONS.md.

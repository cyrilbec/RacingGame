# Prompt 04 — Caler l’IndyCar

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Objectif et périmètre : Utiliser les bandes de src/RacingGame.Harness/targets/indycar_2026_road.json. Comparer d’abord le couple à charge égale, ensuite l’appui à vitesse égale. Tester séparément chasse et équilibre aéro. Examiner freinage et accélération de 70 à 130 km/h sur alternés chauds.
- Fichiers de départ : `content/vehicles/indycar_2026_road/vehicle.json` (`aerodynamics`).
- Scénarios d’itération : `./tools/test.ps1 -Palier reference -Only Ffb` et `dotnet run --project src/RacingGame.DevTools -c Release -- --calibration-report --vehicle indycar_2026_road --strict`. Ne pas modifier les scénarios ni leurs seuils. Un seuil faux = Bloqué (échec à détailler).
- Critère de sortie : Réduire le déficit de 15 à 20 % sous forte charge sans perdre la concordance sous 4 kN ni dégrader L8, L9, motricité ou garde au sol.

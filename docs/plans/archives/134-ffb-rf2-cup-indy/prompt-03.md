# Prompt 03 — Caler la Cup

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Objectif et périmètre : Comparer à 1 g sur 80 m au repère interne de 38°. Contrôler démultiplication effective, raideurs à la roue et transfert au freinage. Tester séparément le rapport de levier 0,603 et les raideurs visées dans SPECIFICATIONS.md. Conserver les réglages non identifiables. Utiliser tools/rf2/rf2_compare.py si un journal Cup devient disponible.
- Fichiers de départ : `content/vehicles/porsche_992_gt3_cup/vehicle.json` (`steeringRatio`).
- Scénarios d’itération : `./tools/test.ps1 -Palier reference -Only Ffb` et `dotnet run --project src/RacingGame.DevTools -c Release -- --calibration-report --vehicle porsche_992_gt3_cup --strict`. Ne pas modifier les scénarios ni leurs seuils. Un seuil faux = Bloqué (échec à détailler).
- Critère de sortie : Comparer angle, dérive, lacet, R98, reprise et freinage. Ne pas substituer la GT3 R. Documenter les estimations.

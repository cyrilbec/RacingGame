# Chantier « IndyCar 2026, grip et route » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Périmètre et pré-mortem : [cadrage](../archives/cadrage-indycar-grip-route.md).

## Faits établis (2026-12-20)

- Plans clos qui couvrent déjà une partie du cadrage : 119 (allègement près de la limite, chasse et frottement de direction), 123 (brosse discrétisée, Mz émergent, pression), 134 (décomposition exacte du couple de colonne, calage IndyCar et Cup sur rF2, R98 IndyCar 92,859 % à 1 000 Hz), 10 (cadence FFB).
- `FfbPhysicsScenarios.ColumnReport` (`src/RacingGame.Harness/FfbColumnReport.cs`) fait déjà la montée G1 sur cercle de 24 m et donne R98 ; il ne mesure ni le délai depuis le maximum de couple ni la récupération après ouverture.
- `FfbPhysicsScenarios.Relief`, `SmallRelief` et `PassOver` (`src/RacingGame.Harness/FfbReliefScenarios.cs`) mesurent bosses, arêtes et ornières maillées, y compris en virage, mais aucun test ne les appelle. Ils retirent la rugosité synthétique (`WithoutSyntheticRoughness`).
- Le relief maillé est déjà échantillonné en cinq points de l'empreinte (`VehicleSimulator.TrySampleTireContact`). La rugosité synthétique (`VehicleSimulator.RoadProfileHeight`, trois ondes de 0,36, 0,9 et 2,25 m) n'est évaluée qu'au moyeu.
- Empreinte IndyCar : demi-longueur 0,055 m, demi-largeur 0,085 m. Sur l'onde la plus courte, la moyenne sur l'empreinte atténue d'environ 15 % : le prompt 02 apporte de la fidélité et de la continuité, pas un relief plus fort. Le gain de lisibilité attendu est modeste et doit être mesuré, pas supposé.

## Décisions

- 2026-12-20 : plan réécrit avant tout prompt exécuté, de 10 à 6 prompts ; numéros réattribués (aucun n'avait servi).
- Retirés : grip transitoire systématique (doublon 123 et 119, devient le prompt 03 conditionnel), transmission dans la direction (doublon 134), aéro et caisse (hors symptôme), livraison Direct Drive (doublon 10, FfbDelivery, FfbRate), essais multipilotes en aveugle (irréalisables seul ; remplacés par un essai solo dont la conclusion reste subjective).
- Profil fixe sur grille par matériau abandonné : le profil analytique existant est déterministe et suffit ; seule change la façon de l'échantillonner.
- Comparaison chiffrée à rF2 : reprise seulement par `FfbIndyTests.CompareCasterAndBalance` existant ; une comparaison du relief à partir d'un rejeu plat reste indéterminée.

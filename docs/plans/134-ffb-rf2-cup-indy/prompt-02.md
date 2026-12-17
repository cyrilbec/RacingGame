# Prompt 02 — Décomposer le couple en virage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Objectif et périmètre : Sur la rampe et au débraquage, comparer roue intérieure et extérieure, moment propre, contribution latérale, verticale et longitudinale en N·m. Tracer hors boucle temps réel. Distinguer effet de géométrie et perte de chasse pneumatique.
- Fichiers de départ : `src/RacingGame.Physics/Components/Steering/SteeringModel.cs` (`SteeringPivotMomentNm`).
- Scénarios d’itération : `./tools/test.ps1 -Palier reference -Only Ffb`. Ne pas modifier les scénarios ni leurs seuils. Un seuil faux = Bloqué (échec à détailler).
- Critère de sortie : Somme signée égale au couple de colonne à 0,001 N·m près. Localiser la contribution qui retarde la chute.

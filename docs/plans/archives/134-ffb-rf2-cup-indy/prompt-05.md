# Prompt 05 — Contrôler la restitution

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Objectif et périmètre : Comparer à poids de direction inchangé le brut, la commande et la sortie. Vérifier lâcher, inversion rapide, freinage en appui et passage sur vibreur. À la jante égaliser l’effort établi sous la limite et consigner le profil de base.
- Fichiers de départ : `src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs` (`SteeringSystemNm`).
- Scénarios d’itération : `./tools/test.ps1 -Palier reference -Only Ffb`. Ne pas modifier les scénarios ni leurs seuils. Un seuil faux = Bloqué (échec à détailler).
- Critère de sortie : Séparer saturation, frottement et délai. Aucun effet synthétique. Consigner ce qui reste à essayer sur matériel.

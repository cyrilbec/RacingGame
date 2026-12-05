# Prompt 04 — Patch de pneu suivant la pente

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-contact-pente.md](contrat-contact-pente.md).

- Objectif : écrire l'algorithme du contrat. Rien d'autre.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (`TrySampleTireContact` ~167-225).
- Ne pas modifier `TireContactSlopeScenarios.cs`, `JsonContextScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Documentation : dans la section de `docs/` qui décrit le contact pneu-sol (grep « patch »), trois lignes : défaut sur dévers, clé `tirePatchFollowsSlope`, comportement inchangé sans elle.
- Scénarios d'itération : `RG_ONLY=dévers|json`, puis les fragments de `./tools/rg-only-from-diff.ps1` (si `complet` : se limiter aux fragments `dévers|pneu|hors-piste`).
- Critère de sortie : cas A à E verts.

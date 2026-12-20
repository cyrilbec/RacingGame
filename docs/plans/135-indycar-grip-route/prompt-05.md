# Prompt 05 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-relief.md](contrat-relief.md), [contrat-mesures.md](contrat-mesures.md), [contrat-essai.md](contrat-essai.md).

- Lire `git diff main...HEAD`. Suivre une roue avant, de `TrySampleTireContact` à `ForceFeedbackProcessor.Update` : unités, signes, poids, absence de double comptage entre la rugosité et le relief maillé, chemin historique au bit près avec l'option absente, zéro allocation dans le pas.
- Recalculer à la main un cas du contrat de relief et un `ratio98` à partir des lignes `135` imprimées.
- Préparer la section « Essai 135 » de `docs/force-feedback.md` selon le contrat d'essai : conditions, déroulé et tableau vide. Le pilote la remplit en jeu.
- Ne modifier aucun scénario ni aucun seuil. Corriger une erreur locale prouvée par un test qui échoue avant et réussit après, ou la signaler.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only RoadProfilePatch` et `-Palier reference -Only IndyGripRoute`.
- Critère de sortie : liste des écarts, chacun corrigé ou signalé ; feuille d'essai prête.

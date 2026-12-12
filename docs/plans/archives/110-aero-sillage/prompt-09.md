# Prompt 09 — Finaliser le plan aéro

Modèle : Haiku, thinking low

Contrats à lire : [contrat-sillage.md](contrat-sillage.md).

- Mettre à jour `docs/aerodynamics.md` (sillage, écoulement transversal, vent advecté, calibrage), `src/RacingGame.Physics/README.md` (section « Aérodynamique ») et le README du headless. Vérifier que le plan 109 trouve les valeurs aéro et la méthode de calibrage qu’il attend.
- Suite headless complète, `./tools/verify-quick.ps1` complet, banc temps réel résumé avec ses verdicts, checklist de fin de plan de `docs/plans/README.md`.
- Toute correction de calcul délicate passe par une session Sonnet dédiée.
- Avant la validation complète et la checklist de fin de plan, fermer le mode chantier : aucun `ECART` sans issue dans `artifacts/verification/ecarts.txt` (sinon `Bloqué (échec : …)`), régénérer les références (`--update-fingerprints`, cibles), supprimer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` ; `tools/verify.ps1` refuse de démarrer tant que le marqueur existe.
- Critère de sortie : plan archivé, docs à jour, recette consignée.

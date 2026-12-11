# Prompt 13 — Finaliser le groupe motopropulseur

Modèle : Haiku, thinking low

- Mettre à jour `docs/PHYSICS.md` (retirer les constantes de freins codées en dur du tableau quand le bloc est présent), `src/RacingGame.Physics/README.md` (moteur, turbo, hybride, freins), `docs/vehicle-calibration.md` (bancs G, H, B, D), `content/vehicles/README.md` (nouveaux champs) et le README du headless.
- Suite headless complète, `./tools/verify-quick.ps1` complet, banc temps réel résumé avec ses verdicts, checklist de fin de plan de `docs/plans/README.md`.
- Toute correction de calcul délicate passe par une session Sonnet dédiée.
- Avant la validation complète et la checklist de fin de plan, fermer le mode chantier : aucun `ECART` sans issue dans `artifacts/verification/ecarts.txt` (sinon `Bloqué (échec : …)`), régénérer les références (`--update-fingerprints`, cibles), supprimer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` ; `tools/verify.ps1` refuse de démarrer tant que le marqueur existe.
- Critère de sortie : plan archivé, docs à jour, recette en jeu consignée (IndyCar à Road Atlanta, GT3 R à Sebring).

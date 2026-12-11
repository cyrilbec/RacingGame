# Prompt 08 — Finaliser le pilote

Modèle : Haiku, thinking low

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md).

- Documenter configuration et méthode A/B. Capturer les résultats mécaniques, la recette manuelle et les mesures de cadence au dossier d’étude. Appliquer la validation finale et la checklist de fin de plan.
- Avant la validation complète et la checklist de fin de plan, fermer le mode chantier : aucun `ECART` sans issue dans `artifacts/verification/ecarts.txt` (sinon `Bloqué (échec : …)`), régénérer les références (`--update-fingerprints`, cibles), supprimer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` ; `tools/verify.ps1` refuse de démarrer tant que le marqueur existe.
- Sortie : décision de passage au parc basée sur les seuils et la recette, et mode historique encore accessible par manifeste. Toute correction de calcul délicate passe par une session Sonnet dédiée.

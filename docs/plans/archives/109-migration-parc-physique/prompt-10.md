# Prompt 10 — Finaliser la migration du parc

Modèle : Haiku, thinking low

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md).

- Consigner les recettes par voiture et monte, les résultats du banc sous charge et la matrice de couverture. Vérifier le retour arrière, mettre à jour les fiches et procédures, appliquer validation finale et checklist de fin de plan.
- Avant la validation complète et la checklist de fin de plan, fermer le mode chantier : aucun `ECART` sans issue dans `artifacts/verification/ecarts.txt` (sinon `Bloqué (échec : …)`), régénérer les références (`--update-fingerprints`, cibles), supprimer `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` ; `tools/verify.ps1` refuse de démarrer tant que le marqueur existe.
- Sortie : liste des voitures basculées, état des recettes et écarts éventuels approuvés par l’utilisateur. Toute correction de calcul délicate passe par une session Sonnet dédiée.

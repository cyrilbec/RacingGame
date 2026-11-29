# Prompt 05 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Pas de nouvelle fonctionnalité. Toute correction de code délicate (shader, lois du modèle) est confiée à un sous-agent `sonnet`.
- Documentation, à partir des lignes « Acquis » :
  - `src/RacingGame.Physics/README.md`, puce « Vitre mouillée » (~l. 164) : glissement des deux tailles de gouttes (gravité apparente, cisaillement de l'air, accrochage), charge de la lame, dépôt, `SinceWipe`, remplissage, nouvelles specs ; retirer la phrase sur les prompts 09 et 10 du plan pluie ;
  - `src/RacingGame.Client/Track/README.md`, section « Pluie et pare-brise » (~l. 15) : uniformes, traînées, bord net, bourrelet, dépôt, traces, `WindWorldMps` (pas encore de source de vent) ;
  - `src/RacingGame.Physics.Headless/README.md`, ligne « pare-brise mouillé » (~l. 142) : ajouter les lignes des scénarios `VerifyDrops` et `VerifyBlades` (seuils réels).
- Validation : `./tools/verify-quick.ps1` complet depuis la racine ; `python -I tools/check_plans.py`.
- Archivage et fin de plan selon `docs/plans/README.md`, « Checklist de fin de plan », étapes 1 et 2.
- Compte rendu : essais en jeu à faire par l'utilisateur :
  - traînées à l'arrêt, à 80 et à 200 km/h ;
  - freinage, virage ;
  - synchronisation du bord net et du bourrelet avec la lame ;
  - dépôt en fin de course ;
  - lisibilité de la piste ;
  - coût par image.

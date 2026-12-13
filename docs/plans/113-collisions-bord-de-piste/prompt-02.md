# Prompt 02 — Scénarios de réception plot et panneau

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenarios.md](contrat-scenarios.md).

- Objectif : écrire les scénarios `ConeProjete`, `PanneauIntactLent`, `PanneauCasseRapide` (prompt 02 du contrat) dans `src/RacingGame.Physics.Headless/BordDePisteScenarios.cs` et les inscrire dans `Program.cs`. Les autres lignes du contrat sont écrites par les prompts 03 et 10.
- Fichiers de départ : `src/RacingGame.Physics.Headless/MobileObjectScenarios.cs` (`FastAndObjectContact`, `BreakingAndReset`, aides de mise en place), `Program.cs:~268-273` (inscription des scénarios mobiles), `content/stages/sebring/trackside_physics.json` (profils `traffic-cone`, `braking-board`).
- Ce prompt mesure le comportement contre les plages du contrat, sans les élargir. Plages non respectées : `Bloqué (échec : scénario, valeur mesurée)`. Mise à jour du 12-12 : la correction de contact et le profil `braking-board` (breakForceN 1180) ont été faits hors prompt (commit ff33e457), décision de l'utilisateur ; la restriction ci-dessus ne s'applique plus à ce commit.
- Scénarios d'itération : `RG_ONLY=bord de piste|mobiles bord de piste`.
- Critère de sortie : les 3 scénarios passent ; Acquis : valeurs mesurées (v_c, perte de vitesse, distance, temps de casse).

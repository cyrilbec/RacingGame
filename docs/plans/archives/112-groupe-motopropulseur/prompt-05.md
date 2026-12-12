# Prompt 05 — Wastegate et push-to-pass

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-moteur.md](contrat-moteur.md), [contrat-commandes.md](contrat-commandes.md).

- Objectif : implémenter les sections « Wastegate » et « Push-to-pass » : pression cible bornée par le compresseur, facteur `p/p_ref`, états `R`, `actif` et `cd`, Reset et sauvegarde de session. Ajouter `DriverInputs.PushToPass` (lu ici ; branchement des commandes au prompt 08).
- Fichiers de départ : `src/RacingGame.Physics/Simulation/PowertrainModel.cs` (`UpdateTurbo` ~216–243, `availableNetTorque` ~137), `Contracts/DriverInputs.cs`, la sauvegarde et le Reset de `PowertrainModel` (`LoadDrivetrain` ~95 et son pendant d’enregistrement).
- Quota en `double`. Bloc absent : chemin historique inchangé.
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=moteur|turbo|empreinte|sauvegarde`.
- Critère de sortie : T1, T2, P1 à P3 verts, empreintes identiques, quota restauré par la sauvegarde.

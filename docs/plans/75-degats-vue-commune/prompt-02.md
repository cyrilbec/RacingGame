# Prompt 02 — Scénarios « dégâts lus par les deux clients » (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : écrire D et E de `contrat-regles.md` dans `src/RacingGame.Physics.Headless/FrontiereDegatsClientsScenarios.cs`, les enregistrer dans `Program.cs` près de « frontière : équivalence dégâts et essuie-glaces » (~398). Libellés exacts : « frontière : dégâts lus par les deux clients », « frontière : dégâts des adversaires ». Remplir la table `DecisionUtilisateur` d'après les champs en U de l'inventaire (vide si aucun), valeurs préfixées « décision utilisateur U<n> : ».
- Fichiers de départ : `FrontiereClientScenarios.cs` (`VerifyFields`, `Leaves`, `IsRead`, `ReadElsewhere`, `DamageReason` ; passer en `internal` ce que D réutilise, sans changer leur comportement) ; conversion snake_case et parcours des sources d'Unreal du scénario « champs consommés (Unreal) » du plan 72 et de B du plan 73 (`FrontiereVueCommuneScenarios.cs`), à réutiliser ; `src/RacingGame.Session/OpponentState.cs`, `src/RacingGame.Host/FrameView.Parity.cs` (`OpponentExtraView`).
- Ne pas modifier d'autre scénario, ni les seuils, ni une table hors visibilité. Aucun libellé d'exception n'est affaibli.
- Scénarios d'itération : `RG_ONLY=dégâts lus par les deux clients|dégâts des adversaires|champs consommés|architecture`.
- Critère de sortie : D échoue sur la base en listant les champs de l'inventaire (nombre au compte rendu), E échoue sur l'absence de la section de `docs/degats.md` ; « champs consommés » et « architecture » restent verts ; build vert ; `check_plans.py` sans erreur.

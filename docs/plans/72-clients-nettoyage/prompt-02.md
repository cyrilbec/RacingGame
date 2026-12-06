# Prompt 02 — Champs consommés par Unreal

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md).

- Objectif : scénario « frontière : champs consommés (Unreal) » selon le contrat, avec la table `UnrealNotRead` remplie des champs réellement non lus, chacun avec sa raison (par exemple : télémétrie interne, champ propre à Godot).
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (`VerifyFields` ~276, parcours des champs feuilles), `NativeHeaderWriter.cs` (règle des noms C), `Program.cs`.
- Scénarios d'itération : `RG_ONLY=champs consommés`.
- Critère de sortie : scénario vert ; la table compte moins de 15 entrées, sinon lister les champs dans le compte rendu pour décision (parité incomplète).

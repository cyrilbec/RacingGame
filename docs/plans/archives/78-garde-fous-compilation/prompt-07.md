# Prompt 07 — Sessions factices (sec, pluie, aéro, divers), table supprimée

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-zero.md](contrat-zero.md).

- Objectif : sessions « sec et chaud », « hors piste », « aéro », « pluie et adversaire proche », « divers » ; puis suppression de `ZeroAllowed`, `Marginal` et de leur retour par `ExceptionTables()`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (`Play(ProbeScript)` du prompt 06), `ContratHoteScenarios.cs` (l.172-185).
- Véhicule à aéro active : manifeste de test sous `src/RacingGame.Physics.Headless/testdata/`, jamais dans `content/`.
- Scénarios d'itération : `RG_ONLY=frontière champs consommés|contrat d'hôte`.
- Critère de sortie : tables supprimées, contrôles verts.

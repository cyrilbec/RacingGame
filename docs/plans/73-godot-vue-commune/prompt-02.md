# Prompt 02 — Scénarios « aucune exception transitoire » (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : écrire les scénarios A, B et C de `contrat-regles.md` dans `src/RacingGame.Physics.Headless/FrontiereVueCommuneScenarios.cs`, les enregistrer dans `Program.cs` près de « frontière : champs consommés », et passer les tables concernées de `FrontiereClientScenarios.cs` en `internal`. Les libellés exacts : « frontière : aucune exception transitoire », « frontière : champs lus par les deux clients », « frontière : Godot lit les réglages de vue par la vue ».
- Préfixer d'`[hôte]` ou de `[contrat]` la raison des seules entrées de classe H et C de l'inventaire (texte seul : ni clé, ni seuil, ni entrée ajoutée ou retirée).
- Fichiers de départ : `FrontiereClientScenarios.cs` (`VerifyFields` ~276, tables `ReadElsewhere` ~331 et `ZeroAllowed` ~363 ; conversion snake_case et parcours des sources d'Unreal du scénario « champs consommés (Unreal) » du plan 72, à réutiliser), `Program.cs` ~387.
- Scénarios d'itération : `RG_ONLY=aucune exception transitoire|champs lus par les deux clients|Godot lit les réglages|champs consommés|architecture`.
- Critère de sortie : A, B et C échouent sur la base, chacun pour la raison annoncée (listes d'entrées de l'inventaire, nombre donné au compte rendu) ; « champs consommés » et « architecture » restent verts ; build vert. Aucun libellé d'exception ni seuil existant n'est affaibli.

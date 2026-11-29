# Prompt 02 — Verrou à cliquet « frontière »

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : écrire les scénarios « frontière : accès directs » et « frontière : références du client », puis la liste de départ `frontiere-acces.txt`.
  - Scénarios d'abord, dans `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, branchés dans `Program.cs` comme `ArchitectureScenarios`.
  - Comparaison pure `Compare(IReadOnlySet<string> actual, IReadOnlySet<string> allowed)` testée par des ensembles synthétiques : ligne nouvelle → échec « nouvelle adhérence » ; ligne en trop → échec « retirer la ligne » ; ensembles égaux → succès.
  - Analyse : lire chaque `.cs` de `src/RacingGame.Client` hors `obj/`, relever les projets interdits cités (jetons `RacingGame.Physics`, `.Session`, `.Frontend`, `.Controls`, `.ForceFeedback`, `.Audio`, `using` et noms qualifiés, commentaires compris), produire les paires `fichier|Projet`. Attention : `RacingGame.Audio.Fmod` et `RacingGame.Controls.DirectInput` comptent sous `Audio` et `Controls` (le client les garde jusqu'au plan 23).
  - Références : lire les `ProjectReference` de `RacingGame.Client.csproj` ; l'ensemble attendu est la liste actuelle (écrite en constante) ; le prompt 15 la réduit à `Host`, `Controls`, `Controls.DirectInput`, `ForceFeedback`, `Audio`, `Audio.Fmod`.
  - Générer `frontiere-acces.txt` (dossier du projet Headless, trié, sans doublon) depuis l'état réel avec un script jetable (non commité), le commiter.
- Fichiers de départ : `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (méthode `Graph` et analyses par expressions régulières, modèle du style), `Program.cs` (enregistrement), `src/RacingGame.Client/RacingGame.Client.csproj`.
- Aucun fichier du client n'est modifié. Ne pas modifier `ArchitectureScenarios`.
- Scénarios d'itération : `RG_ONLY=frontière` ; fin de prompt : headless complet.
- Critère de sortie : les deux scénarios passent sur l'état actuel ; ajouter temporairement un `using RacingGame.Physics;` dans un fichier propre du client les fait échouer (vérifié puis annulé).

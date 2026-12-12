# Prompt 06 — Déterminisme au build

Modèle : Sonnet, thinking high (équivalence avec le contrôle qui lisait l'IL)

Contrats à lire : [contrat-analyseur.md](contrat-analyseur.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : `RG2009` et `src/determinisme-adaptateurs.txt`, puis retrait de la partie déterminisme d'`ArchitectureScenarios`.
- Fichiers de départ : `ArchitectureScenarios` (`DeterminismAdapters`, `RefusedMembers`, `VerifyDeterminism`, `IsDeterminismExempt`, `IsRefused`, aides IL), `Program.cs` (`Run("architecture : déterminisme…`), `src/RacingGame.Analyzers/`.
- Avant le retrait : analyseur avec une liste d'exceptions vide sur toute la solution ; l'ensemble des types signalés doit correspondre aux entrées de `DeterminismAdapters`. Un écart = le résoudre ou `Bloqué (échec : …)`, scénario conservé.
- Scénarios d'itération : `RG_ONLY=garde-fous|architecture`.
- Critère de sortie : preuve d'un appel refusé (dont une méthode de groupe et une fermeture) et d'une entrée sans type ; solution complète compilée.

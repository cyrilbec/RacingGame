# Prompt 12 — Analyseur, contrat sans logique (G5) et dettes

Modèle : Sonnet, thinking high (analyseur Roslyn, faux positifs à éviter)

Contrats à lire : [contrat-gardes.md](contrat-gardes.md).

- Objectif : projet `src/RacingGame.Analyzers` (netstandard2.0, `Microsoft.CodeAnalysis.CSharp`, `IsRoslynComponent`), branché en `Analyzer` par `Directory.Build.targets` (`ReferenceOutputAssembly=false`) ; règles `RG1005` (G5) et `RG1000` (dettes) ; lecture de `src/garde-fous-dettes.txt` et `src/contrat-utilitaires.txt` en `AdditionalFiles`.
- `RG1005` : dans `RacingGame.Host.Contract`, tout membre à corps hors des types listés dans `contrat-utilitaires.txt` ; accesseurs automatiques, constructeurs qui n'affectent que des champs, constantes et `ToString` générés exclus.
- Remplir `contrat-utilitaires.txt` (types utilitaires actuels, chacun avec sa raison) et les dettes `RG1005` de `IPresentationServices` et des données de présentation `[plan 79-hote-calcule-client-applique]`.
- Tests unitaires de l'analyseur : non ; la preuve est le scénario « garde-fous ».
- Scénarios d'itération : `RG_ONLY=garde-fous` ; build de la solution.
- Critère de sortie : cas `RG1005` et `RG1000` verts ; solution verte.

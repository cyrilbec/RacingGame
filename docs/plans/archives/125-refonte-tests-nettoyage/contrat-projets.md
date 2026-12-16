# Contrat — projets Harness et DevTools

Lu par les prompts 03, 04, 05 et 06.

## Projets

| Projet | Sortie | Espace de noms | Rôle |
|---|---|---|---|
| `src/RacingGame.Harness/RacingGame.Harness.csproj` | bibliothèque | `RacingGame.Harness` | code utilisé à la fois par un mode outil et par un contrôle |
| `src/RacingGame.DevTools/RacingGame.DevTools.csproj` | exécutable | `RacingGame.DevTools` | modes outils ; `Program.cs` analyse les drapeaux |
| `src/RacingGame.Physics.Headless` (existant) | exécutable | inchangé | suite, banc, `--run-check`, `--stage`, `--ffb-trace`, `--directinput-runtime`, `--update-fingerprints`, `--update-characterization`, `--aero verify` |

## Règle de placement

- Un type ou une méthode **utilisé par un outil et par un contrôle** va dans Harness.
- **Utilisé seulement par un outil** : DevTools.
- **Utilisé seulement par des contrôles** : reste dans Headless.
- Une classe mêlée se scinde. Les méthodes d'outil et leurs aides privées partent dans une nouvelle classe, qui porte le nom de l'ancienne suivi du suffixe `Tool`, sauf si le nom finit déjà par `Tool`. Les méthodes de contrôle gardent la classe et le nom d'origine.
- Un membre déplacé passe en `public` s'il est lu hors de son assemblage. Aucun code n'est réécrit : déplacement, changement d'espace de noms et de visibilité seulement.

## Câblage

- `src/ProjectGraph.props` :
  - `RgProject` pour Harness et DevTools, avec `Aot="false"` et `Category="outils"`, et des `References` égales aux `ProjectReference` réels ;
  - Headless ajoute `RacingGame.Harness` ;
  - DevTools référence Harness et les assemblages dont ses outils ont besoin, jamais Headless.
- `RacingGame.sln` : les deux projets sont ajoutés.
- `InternalsVisibleTo` : ajouter `RacingGame.Harness` ou `RacingGame.DevTools` dans un csproj de `src/` seulement si le build l'exige, et le noter dans le compte rendu.
- `src/GardeFous.targets` : l'exception codée en dur pour `RacingGame.Physics.Headless` vaut aussi pour Harness et DevTools si le build l'exige (réflexion des scénarios déplacés).
- `src/determinisme-adaptateurs.txt` : chaque ligne d'un type déplacé suit son assemblage et son espace de noms ; la raison est inchangée.
- `tools/rg-only-map.txt` : un chemin de fichier déplacé est mis à jour ; `./tools/rg-only-from-diff.ps1 -Check` doit passer.
- Fichiers de données : DevTools copie dans sa sortie les mêmes éléments `None` que le csproj de Headless (surfaces, stages, variants), s'ils sont utiles à ses outils.
- Chemin de l'exécutable outil pour les scripts : `src/RacingGame.DevTools/bin/Release/net10.0/RacingGame.DevTools.dll`. Il est lancé par `dotnet <dll> <drapeaux>` ou par `dotnet run --project src/RacingGame.DevTools -c Release -- <drapeaux>`.

## Invariant de chaque prompt

La liste `RG_LIST=1` de Headless (suite et banc, même format que `controles-avant.txt` du contrat des retraits) est identique à `controles-apres-retraits.txt`, sauf les écarts prévus par le prompt, que le compte rendu énumère. Un drapeau retiré de Headless rend le code 2 avec un message qui nomme `RacingGame.DevTools`.

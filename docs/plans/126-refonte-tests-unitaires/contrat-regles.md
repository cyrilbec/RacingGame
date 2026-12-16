Validé : oui

# Contrat — amendement des règles de validation

Lu par le prompt 10. **Le prompt 10 n'applique rien tant que la première ligne de ce fichier n'est pas `Validé : oui`** (écrite par l'utilisateur, après relecture des textes ci-dessous). Sans elle : `Bloqué (attente de validation des règles par l'utilisateur)`, aucun commit.

Le texte actuel est celui du dépôt à la création du plan ; le prompt remplace ou ajoute, ne réécrit pas le reste du fichier.

## 1. `AGENTS.md`, section « Validation » (première phrase en gras)

Remplacer par :

> **Après toute modification en C# : `./tools/test.ps1 -Palier unit,architecture` (palier unitaire et palier architecture, moins de 10 s hors build, ordre aléatoire, graine affichée). Pour le reste, l'ancienne suite headless n'est lancée que par contrôles ciblés (`RG_ONLY`). Ne jamais lancer `./tools/verify.ps1`, `./tools/verify-quick.ps1` ni la suite headless complète sans demande explicite de l'utilisateur**, y compris en fin de tâche, en fin de prompt de plan, en fin de plan ou avant archivage. Valider une fois, sans répéter un contrôle identique, et dire ce qui n'a pas été vérifié.

Dans la section « Modifications », remplacer « le scénario headless « architecture » en vérifie une partie » par « le palier `architecture` (`tests/RacingGame.Architecture.Tests`, `tests/RacingGame.Analyzers.Tests`) en vérifie une partie ».

## 2. `docs/regles-agents.md`

- « Validation », premier point : ajouter en tête de liste « Tout C# modifié : `./tools/test.ps1 -Palier unit,architecture`, sans ciblage. » et conserver le point existant pour les scénarios de l'ancienne suite.
- « Validation », dernier point : ne plus interdire les paliers `unit` et `architecture` sans `-Only` (liste des paliers interdits : `headless`, `bench`, `godot`, `unreal`, `tout`).
- « Scénarios et seuils », premier point : remplacer par « Un comportement nouveau ou corrigé se prouve par un test xUnit sous `tests/` (unitaire ou d'architecture), jamais par un nouveau contrôle de la suite headless, qui reste gelée (`gel.txt`) jusqu'à sa suppression au plan 3. Un test n'est ajouté que pour un comportement non couvert. »
- « Scénarios et seuils » : ajouter « Un test unitaire n'utilise ni circuit, ni processus, ni horloge, ni état statique mutable ; une mesure d'allocation va dans la collection `Allocations` (non parallèle). »

## 3. `docs/plans/README.md`, « Conventions », ligne « Preuve d'un prompt »

Remplacer par :

> Preuve d'un prompt : palier unitaire et palier architecture d'abord (`tools/test.ps1 -Palier unit,architecture`) ; un nouveau test (xUnit sous `tests/`, jamais un contrôle de l'ancienne suite gelée) n'est admis que pour un comportement non couvert.

## 4. Non modifiés

`tools/verify.ps1`, `tools/verify-quick.ps1`, `tools/rg-only-*`, `tools/headless-proof.ps1`, `tools/compare-headless.ps1`, `src/ProjectGraph.props` : ils servent encore la suite gelée et changent au plan 3.

# Prompt 01 — Code du pilote de course

Modèle : Opus, thinking medium (arbitrage entre attaque, défense et sécurité resté ouvert)

Contrats à lire : [contrat-course.md](contrat-course.md)

Implémenter `contrat-course.md` : `RacecraftPlanner`, branchement dans `AiDriver` et `AiRoster`, drapeaux par participant, temps de réaction au départ, scénarios R1 à R8 avec seuils « à fixer ».

## Validation

`./tools/test.ps1 -Palier unit,architecture`

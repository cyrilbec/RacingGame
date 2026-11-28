# Chantier « pluie-pare-brise » — index

Orchestrateur : Haiku, thinking low

Objectif : les gouttes du pare-brise glissent selon la vitesse, le vent et les mouvements de la caisse, et les balais poussent l'eau (bord net, bourrelet, dépôt en fin de course, traces, remplissage), sans coût notable.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 17-pluie-pare-brise

## Règles communes

- Branche `feature/pluie-pare-brise`, tirée de `main` à jour avant le prompt 01.
- `WindscreenWater` reste pur (sans Godot), sans allocation par pas ; les surcharges et membres existants gardent leur comportement. Les contrôles existants de `WindscreenScenarios.Verify` ne changent pas.
- Ne lire que les fichiers et lignes cités par le prompt et ses contrats ; les formules et valeurs des contrats sont à recopier, pas à recalculer.
- Validation : exception à `AGENTS.md` ; ce plan : `RG_ONLY="pare-brise"` puis headless complet à chaque prompt. Le prompt 04 lance aussi `./tools/verify-quick.ps1` complet (seul Godot compile le shader) ; le prompt 05, la validation finale.

## Contrats figés

- [contrat-gouttes.md](contrat-gouttes.md) : specs, surcharge de `Step` et lois de glissement des deux tailles de gouttes.
- [contrat-balais.md](contrat-balais.md) : eau portée par la lame, dépôt en fin de course, temps depuis le passage, remplissage.
- [contrat-shader.md](contrat-shader.md) : uniformes du shader, alimentation côté client, rendu attendu.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Glissement des gouttes (modèle)](prompt-01.md) — À faire
- [Prompt 02 — Eau poussée par les balais (modèle)](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Branchement client et uniformes](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Shader : glissement, traînées, balais](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 04

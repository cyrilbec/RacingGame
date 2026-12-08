# Prompt 01 — Réglages au lanceur et module vide

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md), [contrat-module.md](contrat-module.md).

- Objectif : les quatre réglages existent dans le contrat, le catalogue, l'en-tête C et sont lus par Unreal. `RacingPerf` est créé avec ses accesseurs et `IsOffline` complets, `Apply` vide (corps ajoutés par les prompts suivants).
- Fichiers de départ : `src/RacingGame.Host.Contract/HostRenderData.cs` (`HostRenderSetting` ~19-32), `src/RacingGame.Host/Options/RenderSettingTable.cs` (liste `sparse` ~54-64), et côté Unreal les fichiers du contrat. Le sous-agent ne cherche rien d'autre.
- Ne pas modifier `RenduReglagesScenarios.cs` : un échec se corrige dans le code.
- Scénarios d'itération : `RG_ONLY=rendu : |options : catalogue|options : réglages graphiques`.
- Critère de sortie : scénarios verts et `./tools/unreal/build.ps1` en code 0.

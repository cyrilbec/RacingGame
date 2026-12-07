# Prompt 06 — Densité des particules sur les budgets du plan 81

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-godot.md](contrat-godot.md), [contrat-unreal.md](contrat-unreal.md).

- Objectif : appliquer `ParticleDensity` (en % du préréglage) aux budgets de particules des deux clients, tels que le plan 81 les a laissés. Ne pas refaire ni déplacer le travail du plan 81 : multiplier ses budgets à l'endroit où le préréglage les fixe, rien d'autre.
- Fichiers de départ : section « Acquis » de l'index du plan 81 (`docs/plans/archives/81-*/index.md` ou `docs/plans/81-*/index.md`) : noms des budgets et de l'interface commune ; à défaut, `RacingRenderQuality.cpp` (`MaxRainDrops`, `MaxSprayParticles`, `MaxMistPuffs`, `MaxTireEmissions`, ~58-61) et `src/clients/RacingGame.Client.Godot/Gameplay/SprayView.cs` ; `RenderSettingsApply.Percent` (Godot) et `RacingRender::Percent` (Unreal), écrits aux prompts 04 et 05.
- Règle : budget effectif = `max(1, arrondi(budget × Percent / 100))` si le budget du préréglage est ≥ 1, sinon 0 ; même formule dans les deux clients ; aucun budget nouveau, aucun shader touché.
- Si les budgets du plan 81 sont publiés par l'hôte (contrat commun) plutôt que par les clients : appliquer le facteur à cet endroit, une seule fois, et le noter dans le compte rendu.
- Scénarios d'itération : `RG_ONLY=rendu :|frontière :` plus les fragments des scénarios de particules du plan 81 (nommés dans ses acquis) ; `tools/unreal/build.ps1` ; build du client Godot.
- Critère de sortie : les deux scénarios « rendu : » et ceux du plan 81 verts ; `ParticleDensity` agit dans les deux clients (lecture du code) ; build Unreal vert ou Unreal absent signalé.

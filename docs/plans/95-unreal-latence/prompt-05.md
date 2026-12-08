# Prompt 05 — MegaLights

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-module.md](contrat-module.md).

- `Config/DefaultEngine.ini`, section `[/Script/Engine.RendererSettings]` : ajouter `r.MegaLights.EnableForProject=True`.
- Dans `RacingPerf::Apply`, si `Env && Env->Post` : `Env->Post->Settings.bOverride_bMegaLights = true;` et `Env->Post->Settings.bMegaLights = MegaLights(Quality) == 1;`.
- Ne pas changer les lumières elles-mêmes (`RacingNightLights`, `RacingCarLamps`) : nombre, ombres et portée inchangés.
- Fichiers de départ : `RacingPerf.*`, `RacingRenderQuality.cpp` ~102 (accès à `Env->Post`), `src/clients/RacingGame.Client.Unreal/Config/DefaultEngine.ini`. Le sous-agent ne cherche rien d'autre.
- Scénarios d'itération : aucun.
- Critère de sortie : `./tools/unreal/build.ps1` en code 0.

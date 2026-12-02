# Chantier « rendu des voitures » — index

Orchestrateur : Haiku, thinking low

Objectif : rendu de niveau AAA des voitures (peinture multicouche, reflets dynamiques, AO, salissures, pluie, rayures, détails), le plus vite possible. Chaque prompt de rendu se termine par une planche avant/après validée par l'utilisateur.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 36-rendu-voiture

## Règles communes

- **Validation** : exception voulue par l'utilisateur à `AGENTS.md`. Aucun `RG_ONLY`, ni headless, ni `verify-quick`, même au dernier prompt. Contrôle d'un prompt : `dotnet build` du client sans erreur, puis captures sans erreur de shader. L'orchestrateur remplace la consigne de validation du skill par celle-ci.
- **Prompt marqué `capture`** : avant de le passer `Fait`, l'orchestrateur donne à l'utilisateur le lien des planches `captures/rendu-voiture/<tag>-comparaison.png` (avant à gauche, après à droite) et attend son accord. Si des retouches sont demandées, il relance le même prompt avec les remarques de l'utilisateur, arbre gardé.
- Données : uniquement `FrameView`/`VehiclePresentContext` existants. Aucune extension du contrat Host, aucun accès à `Physics`.
- `Present` sans allocation (motif `IVehicleVisualExtension`). Toutes les voitures sont concernées ; les captures se font sur `2024_porsche_992_gt3_r`.

## Contrats figés

- [contrat-capture.md](contrat-capture.md) : outil et vues de capture, planche avant/après.
- [contrat-materiaux.md](contrat-materiaux.md) : rôles `visual.materials`, conversion `VehicleSurfaceMaterials`.
- [contrat-carsurface.md](contrat-carsurface.md) : uniformes et formules du shader `CarSurface` (peinture).
- [contrat-ao.md](contrat-ao.md) : cuisson du volume d'AO et ombre de contact.
- [contrat-etat-surface.md](contrat-etat-surface.md) : salissures, pluie, frein, rayures.

## Acquis

- Prompt 01 : `tools/capture-car-render.ps1 -Tag <tag> [-Compare]` et `tools/capture_car_render.gd` ; captures de référence `captures/rendu-voiture/00-reference*` (4 jeux, 6 vues + gpu.txt).
- Prompt 01 : rôles `paint` : Porsche `EXT_Carpaint_Inst` ; Mercedes `MI_Mercedes_AMG_GT3_Evo_Livery` ; Cup `EXT_Carpaint_Inst` + `EXT_Carpaint_Plastic`. Rôles dans `visual.materials` des 3 manifestes ; `visual.materials` n'est pas encore exposé par `SessionInfo.Visual` (à faire au prompt 02).
- Prompt 01 : GPU poursuite de référence 4,76 ms (Porsche), 4,86 (Mercedes), 4,77 (Cup), 4,93 (Porsche pluie).
- Prompt 02 : `CarSurface.gdshaderinc` / `CarSurface.gdshader` / `CarSurfaceDouble.gdshader` ; `VehicleSurfaceMaterials` (+ `VehicleMaterialRoles`, `VehiclePaintSettings`), lu par `VehiclePackageLoader.ReadSurfaceSettings`. Rôles convertis : paint, carbon, metal, trim (AlphaScissor inclus). `flake_normal` 0,15, `flake_density` 900. Peinture validée par l'utilisateur. GPU 4,845 ms.
- Prompt 03 : calque 11 (`1u << 10`) pour le joueur, calque 12 (`1u << 11`) pour les adversaires ; quads de rétroviseur sur `1u << 1`. FSR2 natif (`scaling_3d/mode=2`, échelle 1,0, `msaa_3d=0`). AgX, `TonemapExposure` 1,3. Sonde de réflexion du joueur. GPU 5,774 ms (+0,93 ms). Validé par l'utilisateur ; reflet de piste et luminosité de `poursuite` non revérifiés finement.

## Prompts

- [Prompt 01 — Outil de capture, inventaire et rôles des matériaux](prompt-01.md) — Fait
- [Prompt 02 — Shader de carrosserie multicouche](prompt-02.md) — Fait — dépend de 01 — capture
- [Prompt 03 — Reflets dynamiques et post-traitement](prompt-03.md) — Fait — dépend de 02 — capture
- [Prompt 04 — AO volumique cuite et ombre de contact](prompt-04.md) — À faire — dépend de 03 — capture
- [Prompt 05 — Salissures, pluie, frein et rayures](prompt-05.md) — À faire — dépend de 04 — capture
- [Prompt 06 — Jantes, pneus, vitrages et feux](prompt-06.md) — À faire — dépend de 05 — capture
- [Prompt 07 — Finalisation](prompt-07.md) — À faire — dépend de 06 — capture

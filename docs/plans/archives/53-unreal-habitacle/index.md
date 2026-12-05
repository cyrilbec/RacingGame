# Chantier « unreal-habitacle » — index

Orchestrateur : Haiku, thinking low

Objectif : rendre l'habitacle Unreal vivant en vue intérieure : rétroviseurs réels, écrans de bord redessinés depuis les valeurs de l'hôte, harnais et filet animés.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 53-unreal-habitacle

## Règles communes

- Prérequis : plan 50 fusionné (API version 4, vues `car`). Une seule instance d'Unreal à la fois.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `build.ps1`, `test.ps1` et les planches du prompt ; suite complète et `verify-quick.ps1 -Client all` au prompt 05.
- Rien sous `Content/` n'est commité. Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-habitacle.md](contrat-habitacle.md) : vues de capture, rétroviseurs, écrans, harnais et filet.

## Acquis
- Prompt 01 : vues de capture `cockpit` et `retro` ; `retro` vise le nœud `visual.nodes.centerMirror` (`ARacingCarPawn::SetCenterMirrorView`, `GetCenterMirrorBox`), écart au « tangage -10° » du contrat ; glace noire avant le prompt 02.
- Prompt 02 : `URacingMirrors` + `M_RgMirror` ; visée des reflets de VehicleMirrors.cs (pas la normale du nœud), captures FinalColorHDR à exposition manuelle ; réglages utilisateur des rétros non portés ; `-rgmirrors=0` les coupe.
- Prompt 02 : gpu_ms Imola sec 992 Cup 1536x864 avec/sans rétros : Haut ~15 / ~6, Ultra ~41 / ~28 ; Bas avec ~3,8.
- Prompt 03 : `URacingDashboard` + `M_RgDashScreen`, mises en page `gt3` et `lapTimer`, API v8 (limites du véhicule dans `rg_vehicle_visual_info`, 384 octets ; prochaine libre v9), `-rgdashdebug=1`, `-rgdashnits` ; non portés : `amg`, `generic`, quad `LapTimer` Mercedes.
- Prompt 03 : À corriger en finalisation : quads `PHISICS_DASH*` (glTF MASK, alpha 0) noirs opaques devant l'écran de la 2024 GT3 R ; test `Host.Wipers` instable à son seuil (80,0° pour > 80°).
- Prompt 04 : `FRacingCarSoftParts` + `M_RgCarTrimSoft` (harnais, filet) ; « mouvements de vue » fixé à 100 % (réglage absent du contrat natif), mouvement de tête de la caméra non porté ; essai en jeu en attente.
- Prompt 05 : `import_content.py` (`invisible_mesh`) ne pose plus les maillages glTF `MASK` sous le seuil (17 quads `PHISICS_DASH*`, écran 2024 GT3 R lisible) ; réimporter la `2024_porsche_992_gt3_r` dans tout `Content/` antérieur (`import-content.ps1 -Vehicle 2024_porsche_992_gt3_r`).
- Prompt 05 : « Failed to compile » de `build-materials.ps1` = anciens assets chargés avant régénération (MPC et fonctions recréés) ; les 34 matériaux finaux rechargés à neuf : 0 échec. `test.ps1` 18/18, `Host.Wipers` réussi.
- Prompt 05 : dérogation utilisateur, ni suite headless complète ni `verify-quick.ps1` ; `RG_ONLY=natif|frontière|architecture` : seul échec préexistant (taille de `VehicleSimulator.Tires.cs`, `VehiclePackageDefinition.cs`). Essais en jeu des prompts 02 à 04 en attente.

## Prompts

- [Prompt 01 — Vues de capture du cockpit](prompt-01.md) — Fait
- [Prompt 02 — Rétroviseurs](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Écrans de bord](prompt-03.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 04 — Harnais et filet](prompt-04.md) — Fait — essai en jeu
- [Prompt 05 — Finalisation](prompt-05.md) — Fait — dépend de 02, 03, 04

# Chantier « unreal-carrosserie » — index

Orchestrateur : Haiku, thinking low

Objectif : publier le visuel du véhicule par l'API C (version 4), puis donner à la voiture Unreal des matériaux Substrate par rôle (vernis, paillettes, verre, jantes, disques incandescents), sa saleté et son film d'eau.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 50-unreal-carrosserie

## Règles communes

- Prérequis : plan 49 fusionné (API version 3). Une seule instance d'Unreal à la fois.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY="natif :"` au prompt 01 ; `build.ps1`, `test.ps1` et les planches du prompt ensuite ; suite complète et `verify-quick.ps1 -Client all` au prompt 07.
- Rien sous `Content/` n'est commité. Après un prompt qui touche l'hôte natif : `publish-host.ps1` avant Unreal.
- Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-api-v4.md](contrat-api-v4.md) : `rg_vehicle_visual_info`, export, scénario, liaison Unreal.
- [contrat-carrosserie.md](contrat-carrosserie.md) : vues de la voiture, maîtres par rôle, re-parentage, état de surface, film d'eau.

## Acquis
- Prompt 01 : API C 4 publiée (rg_host_vehicle_visual, 22 exports, tailles 32/72/296) ; Tests/RoadApiTest.cpp attend encore RG_API_VERSION 3 : à passer à 4 au prompt 02.
- Prompt 01 : la Porsche 992 Cup n'a ni lap_timer ni feu de pluie (node NULL) ; 1 balai, 2 rétroviseurs latéraux, tableau de bord à 3 pages.
- Prompt 01 : RG_ONLY=architecture en échec signalé préexistant : VehiclePackageDefinition.cs 501 lignes > 500.
- Prompt 02 : GetVehicleVisual et rg_host_vehicle_visual liés ; capture-track-render.ps1 -Views car (imola_2024 seul), vues avant34, profil, arriere34 cadrées à l'œil (captures/rendu-unreal/p02) ; RoadApiTest passé en version 4.
- Prompt 02 : forçages discC et dirt lus mais non appliqués (prompt 06) ; sens du lacet (90 = côté gauche) non comparé à Godot.

## Prompts

- [Prompt 01 — API C version 4 : visuel du véhicule](prompt-01.md) — Fait
- [Prompt 02 — Liaison Unreal de la version 4 et vues de la voiture](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Maîtres de matériaux par rôle](prompt-03.md) — À faire
- [Prompt 04 — Re-parentage des matériaux de la voiture à l'import](prompt-04.md) — À faire — dépend de 02, 03 — essai en jeu
- [Prompt 05 — État de surface : saleté, mouillé, poussière, incandescence](prompt-05.md) — À faire — dépend de 04 — essai en jeu
- [Prompt 06 — Film d'eau de la carrosserie](prompt-06.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 07 — Finalisation](prompt-07.md) — À faire — dépend de 06

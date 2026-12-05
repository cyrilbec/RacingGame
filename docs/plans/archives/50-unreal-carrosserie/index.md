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
- Prompt 03 : brillance Substrate 5.8 = entrées du Slab « Glint Density » (1 = aucune paillette) et « Glint UVs » ; couche verticale Top, Bottom, Top Thickness ; GBuffer adaptatif actif (ProjectGBufferFormat=1, Glints=1).
- Prompt 03 : paramètres BaseColor, MetallicFactor, RoughnessFactor, EmissiveFactor, EmissiveStrength, FlakeSize 0,1 (à régler), BrakeDust, GlowColor, GlowEnergy, Tint, Opacity ; film projeté vue de dessus (2,1 × 4,8 m) via CarOrigin, CarForward, CarRight, CarUp, à alimenter aux prompts 05/06.
- Prompt 03 : build-materials.ps1 reçoit -AllowCommandletRendering (70 à 130 s) : révèle M_RgRoadDebug (plan 49) en échec de compilation ; 8/8 maîtres compilés, non encore vus à l'écran.
- Prompt 03 : correctif 2942c60 (rg_materials.py) : échecs de compilation transitoires à la génération corrigés (12 matériaux ok) ; build-materials.ps1 sort en code 0 même si un matériau échoue : lire sa sortie.
- Prompt 04 : import voiture : 8/8 rôles, aucun manquant ; Interchange ne liait aucune texture aux instances (parent PBRSurfaceMaterial_MR) : import_content.py les reprend par nom d'image glTF (RG_IMPORT voiture role=...).
- Prompt 04 : planches p04 en 1280×720 ; la peinture paraît grise à distance sur avant34 et l'ordre des doublons de noms d'image n'est pas vérifié : à regarder en jeu (vernis, vitres, peinture).
- Prompt 05 : FRacingCarSurfaceState et instances dynamiques dans RacingCarPawn ; Dirt = max(projections, 0,7·avant, dessus) ; GlowEnergy = 6·g² × 200 cd/m² (DiscGlowLuminancePerEnergy) ; sous les roues seuls jante et disque suivent un état ; rayures, insectes, gomme calculés sans paramètre de maître.
- Prompt 05 : CarOrigin/Forward/Right/Up et FilmTex à alimenter au prompt 06 (BodyMaterials et RimMaterials, état dans Surface).
- Prompt 05 : paramètres -DiscC et -Dirt ajoutés au script de capture ; planche p05 en 1280×720 ; test.ps1 12/12.
- Prompt 06 : arrêté après deux essais (Sonnet medium puis high) : « plus sombre qu'à sec » non atteint (peinture en pluie contre sec : toit +20 %, avant34 +21 % en linéaire, ciel de pluie reflété par le vernis ; Godot n'assombrit jamais la peinture métallique vernie) ; travail non validé sur la branche locale `wip/plan50-prompt06` ; décision utilisateur attendue sur le critère (A/B à ciel identique, « plus sombre » sur toit seul).
- Prompt 06 : pas du film, UV, seuil et masque conformes à Godot ; non portée : normale des gouttes ; vernis mouillé à 0,05 contre 0,02 dans Godot ; ReadRenderTargetRawPixel rend 1 sur une cible R16F (lire par ReadLinearColorPixels en RCM_UNorm).
- Prompt 06 : les mouchetures de la peinture sont les paillettes Substrate (FlakeSize 0,1 à régler) ; elles assombrissent le toit sec de 9 %.
- Prompt 06 : troisième analyse (Opus) : p05 porte Dirt 0,7, toute caisse propre est plus claire (sec propre contre p05 : toit +68 %, avant34 +23 %) ; pluie contre sec propre : +14 % et +2 % ; Godot n'assombrit la peinture vernie que par les coulures verticales et la saleté mouillée.
- Prompt 06 : normale des gouttes, vernis mouillé 0,02 et paillettes effacées à distance (FlakeSize 0,001) portés, non commités : branche locale `wip/plan50-prompt06-opus` ; décision attendue : (A) comparer à saleté égale et porter la saleté mouillée de Godot, (B) retirer « plus sombre » pour la peinture vernie, (C) assombrissement propre à Unreal.
- Décision utilisateur (2026-12-05), prompt 06 : comparer pluie et sec à saleté égale et porter la saleté mouillée de Godot ; seules les zones sales doivent s'assombrir, rien n'est exigé sur le vernis propre.
- Décision utilisateur (2026-12-05) : plus de suite headless complète ni de verify-quick, finalisation comprise ; contrôles ciblés seulement.
- Prompt 06 : fait (66d0ef4) : saleté sèche et mouillée portées de Godot (aspect sec sale de p05 changé, à valider) ; toit pluie contre sec −32 % (Dirt 0,7), −49 % (Dirt 1) ; capot en vue rasante plus clair par reflet.
- Prompt 06 : gouttes du film invisibles sous pluie uniforme, comme dans Godot ; planches p06r-{sec,pluie}-{d00,d07,d10} ; saleté sèche, capot sous pluie et film en roulant à juger en jeu.
- Prompt 07 : build.ps1 et test.ps1 (14/14) verts, RG_ONLY « natif :|frontière » vert, publish-host 22 exports, planche p07-50 (15 captures, Haut, 1536×864) ; suite complète et verify-quick non lancés (décision utilisateur).

## Prompts

- [Prompt 01 — API C version 4 : visuel du véhicule](prompt-01.md) — Fait
- [Prompt 02 — Liaison Unreal de la version 4 et vues de la voiture](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Maîtres de matériaux par rôle](prompt-03.md) — Fait
- [Prompt 04 — Re-parentage des matériaux de la voiture à l'import](prompt-04.md) — Fait — dépend de 02, 03 — essai en jeu
- [Prompt 05 — État de surface : saleté, mouillé, poussière, incandescence](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Film d'eau de la carrosserie](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Finalisation](prompt-07.md) — Fait — dépend de 06

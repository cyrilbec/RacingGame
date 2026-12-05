# Chantier « unreal-pluie » — index

Orchestrateur : Haiku, thinking low

Objectif : rendre la pluie vivante dans Unreal : gouttes autour de la caméra, gerbes et brume derrière les roues, émissions des pneus, balais animés et gouttes sur le pare-brise, par des particules sans état générées en texte.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 51-unreal-pluie

## Règles communes

- Prérequis : plans 49 et 50 fusionnés (API version 4, matériau de verre, vues `car`). Une seule instance d'Unreal à la fois.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `build.ps1`, `test.ps1` et les planches du prompt ; suite complète et `verify-quick.ps1 -Client all` au prompt 08.
- Rien sous `Content/` n'est commité ; pas de Niagara (contexte.md).
- Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-particules.md](contrat-particules.md) : bassin sans état, mouvement balistique, nombres par préréglage.
- [contrat-effets.md](contrat-effets.md) : gouttes, gerbes, brume, émissions, balais, pare-brise.

## Acquis
- Prompt 01 : fait (5f1686c) : FRacingParticlePool et RacingParticles::Position (RacingParticlePool.h/.cpp) ; MF_RgParticle (entrées Trainee, Taille cm ; sorties Decalage en WPO, AgeRelatif, Visible) et SM_RgQuad dans rg_particles.py ; matériau consommateur : used_with_instanced_static_meshes.
- Prompt 01 : bornes de 200 m portées par SM_RgQuad (le composant doit rester à moins de 200 m des particules) ; essai -rgparticletest=1 via capture-track-render.ps1 -Extra ; test.ps1 15/15.
- Prompt 02 : fait (6ce271f) : gouttes invisibles car SM_RgQuad n'avait aucun emplacement de matériau (aucun translucide ni additif dessiné) ; corrigé dans build_quad, vaut pour 03 et 04. -Exec de capture-track-render.ps1 réparé (tableau JSON).
- Prompt 02 : écarts au contrat : largeur 1 cm, opacité 0,32, longueur 0,3-2,2 m, traînée éclairée en volume ; MF_RgParticle a une entrée Gravite (0 pour la pluie) ; gpu_ms Haut 1536×864 : depart 6,40, ciel 5,79 ; traînées peu visibles, à juger en jeu.

- Prompt 02 (retour d'essai, b5e7b62) : M_RgRain non éclairé, largeur 1 cm d'au moins 1,5 px, opacité 0,32 × √(largeur/dessinée), boîte de 30 m comme Godot (contrat : 40 m).
- Prompt 02 (retour d'essai, f5ea7b8) : vue intérieure par rg_host_set_anchors (API C v5, 23 exports ; plan 55 en v6) ; vue `cockpit` de la planche voiture ; en Substrate translucide la couverture passe par SubstrateWeight.
- Prompt 02 (retour d'essai, 769721e, 5fb98b0, f7ff2c1) : `visual.cabinLighting` porté (`CabinAmbient`/`CabinReflection`, rg_vehicle_visual_info 344 octets), matériaux d'habitacle sans rôle en M_RgCarTrim, pièces d'habitacle sèches sous la pluie (écart : Godot les mouille).
- Prompt 03 : fait (c8c68cd) : ARacingSpray ; arc et jet = 3/7 et 4/7 du nombre « Gerbes », translucide éclairé en volume ; capture-track-render.ps1 -Spray <kg/s> force débits et bouffées à une vitesse fictive de 30 m/s (écart : le prompt ne prévoyait que le débit).
- Prompt 03 : écarts : aucune eau dessinée dans la boîte de carrosserie en vue intérieure ; brume à densité décroissante à bord bruité au lieu d'une corde de sphère.
- Prompt 04 : fait (d6b4bf2) : ARacingTireEmissions (4 ISM, pools fumée 50 %, vapeur 10 %, poussière 25 %, débris le reste) ; M_RgTireSmoke/Steam/Dust/Debris ; un émissif non éclairé exige EyeAdaptation (sinon noir) ; -TireSmoke en kg/s (0,02 réaliste, 1 sature).
- Prompt 04 : écarts : courbe Godot 0,4 à 3,2 au lieu du « ×4 » du contrat, pas de boue ; vapeur et débris non vus ; essai en jeu restant : fumée au blocage, poussière sur herbe.
- Prompt 05 : fait (b51d5b4, 264685a) : FRacingCarWipers et lecteur de model.tscn (RacingTscn) ; géométrie transmise par rg_host_set_wiper_geometry (API C v6, 24 exports ; plan 55 en v7) ; planche -Wiper, -WiperMode, -ViewFrames, avec -Resolution 1536x864.
- Prompt 05 : aucune touche d'essuie-glace par défaut (profil clavier sans liaison) ; essai en jeu restant.
- Prompt 06 : fait (6d886a5) : eau du pare-brise simulée par l'hôte (API C v7, 26 exports, rg_host_set_windscreen et rg_host_windscreen_water ; plan 55 en v8) ; FRacingWindscreen ; -rgwindscreendebug=1 damier, 2 masque ; journal RG_WINDSCREEN.
- Prompt 06 : écarts : M_RgWindscreen en superposition, cible pente et masque au lieu de la hauteur, reflet de ciel SkyGlint 0,35 absent de Godot ; à l'arrêt le bassin sature à 4096 gouttes et la zone balayée reste vide (simulation partagée, non modifiée).
- Prompt 07 : fait, sans changement de code ; quatre planches pluie 1536×864, noir <= 0,003 et brule 0 ; gpu_ms depart Bas/Moyen/Haut/Ultra : 1re passe 15,39/28,20/31,58/13,73, 2e passe 3,65/5,69/6,31/74,28.
- Prompt 07 : mesures non fiables (une instance de Godot tournait pendant le relevé) : à refaire au prompt 08 avant de conclure sur le coût, Ultra surtout.
- Prompt 08 : contrôles ciblés verts (RG_ONLY, 17/17 test.ps1, planche pluie Haut 1536×864, noir <= 0,046 sur feuillage) ; build-materials : M_RgRain et M_RgSpray signalés « Failed to compile … PCD3D_SM6, Default Material » par le journal (M_RgMultilayer, M_RgGrassBlade aussi), à vérifier en jeu ; mesures de coût non refaites sur décision de l'utilisateur (relevés du prompt 07 non fiables).

## Prompts

- [Prompt 01 — Bassin de particules sans état](prompt-01.md) — Fait
- [Prompt 02 — Gouttes de pluie](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Gerbes et brume](prompt-03.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 04 — Émissions des pneus](prompt-04.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 05 — Balais d'essuie-glace](prompt-05.md) — Fait — essai en jeu
- [Prompt 06 — Gouttes sur le pare-brise](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Nombres par préréglage et coût](prompt-07.md) — Fait — dépend de 02, 03, 04
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 06, 07

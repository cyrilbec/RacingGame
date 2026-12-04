# Chantier « unreal-lumiere » — index

Orchestrateur : Haiku, thinking low

Objectif : donner au client Unreal son socle de rendu (import, réglages, planches, préréglages) et un éclairage physique piloté par la météo du jeu (Lumen, Virtual Shadow Maps, atmosphère, nuages volumétriques, post-traitement, DLSS), aux cadences plancher 180, 120 et 60 i/s en 3440×1440.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 46-unreal-lumiere

## Règles communes

- Une seule instance d'Unreal à la fois : aucun prompt en parallèle, pas de lancement pendant un build.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : chaque prompt lance `tools/unreal/build.ps1`, `tools/unreal/test.ps1` et ses planches ; headless ciblé (`RG_ONLY="natif"`) au prompt 01 seulement ; headless complet et `verify-quick.ps1` au prompt 16.
- Rien sous `Content/` n'est commité : assets produits par script ou créés en C++.
- Valeur « initiale » d'un contrat : réglable sur planche par le prompt qui la pose, puis reportée dans le contrat. Aucun seuil de critère n'est élargi.
- Un PNG ne s'ouvre que si le prompt demande un « contrôle à l'œil ».

## Contrats figés

- [contrat-outils.md](contrat-outils.md) : commandes, règles du client Unreal, critères d'une planche.
- [contrat-export.md](contrat-export.md) : export `rg_host_road_frame` et son scénario.
- [contrat-import.md](contrat-import.md) : carte sans lumières, Nanite et cartes Lumen du décor.
- [contrat-projet.md](contrat-projet.md) : réglages de `DefaultEngine.ini`, `RacingRender`, ligne `RG_RENDER etat`.
- [contrat-environnement.md](contrat-environnement.md) : `ARacingEnvironment`, valeurs, formules de météo, forçages.
- [contrat-capture.md](contrat-capture.md) : tâche de capture, directeur, pose des vues, script de planches.
- [contrat-qualite.md](contrat-qualite.md) : table des quatre préréglages, échelle de calage.
- [contrat-nuages.md](contrat-nuages.md) : matériaux générés, `M_RgCloud`, champ de couverture, composant.
- [contrat-post.md](contrat-post.md) : réglages de post-traitement, mirage.

## Acquis

- Prompt 01 : export rg_host_road_frame (18 exports) lié dans FRacingHostApi ; URacingHostSubsystem::RoadFrame copie les valeurs de l'hôte sans conversion.
- Prompt 02 : imola_2024 110 maillages (95 Nanite, 15 sans) ; sebring 814 (684 Nanite) ; import réussi. Propriétés Nanite : mesh.nanite_settings ; LOD via EditorStaticMeshLibrary (dépréciée, fonctionne).
- Prompt 03 : RG_RENDER etat ok (rhi=D3D12 gi=1 reflets=1 vsm=1 rt=1 lumen_hwrt=1 nanite=1 aa=4 ecran=0 substrate=0 dlss=-1) ; ecran=0 hors éditeur.
- Prompt 04 : ARacingEnvironment (Sun, Atmosphere, SkyLight, Fog, Post) créé avant Super::StartPlay ; RG_ENV pret ; test.ps1 4/4.
- Prompt 05 : capture 1280x720 OK (2 PNG, gpu_ms ≈ 2,8 à 3,3). Mode capture via -rgcapture=. Le DPI 120 % agrandit la fenêtre : r.SetRes requis.
- Prompt 06 : planche p06 imola_2024 sec OK (9 vues, 22 s) ; noir max 0,016 ; script tools/unreal/capture-track-render.ps1.
- Prompt 07 : ApplyQuality(Quality, Env) ; gpu_ms depart Bas 1,05 / Moyen 2,39 / Haut 2,78 / Ultra 7,68 (1920×1080).
- Prompt 08 : asset /Game/Generated/Materials/M_RgCloud (domaine Volume) ; build-materials.ps1 idempotent ; inclusion /Project non confirmée.
- Prompt 09 : nuages visibles (ciel sec, luma 0,419). Défaut du prompt 04 : brouillard de hauteur à 25 km ; corrigé par spawn_position.z (5408b69). ExtinctionScale 0,005. p06 et p07 à refaire. Planches en 1536x864 (viewport, contrat-outils non respecté).
- Prompt 10 : RacingWeather::Step (formules de météo) ; test.ps1 7/7 ; couverture par défaut 0,300.
- Prompt 11 : post-traitement posé (AutoExposureBias 0,0 ; brûlé 0 ; luma sec 0,447 / couvert 0,449 / pluie 0,453).
- Prompt 12 : M_RgHeatHaze (BL_SceneColorAfterDOF) ; coût mirage sur ligne +0,22 ms ; poids nul +0,8 %.
- Prompt 13 : r.Substrate=True ; gpu_ms inchangés (ligne 3,440) ; luma sec max 0,012.
- Prompt 14 : validé sur décision de l'utilisateur ; cadence non mesurée en 3440×1440 (résolution 1536×864), à refaire.
- Prompt 15 : plugin DLSS 8.9.0 présent ; repli sans plugin (dlss=-1) vérifié ; dlss=1 avec plugin. Reconstruction de rayons coupée (DenoiserMode=0).
- Prompt 16 : documentation de finalisation faite (README Unreal, portage-moteur). Validations non lancées sur décision.
- Plan clos à la demande de l'utilisateur : prompts 14 (non validé), 15 et 16 non lancés. Corrections non commitées (RacingCapture.cpp, DefaultEngine.ini) exclues.

## Prompts

- [Prompt 01 — Export natif du repère de route](prompt-01.md) — Fait — validation réduite sur demande : build OK, scénario natif non exécuté)
- [Prompt 02 — Import : carte sans lumières et Nanite sur le décor](prompt-02.md) — Fait — validation réduite sur demande
- [Prompt 03 — Réglages du projet et état du rendu](prompt-03.md) — Fait — validation réduite (test Alignment échoué une fois, non reproduit)
- [Prompt 04 — Environnement : soleil, ciel, brouillard, exposition](prompt-04.md) — Fait — essai en jeu restant (Imola)
- [Prompt 05 — Mode capture du client](prompt-05.md) — Fait
- [Prompt 06 — Script de planches, statistiques et comparaison](prompt-06.md) — Fait — -Compare non testé (pas de dossier Godot)
- [Prompt 07 — Préréglages de qualité](prompt-07.md) — Fait — diagnostic Lumen (vue de couverture) non obtenu
- [Prompt 08 — Matériaux par script et matériau de nuage](prompt-08.md) — Fait — compilation des shaders de M_RgCloud non vérifiée
- [Prompt 09 — Nuages : champ de couverture, composant et ombres](prompt-09.md) — Fait — validation réduite : nuages visibles en sec ; couvert et ombres au sol non vus ; brouillard corrigé (défaut du prompt 04)
- [Prompt 10 — Météo : couverture, pluie et brouillard](prompt-10.md) — Fait — essai en jeu restant (lissage, visibilité pluie)
- [Prompt 11 — Post-traitement](prompt-11.md) — Fait — rendu flou/grain non vu à l'œil
- [Prompt 12 — Mirage de chaleur](prompt-12.md) — Fait — ondulation à l'œil non confirmée sur ligne/vitesse
- [Prompt 13 — Substrate](prompt-13.md) — Fait — rendu Substrate non contrôlé à l'œil
- [Prompt 14 — Calage des cadences en 3440×1440](prompt-14.md) — Fait — validé sur décision de l'utilisateur ; mesure de cadence invalide (résolution 1536×864), à refaire
- [Prompt 15 — DLSS](prompt-15.md) — Fait — validé sur décision de l'utilisateur ; cadences DLSS en 3440×1440 non mesurées (résolution)
- [Prompt 16 — Finalisation](prompt-16.md) — Fait — validé sur décision de l'utilisateur ; documentation faite, suite headless, verify-quick et planche Godot non lancées

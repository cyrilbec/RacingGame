# Chantier « rendu-image » — index

Orchestrateur : Haiku, thinking low

Objectif : image et lumière nettement meilleures sous Unreal (débruitage DLSS, reflets réels, étalonnage, optique, brouillard, air chaud, fumée volumétrique), chaque effet réglable en détail dans la page « Graphismes » (plan 82) ; Godot reçoit les réglages communs.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 85-rendu-image

## Règles communes

- Démarre après l'intégration du plan 82 à `main` (vérifié au prompt 01). Parallèle au plan 86 (`rendu-contenu`) : rangs `F+12` à `F+17` de `HostRenderSetting` réservés à lui ; ne pas les utiliser.
- Chaque réglage : logique dans le fichier propre au prompt, un `case` d'une ligne dans les `switch` du plan 82 ; noms, choix et préréglages de `contrat-reglages.md` sans changement.
- Garde-fou « rendu : réglages traités par les deux clients » rouge du prompt 02 à la synchro (09), seulement pour les réglages pas encore traités ; ne jamais le modifier.
- Unreal absent : validation Unreal partielle signalée (`AVERT`) ; aucun essai en jeu par les agents, l'utilisateur juge le rendu à la fin.
- Validation : règle de `AGENTS.md` ; chaque prompt itère sur ses contrôles ciblés ; suite complète et `verify-quick -Client all` au prompt 11.

## Contrats figés

- [contrat-sondes.md](contrat-sondes.md) : sondes Unreal (débruitage DLSS, volumes, convolution, éclairage des reflets), remplies au prompt 01.
- [contrat-reglages.md](contrat-reglages.md) : rangs, noms, choix et préréglages des 12 réglages.
- [contrat-unreal.md](contrat-unreal.md) : application Unreal, fichiers et tests d'automatisation.
- [contrat-godot.md](contrat-godot.md) : application Godot et contrôle `verify_render_look.gd`.
- [contrat-lut.md](contrat-lut.md) : définition, calcul et format des LUT communes.

## Acquis

- Prompt 01 : S1 positive (r.NGX.DLSS.DenoiserMode=1, +3,2 ms) ; S2 négative (Python ne peut pas ajouter de rendu Niagara, API C++ AddRenderer possible) ; S3 positive (BloomMethod=BM_FFT, noyau moteur par défaut, +0,23 ms) ; S4 positive (LumenRayLightingMode=HitLighting, r.Lumen.HardwareRayTracing.HitLighting.Allowed=1 requis, +0,2 ms).
- Prompt 02 : F=24 ; réglages aux rangs 24 à 34 ; rang 35 UnrealVolumetricParticles réservé (S2 négative) ; plan 86 : rangs 36 à 41 ; garde-fou « deux clients » rouge jusqu'au prompt 09.
- Prompt 06 : `LensEffects` (calque -2), `DepthOfFieldView.Configure`, `FogQuality.ApplyQuality/ApplyShafts` et `RenderSettingsApply.Effective` en place ; `verify_render_look.gd` lit les classes par `.get("Propriété")` ; reste l'essai en jeu (ralenti, vue intérieure, aberration hors HUD).
- Prompt 04 : LUT 16³ (`grading.json` → `tools/look/build_luts.py` → `content/look/luts/*.png`) ; Godot `Look/LookGrade.cs` (jonction `Look/luts`, import `3d_texture`) ; Unreal `T_RgLut_Diffusion|Film` + `RacingLook::ApplyGrade` ; Auto = Diffusion ; srgb faux côté Unreal (`TC_VectorDisplacementmap`).
- Prompt 07 : `ExhaustHaze` posé sur le nœud `Exhaust` (Godot `Vehicle/ExhaustHaze.cs`, Unreal `URacingExhaustHaze` + `M_RgExhaustHaze`) ; k = clamp(0,25 + 0,75 × `Throttle01`), nul si `EngineRpm` ou `SpeedMps` est nul ; préréglage 0/0/1/1 ; sans nouveau champ de contrat.
- Prompt 03 : `RacingRender::ApplyLight`/`ApplyLightTo` (RacingLookLight.cpp) ; Rows de RacingRenderQuality.cpp = préréglages du contrat ; `r.NGX.DLSS.DenoiserMode`=1 seulement si DLSS actif ; mode d'éclairage 0/1/2 = SurfaceCache/HitLightingForReflections/HitLighting (2 pose `r.Lumen.HardwareRayTracing.HitLighting.Allowed`=1, Bas ne l'applique pas) ; vitrages = `r.Lumen.TranslucencyReflections.FrontLayer.Enable` ; test `RacingGame.Render.Light`.
- Prompt 05 : `RacingLookOptics` (`ApplyOptics`/`ApplyOpticsTo`, `OpticsPreset`) pose LensEffects, `UnrealBloomMethod` (BM_FFT, noyau moteur par défaut), `VolumetricFogQuality` (`r.VolumetricFog.GridPixelSize`, `GridSizeZ`) et LightShafts (nuls si VolumetricFog coupé) ; profondeur de champ réévaluée à chaque image dans `ARacingCarPawn::Present` ; ralenti = rejeu actif ; test `RacingGame.Render.Optics`.
- Prompt 08 : S2 positive par `UNiagaraExternalEditUtilities::AddRenderer` (C++) ; `UnrealVolumetricParticles` au rang 35, préréglage 0/0/1/1 ; volume sur E_Smoke et E_Dust, un seul rendu actif (`User.VolumetricSmoke` / `User.SpriteSmoke`) ; mode particules posé à l'exécution (`RacingRender::PrepareVolumetricSmoke`) ; test `RacingGame.Render.Smoke`. Rendu non observé (commandlet) : essai en jeu requis, hors agents.
- Prompt 09 : prompts 03 à 08 déjà réunis dans `feature/rendu-image` (aucune fusion) ; garde-fou « rendu : réglages traités par les deux clients » vert ; `RG_ONLY` rendu / frontière / architecture verts. Builds Unreal et Godot non relancés à cette étape.
- Prompt 10 : mesure des coûts non faite (décision de l'utilisateur ; chaque effet coûteux se désactive dans les options).

## Prompts

- [Prompt 01 — Sondes Unreal](prompt-01.md) — Fait — exclusif fenêtre
- [Prompt 02 — Socle : déclaration des réglages](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Unreal : reflets et débruitage](prompt-03.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 04 — Étalonnage commun (LUT)](prompt-04.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 05 — Unreal : optique et atmosphère](prompt-05.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 06 — Godot : optique et atmosphère](prompt-06.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 07 — Air chaud des échappements](prompt-07.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 08 — Unreal : fumée volumétrique](prompt-08.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 09 — Synchro](prompt-09.md) — Fait — dépend de 03, 04, 05, 06, 07, 08 — synchro
- [Prompt 10 — Mesure des coûts](prompt-10.md) — Fait — non mesuré (décision de l'utilisateur : effets désactivables dans les options) — dépend de 09 — exclusif machine
- [Prompt 11 — Finalisation](prompt-11.md) — À faire — dépend de 10

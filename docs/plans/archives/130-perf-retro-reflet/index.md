# Chantier « perf-retro-reflet » — index

Orchestrateur : Haiku, thinking low

Objectif : les rétroviseurs et la sonde de carrosserie (Godot) se rafraîchissent au rythme du planning décidé par l'hôte (plan 128), avec un contenu allégé et sans allocation ; Unreal suit le même planning. Conception : `contexte.md`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 130-perf-retro-reflet

## Règles communes

- Aucun changement de physique ni de FFB. Réglages et décisions dans l'hôte (plan 128) ; les clients appliquent sans formule recopiée. Interdits : `RenderSettingTable`, `OptionHelp`, `HostRenderData`, contrat de frontière, en-têtes C (réservés au 128). Un besoin manquant : `Bloqué (information manquante)`.
- Prompts en série, un seul worktree : une compilation et une instance Godot à la fois ; prompts `exclusif machine` : `qwinsta` `>console`, ne jamais fermer un processus étranger.
- Unreal plante au démarrage sur cette machine (préexistant) : preuves Unreal = `prepare.ps1`, `build.ps1`, `test.ps1` ; mesure Unreal renvoyée à l'essai final.
- Validation : après C#, `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer) ; jamais `verify.ps1`, `verify-quick.ps1` ni la suite headless complète. Preuves : [contrat-preuves.md](contrat-preuves.md).

## Contrats figés

- [contrat-conception.md](contrat-conception.md) : pseudo-code des rétroviseurs et de la sonde, calque du petit décor, ombres, fonctions pures d'Unreal.
- [contrat-mesures.md](contrat-mesures.md) : conditions, ablations, `--probe-modes`, verdict de la sonde, séries A et B.
- [contrat-preuves.md](contrat-preuves.md) : preuve de chaque critère, commande, valeur attendue, essai final.

## Acquis

- Prompt 01 : campagne fusionnée (ad3f2516, plan 128 intégré, sans conflit) ; build et palier verts hors 7 `ImpactAudioTests` préexistants. Noms réels : Godot `RenderScheduleState` (`MirrorsDue`, `ProbeDue`, alimentés depuis `RenderScheduleView`), `RenderSettingsApply.Decided(HostRenderSetting)` (statique, `Assembly/RenderSettingsApply.cs`) ; Unreal `MirrorsDue()` (`RacingRenderSchedule.h`), `int32 Decided(int32 Setting)` (`RacingRenderSettings.h`).
- Prompt 02 : outil `perf-ablation.ps1 -Probe` (lignes `SONDE`, `VERDICT sonde`), essais « rétroviseurs coupés » et « sonde masquée » (45c8d53f). Avant (session RDP, temps relatifs, bruit ~2 ms) : rétroviseurs ≈ 2,9 ms, sonde ≈ 2,7 ms, image 14,0 ms moyenne / p99 27,9. **Verdict sonde : T1** (remesure à charge 26 % : T1 p2 9,66 / p99 16,88 ; T0 p2 12,87 / 22,82 ; libre 9,10) ; le premier passage (T0) avait T1 p2 faussé par une perte de focus. À reconfirmer sur console à la recette.
- Prompt 06 : Unreal `RacingMirrorPlan::ShouldCapture`/`IsSmallDecor` (inline, `RacingMirrors.h`), testés par `RacingGame.Render.MirrorPlan` (6 + 4 cas) ; ombres de capture via `Decided(MIRROR_SHADOWS)`, petit décor masqué si `Decided(MIRROR_CONTENT) == 1` (acteurs de la scène chargée seulement : aucun `AStaticMeshActor` créé par le code) ; journal `RG_MIRROR` émis une fois ; build OK, 7 échecs d'automation préexistants, « formules en double » vert (e9b6d62e).
- Prompt 03 : `VehicleMirrors.Present` suit `RenderScheduleState.MirrorsDue` (un miroir par image due, caméra et projection gardées entre redessins) ; `MirrorState` publie `frames` et `redraws` ; `verify_mirror_schedule.gd` rouge avant (cadence 2 : 120/120), vert après (cadences 1, 2, 3 : 120, 60, 40 sur 120) ; `verify_center_mirror` PASS sur 4 véhicules ; jobs `mirror-schedule-1/2/3` dans `tools/test.ps1` (6d659bc5). Allocation à prouver au 07.
- Prompt 04 : sonde en `Once` permanent, relancée par déplacement à la création puis sur `ProbeDue` (verdict T1, `_probePending`) ; `VehicleView.ProbeState()` ; `verify_mirror_schedule` rouge avant (idle_writes 1, 40, 120), vert après (p=0 : 1 relance ; p=1 : 120/120 ; p=2 : 60 ; p=6 : 20 ; idle_writes 0, mode Once) ; cas `2 0` dans `tools/test.ps1` (bf78b483). Reflet sans bavure à la relance : essai final ; coût : 07.
- Prompt 05 : calque 13 = petits décors (≤ 10 m, `MarkSmallScenery`, 172 maillages sur Sebring), retirés des rétroviseurs si `MirrorContent` = 1 (masque calculé une fois dans `Create`) ; adversaires au bit 14 (`OpponentRenderLayer`), visibles dans les rétroviseurs ; preuves 6 et 16 rouges puis vertes ; `MirrorShadows` sans effet sous Godot (aucun réglage d'ombre par vue, verdict `ClassDB` dans `artifacts/perf-retro-reflet/ombres-api.md`) ; cas `2 6 1 1` et `1 1 0` dans `tools/test.ps1` (2ab92364).
- Prompt 07 (session RDP, rapports valides) : série A (après, Haut) moyenne 7,52 / médiane 7,03 / p99 11,37 ms ; série B (équivalent avant) 8,19 / 7,39 / 12,56 ; A/B 0,918 / 0,951 / 0,905. Postes : rétroviseurs 0,65 ms moy, 1,59 ms p99 (2,9 avant) ; sonde −0,13 moy, 0,30 p99 (2,7 avant). Aucune ligne ALLOC `VehicleMirrors` ≥ 2 Ko/s. **Critère 9 atteint ; critères 10 (p99 rétroviseurs 1,59 > 1,5) et 11 (A−B −0,67 ms > −1,5) MANQUÉS**, seuils non élargis → question à l'utilisateur à l'essai final. Code de retour 1 = `ERROR: WASAPI` (pas d'audio sous RDP), pas de `res://res:`. Sorties : `artifacts/perf-retro-reflet/apres.md`.
- Prompt 08 : doc de la frontière et du README Godot (cadence 20 Hz par rétroviseur en Haut, `MirrorCadence=1` pour 40 Hz ; contenu et ombres décidés par l'hôte) (c387182e) ; paliers unit, architecture, docs verts hors 7 `ImpactAudioTests` préexistants ; check_plans et check_docs 0 erreur ; suite headless complète non lancée. Preuve 8 : `RacingGame.Render.MirrorPlan` Success au 06 (rejouée par la recette). Plan non archivé (critères 10-11 soumis à l'utilisateur).
- Prompt 09 (correctif de recette, 974566ec) : sonde en T0 (Always puis Once), `idle_writes` réel ; preuve de rendu `verify_probe_refresh` (pixels de couleur de mur reflétés, jobs `probe-refresh-1/2/6`), verte, mais le gel de T1 est intermittent : rouge avant non obtenu (seul p = 0 montre un reflet figé) ; mat4 de projection remplacé par 4 vec4 (`SetShaderParameter` d'un mat4 allouait un Variant) : 0 ligne ALLOC `VehicleMirrors` sur 59 s ; coût sonde T0 p6 +1,5 ms moy / +3,7 ms p99 (RDP, relatif) ; `Invoke-GodotTest` tolère stderr. Sorties : `artifacts/perf-retro-reflet/apres-correctif.md`.

## Essai en jeu (une seule sollicitation finale)

Voir la fin de [contrat-preuves.md](contrat-preuves.md) : mesure Unreal, fluidité du rétroviseur à 20 Hz par miroir, masque du contenu et ombres coupées, reflet étalé.

## Prompts

- [Prompt 01 — Synchro avec la base (plan 128 intégré)](prompt-01.md) — Fait
- [Prompt 02 — Outil de mesure et référence avant](prompt-02.md) — Fait — dépend de 01 — exclusif machine
- [Prompt 03 — Godot : rétroviseurs au rythme du planning](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Godot : sonde de carrosserie au rythme du planning](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Godot : contenu allégé et ombres des rétroviseurs](prompt-05.md) — Fait — dépend de 04 — exclusif machine
- [Prompt 06 — Unreal : rétroviseurs, contenu et ombres](prompt-06.md) — Fait — dépend de 01
- [Prompt 07 — Mesures après et allocations](prompt-07.md) — Fait — dépend de 05, 06 — exclusif machine
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Correctif de recette : reflet de carrosserie figé et allocations résiduelles](prompt-09.md) — Fait — dépend de 08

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

## Essai en jeu (une seule sollicitation finale)

Voir la fin de [contrat-preuves.md](contrat-preuves.md) : mesure Unreal, fluidité du rétroviseur à 20 Hz par miroir, masque du contenu et ombres coupées, reflet étalé.

## Prompts

- [Prompt 01 — Synchro avec la base (plan 128 intégré)](prompt-01.md) — Fait
- [Prompt 02 — Outil de mesure et référence avant](prompt-02.md) — À faire — dépend de 01 — exclusif machine
- [Prompt 03 — Godot : rétroviseurs au rythme du planning](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Godot : sonde de carrosserie au rythme du planning](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Godot : contenu allégé et ombres des rétroviseurs](prompt-05.md) — À faire — dépend de 04 — exclusif machine
- [Prompt 06 — Unreal : rétroviseurs, contenu et ombres](prompt-06.md) — À faire — dépend de 01
- [Prompt 07 — Mesures après et allocations](prompt-07.md) — À faire — dépend de 05, 06 — exclusif machine
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07

# Chantier « perf-socle-reglages » — index

Orchestrateur : Haiku, thinking low

Objectif : l'hôte décide les préréglages de rendu de la campagne perf-affichage (échelle, plafond, rétroviseurs, ombres du soleil), les publie par un export et un planning (`FrameView.RenderSchedule`) lus par Godot et Unreal ; Haut applique FSR 2 / TSR à 67 % et un plafond de 120 i/s. Conception : `contexte.md`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 128-perf-socle-reglages

## Règles communes

- Aucun changement de physique ni de FFB ; réglages et décisions dans l'hôte, interprétés par Godot et Unreal sans formule recopiée (`docs/ARCHITECTURE.md`, « Frontière client »).
- Prompts en série : une seule instance Godot ou Unreal à la fois, mesures `exclusif machine` (session `>console` vérifiée par `qwinsta`, machine au repos).
- Preuves : [contrat-preuves.md](contrat-preuves.md) ; un échec de preuve est `Bloqué (échec : …)`, jamais un seuil élargi.
- Validation : après C#, `./tools/test.ps1 -Palier unit,architecture` ; jamais `verify.ps1`, `verify-quick.ps1` ni la suite headless complète ; Unreal : `./tools/unreal/prepare.ps1` avant tout essai.
- Mesures consignées dans `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (hors dépôt) ; compte rendu : chiffres clés, pas de journal.

## Contrats figés

- [contrat-reglages.md](contrat-reglages.md) : rangs 111 à 116, choix, préréglages décidés par l'hôte, export effectif, application par les clients, règles et aides.
- [contrat-planning.md](contrat-planning.md) : bloc `RenderSchedule` (version 26), formules d'alternance, lectures des clients, `SmallSceneryMeters`.
- [contrat-preuves.md](contrat-preuves.md) : preuve de chaque critère, commande, valeur attendue, et essai final.

## Acquis

- Prompt 01 : `tools/unreal/perf-unreal.ps1`, option de diagnostic `-rgcockpit=1` (`RacingPerf::ForceCockpit`) et champs `cpu_jeu_ms`/`cpu_rendu_ms`/`cpu_rhi_ms` de `RG_PERF` livrés (aed6fff0), non exécutés.
- Prompt 01 : mesures Unreal **parquées** : Unreal plante au démarrage sur cette machine (EXCEPTION_ACCESS_VIOLATION D3D12RHI/Slate), reproduit sur la base sans changement. Les prompts suivants ne lancent pas Unreal en fenêtre ; preuves Unreal limitées à la compilation (`prepare.ps1`, `build.ps1`) et aux tests sans fenêtre ; mesures Unreal renvoyées à l'essai final.

## Essai en jeu (une seule sollicitation finale)

Voir la fin de [contrat-preuves.md](contrat-preuves.md) : netteté de FSR 2 et TSR à 67 %, fluidité du plafond 120 i/s sous synchronisation variable, rétroviseurs à 75 % et ombres à 150 m, lisibilité des options.

## Prompts

- [Prompt 01 — Outil de mesure Unreal et référence avant](prompt-01.md) — Fait — exclusif machine
- [Prompt 02 — Référence Godot avant](prompt-02.md) — À faire — dépend de 01 — exclusif machine
- [Prompt 03 — Préréglages décidés par l'hôte et nouveaux réglages](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Planning de rafraîchissement et constante de petit décor](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Client Godot : valeurs décidées par l'hôte](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Client Unreal : valeurs décidées par l'hôte](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Mesures après](prompt-07.md) — À faire — dépend de 06 — exclusif machine
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 07

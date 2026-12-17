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
- Prompt 02 : référence Godot avant (Haut, sous charge 51 %) : GPU plein médiane 20,89 ms (p99 45,58, GPU 16,73, CPU 8,01 ; cockpit 43,4 i/s) ; GPU délesté médiane 16,28 ms (p99 28,21, GPU 8,40, CPU 6,80 ; cockpit 65,3 i/s). Limite 0 et synchro coupée confirmées.
- Prompt 02 : le code de retour 1 de Godot vient des erreurs connues « Resource file not found: res://res: » à la fermeture (préexistantes) : il ne fait pas échouer une mesure dont les lignes PASS/FIL/PERF sont présentes.
- Prompt 03 : rangs 111 à 116, table de préréglages unique `RenderSettingTable.Preset` (`IsDecidedByHost`, moteur porté par `HostSettings.Open(dossier, moteur)`), export `rg_host_render_setting_effective` (API C 29 ; `-1` si l'hôte ne décide pas ou réglage de l'autre moteur, `-2` en erreur), `MirrorCadence` appliqué par l'hôte (29c0fbf7).
- Prompt 03 : cases neutres Godot et Unreal pour `MirrorContent`, `MirrorShadows`, `StaticShadows`, `SunShadowCascades`, `SunShadowDistance` ; dérogations de couverture de l'export (`FrontiereCouvertureScenarios`) à retirer aux prompts 05 (Godot) et 06 (Unreal) ; exports natifs 61 ; `RoadApiTest.cpp` attend l'API 29 ; compilation Unreal non vérifiée (au 06).
- Prompt 04 : `FrameView.RenderSchedule` (v26 : `MirrorsDue`, `ProbeDue`, `Frame`) publié par `RenderScheduleFeature` ; Godot lit `RenderScheduleState` (sonde sur `ProbeDue`, compteur local supprimé, `GodotBodyReflectionRefresh` dans `AppliedByHost`) ; Unreal `RacingRenderSchedule` (non compilé, au 06) ; `SmallSceneryMeters` = 10 publié (`SceneRules`, `RG_SMALL_SCENERY_METERS`) (5a9e75af).
- Prompt 04 : `MirrorsDue` pas encore lu par les clients (plan 130) ; `Frame` non déterministe : exclu des comparaisons au bit près (déjà fait pour « oiseaux : désactivés ») ; taille `FrameView` = 36 616 octets.
- Prompt 05 : Godot applique les valeurs décidées par l'hôte (`RenderSettingsApply.Decided`/`ApplyDecided`, enveloppe `RenderDecidedApply` pour GDScript) ; `GodotShadowDistance` et `GodotUpscaler` sans application propre ; `VehicleMirrors` lit `Decided(GodotMirrorResolution)` ; dérogation Godot de l'export retirée ; `verify_render_look.gd` 35 PASS (f7c8bc17).
- Prompt 05 : `MirrorContent`, `MirrorShadows`, `StaticShadows` restent des `break` (plans 130/131) ; verdict final du palier unit non vu (seuls les 7 `ImpactAudioTests` en échec observés) → le 06 rejoue le palier complet.
- Prompt 06 : Unreal applique les valeurs décidées par l'hôte (`SetDecided`/`Decided`) ; `ApiVersionValue` 28 → 29 corrigé (oubli du 03, l'hôte refusait la création) ; build OK (d1070f89).
- Prompt 06 : 7 tests d'automation Unreal en échec (CameraAnchors, Wipers, Rubber, TireShape, Water, Cockpit, SimulatedControls), préexistants (mêmes échecs sur la base c9955b4d, 39 réussis) ; palier unit : 7 `ImpactAudioTests` préexistants, « oiseaux » instable sous charge.
- Prompt 08 : documentation de l'état actuel (`docs/ARCHITECTURE.md`, `docs/contrat-client.md`, README de l'hôte et d'Unreal) commitée (833daa42) ; paliers unit, architecture et docs verts hors 7 `ImpactAudioTests` préexistants ; `check_plans` 0 erreur ; suite headless complète non lancée. Plan non archivé : le 07 (preuves 10 et 11) attend une session console, reporté à la recette de campagne. Preuves 1 à 9 rejouées par la recette.

## Essai en jeu (une seule sollicitation finale)

Voir la fin de [contrat-preuves.md](contrat-preuves.md) : netteté de FSR 2 et TSR à 67 %, fluidité du plafond 120 i/s sous synchronisation variable, rétroviseurs à 75 % et ombres à 150 m (2 cascades), lisibilité des options. Preuves 10 et 11 en session console, à la recette de campagne.

## Prompts

- [Prompt 01 — Outil de mesure Unreal et référence avant](prompt-01.md) — Fait — exclusif machine
- [Prompt 02 — Référence Godot avant](prompt-02.md) — Fait — dépend de 01 — exclusif machine
- [Prompt 03 — Préréglages décidés par l'hôte et nouveaux réglages](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Planning de rafraîchissement et constante de petit décor](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Client Godot : valeurs décidées par l'hôte](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Client Unreal : valeurs décidées par l'hôte](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Mesures après](prompt-07.md) — Abandonné — mesures sur console abandonnées par décision de l'utilisateur
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 07

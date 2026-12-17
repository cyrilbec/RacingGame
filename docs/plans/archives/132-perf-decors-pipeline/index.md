# Chantier « perf-decors-pipeline » — index

Orchestrateur : Haiku, thinking low

Objectif : le coût en appels de dessin des petits objets du décor est borné par (zones × matériaux), pas par leur nombre : le cœur calcule un plan de regroupement publié par la description de scène, Godot l'applique au chargement, Unreal à l'import. Conception : `contexte.md`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 132-perf-decors-pipeline

## Règles communes

- Dépend du plan 128 (`perf-socle-reglages`) intégré dans `campagne/perf-affichage` : le prompt 01 fusionne cette branche et vérifie les symboles ; un symbole manquant est `Bloqué`. Le plan 131 touche aussi `Track/StageVisualLoader.cs` : le second fusionné rebase (prompt 05) ou le prompt 09 revérifie l'ordre.
- Aucun changement de physique ni de FFB ; règle dans le cœur, clients sans formule recopiée (`docs/ARCHITECTURE.md`, « Frontière client »). Seul le rang 117 est ajouté à la table des réglages ; pas de binaire versionné.
- Prompts en série ; mesures `exclusif machine` (session `>console` vérifiée par `qwinsta`, aucune autre instance Godot ou Unreal). Unreal plante en fenêtre sur cette machine (préexistant) : preuves Unreal sans fenêtre.
- Preuves : [contrat-preuves.md](contrat-preuves.md) ; un seuil faux est `Bloqué (échec : …)`, jamais élargi. Mesures dans `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (hors dépôt).
- Validation : après C#, `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer) ; jamais `verify.ps1`, `verify-quick.ps1` ni suite headless complète.

## Contrats figés

- [contrat-decor.md](contrat-decor.md) : planificateur du cœur (zone 120 m, instances dès 8, paquets de 200 000 triangles), cas de référence, publication `sceneryPlan`, application Godot et Unreal, réglage 117.
- [contrat-preuves.md](contrat-preuves.md) : preuve de chaque critère, commande, valeur attendue, essai final.

## Acquis

- Prompt 01 : campagne fusionnée (f7a6ea82, plans 128 et correctif `res://` intégrés, sans conflit) ; build 0 avertissement, palier vert hors 7 `ImpactAudioTests` préexistants. Noms réels : `RenderSettingTable.Preset` privé (`src/RacingGame.Host/Options/RenderSettingTable.cs`, avec `IsDecidedByHost`) ; Godot `RenderDecidedApply.Apply(…)` et `RenderScheduleState` dans `Assembly/` ; `FrameView.RenderSchedule.cs` dans `Host.Contract` ; occulteurs réellement inclus (374a2997).
- Prompt 02 : référence avant (79e8ead5, session RDP : temps relatifs seulement). Occultation active (184 occulteurs, 2 138 941 triangles) : poursuite 2 813 dessins / 3 007 objets, cockpit 2 731 / 3 033, médiane cockpit 10,58 ms, p99 19,51. Occultation coupée : poursuite 3 833 / 4 027, cockpit 3 649 / 3 951, médiane 11,40 ms, p99 17,53. Décor : 1 309 `MeshInstance3D`, 10 584 `MultiMeshInstance3D`, 1 234 surfaces. Aucune erreur `res://res:`, code de retour 0.
- Prompt 03 : `SceneryPlanner.Plan` (cœur, fonction pure) ; zone publiée par `SceneryPlan.ZoneMeters` (constante privée sinon) ; 10 tests `SceneryPlannerTests` rouges sur le stub puis verts, preuves 1 et 2 PASS (bornes ×10 : 4 groupes, 1 instance) (2370b57a).
- Prompt 04 : `GlbInfo.SceneryNodes`, `StageSceneInfo.Scenery`, clé JSON `sceneryPlan` ; scénario « décor : plan de regroupement publié » PASS ; Sebring : `sceneryPlan` 4 215 octets, description 2,5 s, **31 groupes merge, 0 instance, 105 nœuds regroupés** (sur ~1 309 `MeshInstance3D` : gain attendu faible, cas « moins de 15 % » du 07) ; nœuds mobiles lus dans `trackside_physics.json` ; écarts : ligne ajoutée à `Physics.Headless/gel.txt` (scénario refusé « hors gel »), `SceneryTimingBench` déclaré dans `determinisme-adaptateurs.txt` (RG2009) → à juger à la recette (960aceb2).
- Prompt 05 (8f2dedbd) : réglage 117 `GodotSceneryBatching` (hôte : `HostRenderData`, `RenderSettingTable` groupe World préréglage 1 aux quatre qualités, `OptionHelp`, en-tête C régénéré ; client : `RenderSettingsApply`, `RenderQualitySettings.SceneryBatching`) ; `Track/StageSceneryBatching.Apply(visual, plan.Scenery, distance)` appelé au début de `StageVisualLoader.Load` (non partagée) ; `StageMaterials.ParentChain` internal ; `StageOccluders` saute `rg_merged` ; nœuds créés sur le calque petit décor (filtrés par `MirrorContent`), tangentes normalisées, miroir (déterminant négatif) : indices et signe de w inversés ; build Godot OK ; palier architecture vert, unit 8 échecs (7 ImpactAudio + « oiseaux », non rejoué seul) ; palier non relancé après une correction de typage `ulong` du client ; plan 131 parqué, rien rebasé ; gel.txt, determinisme-adaptateurs.txt, doublons-formules.txt inchangés par ce prompt ; **application jamais exécutée** (prompt 06).
- Prompt 06 (6d905445) : preuve 5 PASS (`-Only scenery_batching`, 38 contrôles, 3 lignes PASS : Merge 3 surfaces/36 triangles/boîte conservée ; Instance 10, portée 200 + 120 = 320 ; borne ×10 : 4 nœuds après pour ×1 et ×10, 12 surfaces = 4 zones × 3 matériaux) ; `Apply` correct sans modification ; crochet `StageSceneryBatching.InstancesPlaced` (nul en jeu) + sonde `Track/StageSceneryBatchingProbe.cs` (le moteur sans rendu ne relit pas les transformations d'un MultiMesh) ; outils `capture-track-render.ps1 -Set`, `compare-captures.ps1` (vérifié sur images synthétiques), `measure-scenery-scale.ps1` (écrits, non lancés) ; palier : 7 ImpactAudio + 1 échec Host sous charge (nom non lu, « oiseaux » passe seul), architecture verte.
- Conclusion (plan abandonné, décision de l'utilisateur) : mesure Godot (prompt 08, session RDP) : 105 nœuds sur 800 regroupables (13 %), appels de dessin 2 361 → 2 363 en cockpit, chargement +3 s ; l'import Unreal n'a pas été fait ; branche non fusionnée et supprimée, travail non intégré à main.

## Essai en jeu (une seule sollicitation finale)

Voir la fin de [contrat-preuves.md](contrat-preuves.md) : apparitions des zones à distance, aspect des ombres des objets fusionnés, appels de dessin Unreal.

## Prompts

- [Prompt 01 — Synchro avec la campagne](prompt-01.md) — Fait
- [Prompt 02 — Référence avant (appels de dessin, objets, occultation)](prompt-02.md) — Fait — dépend de 01 — exclusif machine
- [Prompt 03 — Planificateur de regroupement du cœur](prompt-03.md) — Fait — dépend de 01
- [Prompt 04 — Description de scène : lecture du GLB et publication du plan](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Godot : réglage et application du regroupement](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Godot : occulteurs, vérification headless et outils de capture](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Unreal : regroupement à l'import](prompt-07.md) — Abandonné — gain mesuré nul
- [Prompt 08 — Mesures après](prompt-08.md) — Abandonné — gain mesuré nul
- [Prompt 09 — Finalisation](prompt-09.md) — Abandonné — gain mesuré nul

# Chantier « perf-socle-reglages » — contexte

Conception du plan 128 (campagne `perf-affichage`, premier plan). Jamais lu par un prompt. Sources : `artifacts/campagne/perf-affichage/fiche.md` (fait foi), `feuille-de-route.md` (plan 1), `etat.md` (décisions A1 à A7).

## Faits établis (2026-12-16, base `campagne/perf-affichage` = ecf40703)

- Un réglage de rendu suit : rang `HostRenderSetting` → ligne `RenderSettingTable` → aide `OptionHelp` → règles `OptionCatalog.RenderRules` → export `rg_host_render_setting` → `case` dans `RenderSettingsApply.cs` (Godot) et `RacingRenderSettings.cpp` (Unreal). Le contrôle « rendu : réglages traités par les deux clients » exige un `case` (ou `Effective(`/`Setting(`) par réglage que l'hôte n'applique pas lui-même (`RenderSettingTable.AppliedByHost`).
- Aujourd'hui les préréglages `Auto` sont tenus par les clients (`RenderSettingsApply.Effective(setting, [..])`, lignes de `RacingRenderQuality.cpp`) ; l'hôte n'en garde qu'une copie d'affichage (`PresetValue`). Seuls les réglages `AppliedByHost` sont décidés par l'hôte (`RenderSettingTable.Effective`).
- Godot : FSR 2 dès Moyen avec `Scaling3DScale = 1` (aucune réduction) ; `FrameRateLimit` jamais appliqué sans choix ; sonde de carrosserie à intervalle 2 en Haut ; rétroviseurs à 100 %. Unreal : `r.ScreenPercentage` 67/67/100/100 par préréglage, TSR, aucun plafond.
- `RacingPerf::Sample` journalise déjà `jeu_ms` et `rendu_ms` : ce sont les latences Reflex (n/d sans greffon), pas les temps de fil.
- `perf_ablation.gd` coupe la synchro verticale et le plafond d'images (`Engine.max_fps = 0`) : la mesure Godot ignore le plafond du préréglage.

## Décisions prises seul

- A1 à A7 de la campagne reprises telles quelles. A1 : export `rg_host_render_setting_effective` ; seuls les réglages de la campagne migrent (borné, réversible).
- A6 lue ainsi : les choix du plafond restent ceux de la table (A3 : rien ne disparaît) ; le préréglage Haut vaut 120 (fiche : concessions actives dans Haut), Ultra 0 ; réversible par une ligne de table. Décision du coordinateur : le défaut du réglage reste `Auto`, le préréglage Haut vaut 120 et Ultra 0 ; l'essai final doit mentionner le plafond de 120 i/s actif en Haut.
- `VerticalSync` **non migré** (feuille de route : migré) : aucun gain attendu et la valeur du projet Unreal est inconnue ; le préréglage reste « valeur du projet » dans les deux clients.
- `MirrorCadence` et `GodotBodyReflectionRefresh` deviennent `AppliedByHost` : l'hôte décide (préréglage compris) et publie `FrameView.RenderSchedule` ; les clients obéissent à `MirrorsDue` et `ProbeDue`, sans `case` ni formule. La sonde garde son rendu actuel, déclenché par `ProbeDue` à la place de `_bodyProbeFrame % intervalle` ; l'étalement par face reste au plan 130.
- Cascades et distance des ombres du soleil (`SunShadowCascades`, `SunShadowDistance`) sont appliquées ici, par les deux clients : le plan 131 n'a plus que le précalcul. `GodotShadowDistance` (existant) prime sur `SunShadowDistance` sous Godot s'il est choisi : règle dans l'hôte (`EffectiveRenderSetting` rend la valeur finale), le client applique seulement.
- Réglages sans effet tant que leur plan n'a pas fusionné : `StaticShadows` (plan 131) et `MirrorShadows` sous Godot (plan 130, A7) reçoivent un motif « Sans effet » dans `OptionCatalog.RenderRules` ; chacun de ces plans retire sa seule ligne. `MirrorContent` et `MirrorCadence` n'ont d'effet qu'avec le plan 130 (risque accepté : plan 130 parqué = options inertes).
- `SmallSceneryMeters` : constante du cœur `SceneRules`, copie `SceneConstants`, macro `RG_SMALL_SCENERY_METERS` (comme `RibbonCellMeters`) ; Godot la lit, Unreal la lira au plan 130 (aucun contrôle ne l'exige avant).
- Champs de la ligne `RG_PERF` ajoutés : `cpu_jeu_ms`, `cpu_rendu_ms`, `cpu_rhi_ms` (la feuille de route disait `jeu_ms`, déjà pris).
- `HostSettings.Open(dossier, moteur)` : l'hôte des réglages connaît le moteur (nécessaire au préréglage par moteur) ; défaut Godot.
- `rg_frame_view.h` est régénéré deux fois (prompts 03 puis 04), en série : pas de conflit.
- Plafond d'images : non appliqué quand `DisplayServer` est `headless` (les scripts `verify_*` ne ralentissent pas).
- Aucune parallélisation : mesures `exclusif machine`, une seule instance Godot ou Unreal à la fois, et fichiers client en série ; donc aucune synchro.
- Modèles : aucun Opus (choix d'architecture déjà pris par A1 et A2) ; contrat hôte en Sonnet high, mesures en Haiku.
- Les mesures s'ajoutent à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (hors dépôt, chemin absolu) par `Add-Content`.

## Suite

Plans 130 (rétroviseur et sonde, consomme `RenderSchedule`, `MirrorContent`, `MirrorShadows`, `SmallSceneryMeters`), 131 (précalcul des ombres, `StaticShadows`), 132 (décors : rangs 117 à 120 réservés), 133 (rang 121 réservé).
- Pas de banc de cadence au plan : le module de planning est dans le tick de présentation (décision du coordinateur) ; banc obligatoire seulement si le pas physique ou la boucle temps réel est touché.

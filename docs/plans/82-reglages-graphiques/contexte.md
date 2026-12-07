# Chantier « reglages-graphiques » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande

Utilisateur (ses mots) : « créer un autre plan avec un autre agent qui permet de gérer finement toutes les spécificités d'affichage graphique de chaque moteur. Alors, il faudrait que ce soit paramétrable dans le launcher. »

Plan rédigé sans pouvoir interroger l'utilisateur : la fiche (étape A) et le choix (étape D) ont été tranchés par l'agent de cadrage sur l'option recommandée ; les décisions qu'il pourrait vouloir changer sont listées en fin de fichier.

## Fiche de cadrage (étape A, choisie par l'agent)

- **Symptôme** : le launcher n'offre qu'un préréglage (Bas, Moyen, Haut, Ultra), le mode d'affichage et 22 interrupteurs d'effets. Impossible de régler l'échelle de rendu, l'anticrénelage, la qualité des ombres, de l'éclairage global ou des reflets, la distance de la végétation, la densité de l'herbe ou des particules, la limite d'images, la synchronisation verticale ; les réglages propres à Unreal (DLSS, génération d'images, lancer de rayons matériel, ombres virtuelles) ne se règlent que par la ligne de commande (`-rgfg=`) ou `URacingHostSettings`. Sous Unreal, 7 interrupteurs affichés n'ont aucun effet (`AlphaHash`, `Sdfgi`, `RoadProbes`, `SurfaceFamilies`, `FarShadows`, `Ssil`, `WindImpostors` : README du client Unreal).
- **Réussi si** : (mesurable) chaque réglage de `HostRenderSetting` et chaque effet est traité par chaque moteur auquel il s'applique et caché pour l'autre, sinon le scénario « rendu : réglages traités par les deux clients » échoue ; un réglage écrit par le launcher est relu par `rg_host_render_setting` à l'identique ; (essai en jeu) sur Imola, Godot puis Unreal, l'utilisateur change dans la page « Graphismes » l'échelle de rendu, l'anticrénelage, les ombres, la densité de l'herbe et des particules, relance, et voit chaque changement à l'écran et dans la ligne `RG_RENDER_SETTINGS` du journal.
- **Priorité** : clarté et fiabilité des réglages (un réglage affiché agit), puis coût du plan ; le coût GPU est le choix de l'utilisateur.
- **Hors périmètre** : application en direct pendant la partie (tout s'applique au prochain lancement, comme le préréglage) ; déplacement des tables de préréglages des clients vers l'hôte ; refonte du travail de fumée et de particules du plan 81 ; Unity ; nouvelle qualité d'effet (aucun nouveau shader).

## Faits établis (2026-12-07, base `campagne/clients-68-72` f98f524d)

- Catalogue : `OptionCatalog.Render.cs` (groupe `render`) : `render.quality` (choix), `render.display`, et un interrupteur `render.fx.<effet>` par valeur de `HostRenderEffect` (22, rang de bit figé). Tous `OptionApply.NextStart`. Le catalogue connaît le moteur (`HostContent.Engine`) et un dossier utilisateur par moteur : `render-settings.json` est déjà propre à chaque moteur.
- Magasin : `RenderSettingsFile` (`Version` 1, `Quality`, `Display`, `DisabledEffects`), `HostSettings.RenderQuality/RenderEffects/Set*`.
- Contrat : `IHostRenderSettings` (`HostRenderData.cs`) : `RenderQuality`, `DisplayMode`, `RenderEffects`, `IsRenderEffectEnabled`, chacun `[NativeExport]` ; seule implémentation `HostSettings` (via `IHostSettings`). API C 20 : `rg_host_render_quality`, `rg_host_render_effects`, `rg_host_display_mode`.
- Launcher : générique ; `OptionReader(catalog, groupes)` dessine tout descripteur ; la page « Partie » lit `["session","weather","car","view","render","simulation"]` (`MainWindow.axaml.cs` ~102). Le launcher rouvre le catalogue du moteur choisi (`LauncherModel.OpenEngine`).
- Godot : `RenderQualitySettings` (préréglage, masque, `Apply(viewport, look)` : mode d'échelle, MSAA, atlas d'ombres, distance d'ombre, SSAO/SSIL/SSR, `StageLook.Apply` en dernier). SDFGI posé par `WorldEnvironmentBuilder` (~60). Herbe : `GrassBlades.Refresh` (limite de densité). Végétation : `VegetationLodDistances`.
- Unreal : `RacingRenderQuality.cpp` (`Rows[4]`, `ApplyQuality`, masque `EEffect` écrit à la main, sans 6 rangs), appelé deux fois (sans puis avec `ARacingEnvironment`) après `SetOverallScalabilityLevel` (`RacingHostSubsystem.cpp` ~432-445). Génération d'images : `URacingHostSettings::FrameGeneration` et `-rgfg=`.
- Branche `feature/unreal-rendu-reglages` : déjà fusionnée dans la base (commit 4e08c362 : Haut à 100 %, flou nul, herbe 90 m) ; rien d'autre à reprendre.
- Garde-fou modèle : plan 80, « vocabulaire : deux clients » (`VocabulaireScenarios.VerifyBothClients`) : un `case Enum.Valeur` exigé dans Godot, une entrée dans Unreal, sinon échec.
- `HeaderGenerator` émet en `#define RG_<ENUM>_<MEMBRE>` les énumérations rencontrées dans `FrameView` ; `rg_frame_view.h` est vérifié au build (`RG0004`).
- Plan 81 (fumée et particules natives, écrit en parallèle) s'exécute avant celui-ci et réorganise les budgets de particules (`MaxRainDrops`, `MaxSprayParticles`, `MaxMistPuffs`, `MaxTireEmissions` côté Unreal aujourd'hui) ; le prompt 06 lit ses acquis.

## Options (étape C)

| Option | Principe | Verdict |
|---|---|---|
| 1. La plus simple | Ajouter des interrupteurs au masque `HostRenderEffect` | Écartée : ni niveaux ni valeurs (échelle, distances, densités), rien de propre à un moteur ; ne sert pas « finement ». |
| 2. La demande (retenue) | Énumération `HostRenderSetting` de réglages typés (entier, `-1` = suivre le préréglage), communs ou préfixés `Godot`/`Unreal`, lus par `IHostRenderSettings.RenderSetting` et `rg_host_render_setting` ; choix par moteur dans le catalogue ; garde-fou à deux clients | Retenue. |
| 3. Référence du domaine | Groupes de scalabilité d'Unreal (documentation « Scalability Reference » : `sg.ViewDistanceQuality`, `sg.ShadowQuality`, `sg.GlobalIlluminationQuality`, `sg.ReflectionQuality`, `sg.PostProcessQuality`, `sg.TextureQuality`, `sg.EffectsQuality`, `sg.FoliageQuality`, niveaux 0-3) projetés sur les deux moteurs | Reprise en partie (ombres, éclairage global, reflets en niveaux 0-3) ; seule, elle cache les spécificités demandées et force des équivalences Godot arbitraires. |
| 4. Variables brutes | Le launcher écrit des chaînes `cvar=valeur` / `ProjectSettings` passées au moteur | Écartée (éliminatoire) : rien de vérifiable, aucun garde-fou possible, l'hôte ne valide rien. |

## Décisions de conception

- Valeur entière unique par réglage ; `-1` (`HostRenderSettingValues.Auto`) = le préréglage décide ; `rg_host_render_setting` rend `-2` en erreur.
- Applicabilité par le nom : préfixe `Godot` = Godot seul, `Unreal` = Unreal seul, sinon les deux. Pour les effets existants : table `RenderSettingTable.GodotOnlyEffects` (les 7 sans effet sous Unreal), cachés pour Unreal.
- Choix discrets, « Préréglage » en tête ; densités et distances en % du préréglage (les tables de préréglage restent dans les clients).
- Enregistrement par nom de réglage (`settings` de `render-settings.json`, version inchangée, champ ajouté) ; valeur hors des choix = `Auto` à la lecture.
- Constantes C générées (`RG_HOST_RENDER_SETTING_*`, `RG_HOST_RENDER_EFFECT_*`) : Unreal remplace son `EEffect` écrit à la main.
- Nouvelle page du launcher « Graphismes » (groupes `render`, `render-image`, `render-light`, `render-world`) ; `render` quitte la page « Partie ».
- Génération d'images Unreal : `-rgfg=` prime, puis le launcher, puis `URacingHostSettings`.
- Une seule montée de `RG_API_VERSION` (prompt 01), +1 sur la valeur trouvée après fusion du plan 81.

## Pré-mortem (étape E)

- Un réglage écrit mais écrasé par le préréglage ou la scalabilité (Unreal applique `ApplyQuality` deux fois) → surcharges appliquées en dernier dans les deux appels, ligne `RG_RENDER_SETTINGS` des valeurs effectives, test d'automatisation Unreal sur les variables console.
- Un réglage affiché sans effet sur un moteur → applicabilité par préfixe et garde-fou « deux clients » (case exigé, absence exigée pour l'autre moteur).
- Valeur obsolète dans le fichier (choix retiré) → relue comme `Auto` (scénario).
- Plan 81 renomme les budgets → le prompt 06 part de ses acquis et s'arrête `Bloqué` si le plan 81 n'est pas fusionné.
- Rendu jugé faux → essai en jeu par moteur à la finalisation (liste dans le prompt 07).

## Décisions à confirmer par l'utilisateur

1. Application au prochain lancement seulement (pas en direct pendant la partie, même par le lien du launcher).
2. Choix discrets avec « Préréglage » en tête, pas de curseurs libres.
3. Densités et distances en % du préréglage (pas en valeurs absolues).
4. Liste des réglages et répartition par moteur (`contrat-reglages.md`) : pas de distance d'ombre sous Unreal (ombres virtuelles), pas de qualité de texture sous Godot.
5. Les 7 effets sans équivalent Unreal sont cachés pour Unreal, non transposés (par exemple `Sdfgi` n'est pas mappé sur Lumen : l'éclairage global Unreal passe par le réglage `GlobalIllumination`).
6. Page « Graphismes » séparée ; le groupe `render` quitte « Partie ».
7. Priorité de la génération d'images : `-rgfg=` > launcher > `URacingHostSettings`.

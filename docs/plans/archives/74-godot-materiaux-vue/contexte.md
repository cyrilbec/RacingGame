# Chantier « godot-materiaux-vue » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026) et règle de l'utilisateur : Godot et Unreal passent par la même interface (vue `RacingGame.Host`). Le plan 69 a publié dans la description de scène le classement par nom (familles, sol, herbe, feuillage) et laissé dans Godot, par arbitrage, les clés de `materials_look.json` « propres au rendu » (`opaque`, `road`, `hiddenNodes`, `flagNodes`, `familiesMinQuality`, `streaks`, `underpassCasters`, `lights`). Le plan 73 les a écartées de son périmètre (classe X de son inventaire). Ce plan les reprend : c'est le dernier endroit où Godot décide seul d'un classement de contenu.

## Fiche de cadrage

- Symptôme : Godot lit par expression régulière, dans `src/clients/RacingGame.Client.Godot/Track/` et `Assembly/`, une vingtaine de clés de `content/stages/<id>/materials_look.json` (`soil.match` et `soil.overrides` de Road Atlanta et Daytona, `grass.matte|tint|style|maxLuma|backlight`, `walls`, `water`, `fullDetail`, `opaque`, `road`, `hiddenNodes`, `flagNodes`, `streaks`, `underpassCasters`, `lights`, `slabs`, `roadLook`, `multilayer`, `vegetation`). L'hôte (`RacingGame.Frontend/Scene` : `MaterialClasses`, `SurfaceFamilyRules`, `StageSceneDescription`, JSON de description version 1) ne publie que le classement par nom (familles, sol, herbe, feuillage) et `look`. Unreal ne lit aucune de ces clés : les deux clients appliquent des règles différentes sur les mêmes circuits (par exemple `RATL_DIRT` est un sol sous Godot, un matériau quelconque sous Unreal ; `TREESHADOWS` est masqué sous Godot seul).
- Réussi si : cinq scénarios passent (Godot ne lit plus `materials_look.json` hors liste justifiée ; rôles et valeurs de la description égaux, au nom près, au classement qu'appliquait Godot sur Imola, Sebring, Road Atlanta, Daytona et Long Beach ; Unreal lit les champs publiés ; JSON natif égal à la description) et auraient échoué sur la base ; suite headless complète verte ; en jeu, Godot est identique à l'œil sur Imola, Sebring, Road Atlanta, et Unreal réimporté applique les mêmes rôles.
- Priorité : une seule interface et un écart de classification nul, puis aucun écart visuel sous Godot, puis la durée.
- Hors périmètre : toute version d'API de la campagne (v14, v15, v16 réservées) ; shaders et valeurs de rendu propres à un moteur ; `road_materials.json` et `materials.json` (lus aujourd'hui des deux côtés, voir « Décisions ») ; FMOD, rejeu hors ligne ; aucun test Godot ni Unreal lancé par les agents.

## Faits établis (6 décembre 2026, mesurés dans la copie du plan)

- Clés par circuit (`content/stages/*/materials_look.json`) : Daytona (`hiddenNodes`, `opaque`, `walls`, `grass{style,tint,matte}`, `soil{match,overrides}`, `multilayer`, `road`, `roadLook`, `flagNodes`), Imola (`fullDetail`, `walls`, `grass{…,maxLuma,backlight,matte,names}`, `soil{overrides}`, `roadLook`, `underpassCasters`), Long Beach (`opaque`, `streaks`, `fullDetail`, `water`, `fountainJets`, `lights`, `underpassCasters`, `multilayer`, `flagNodes`, `vegetation{alphaFloor,haut}`), Road Atlanta (`hiddenNodes`, `road`, `fullDetail`, `walls`, `grass{…}`, `soil{match,overrides}`, `roadLook`, `multilayer`, `underpassCasters`, `flagNodes`), Sebring (`streaks`, `slabs`, `flagNodes`, `grass{style,tint}`).
- Sites de lecture Godot : `Track/SurfaceFamilies.cs` (`ReadOpaque` ~48, `ReadRoad` ~71, `ReadHiddenNodes` ~101, `ReadFlagNodes` ~123, `ReadFamiliesMinQuality` ~137, `ReadStreaks` ~160) ; `StageMaterials.Grass.cs` (`ReadLookObject` ~116, `ApplySoilLook` ~139, `ApplyMatte` ~175, `ReadGrassTint` ~195, `ReadGrassStyle` ~214) ; `StageMaterials.Detail.cs` (`ReadFullDetail` ~44) ; `StageMaterials.Walls.cs` (`ReadWalls` ~23) ; `StageMaterials.Water.cs` (`ReadWater` ~193, `ReadFountainJets` ~201) ; `StageMaterials.Road.cs` (`ReadRoadLook` ~106) ; `StageMaterials.Slabs.cs` (~25) ; `StageMaterials.cs` (`ReadMultilayerOverrides` ~220) ; `VegetationField.Look.cs` (~11, ~42-56) ; `Assembly/WorldEnvironmentBuilder.cs` (`lights` et `underpassCasters` ~150-165). Ordre d'application : `Track/StageCatalog.cs` `LoadVisual` ~20-50.
- Déjà publié (plans 69 et 71) : `families`, `look`, `underpasses`, `soilMaterials`, `grassMaterials`, `foliageMaterials` (`MaterialClasses.Read`, `SurfaceFamilyRules`, `StageLookSettings`, `Underpass`). `MaterialClasses.Read` lit déjà `grass.names` : cette clé est donc rangée D (déjà publiée).
- Hôte : `StageSceneDescription.Describe` (`Frontend/Scene/StageSceneDescription.cs`) ; copie `SessionInfoBuilder.StageScene` (`Host/SessionInfoBuilder.cs` ~57) vers `StageSceneInfo` (`Host/SceneInfo.cs`) ; JSON `Host.Native/SceneDescriptionJson.cs` (`StageSceneJson`, contexte généré AOT) ; Python `tools/unreal/rg_scene.py` `describe_stage` (DLL puis repli `rg_bench --describe-stage`). `GlbInfo` (Frontend/Scene) lit les nœuds nommés et leurs maillages, et les noms de matériaux du GLB.
- Unreal : `tools/unreal/rg_ground_import.py` `classify` (~36) et `rg_grass.py` (~314) lisent `families`, `soilMaterials`, `grassMaterials`, `foliageMaterials` ; aucun script ne lit les autres clés.
- Le plan 72 interdit à Python de lire `materials_look.json` ; ce plan lui donne ce qu'il lui faut par `rg_scene`.

## Options

- Retenue : l'hôte classe (même regex, même ordre, noms de matériaux et de nœuds du GLB), publie des rôles (listes de noms) et des valeurs (réglages numériques de contenu) par champs ajoutés au JSON version 1 ; une clé qui ne classe aucun nom et règle un budget ou un shader propre à Godot reste lue par Godot, dans une liste justifiée que le scénario A contrôle.
- Écartée A (tout publier, y compris budgets et LOD de la végétation) : fige dans le contrat des réglages sans équivalent Unreal (Nanite) ; coût sans gain.
- Écartée B (laisser Godot lire le fichier, copier la lecture dans le script Unreal) : recrée la double règle que la campagne supprime.
- Écartée C (publier les expressions régulières) : chaque moteur ferait son classement ; l'écart de nom (assainissement des noms par l'import) reviendrait.

## Pré-mortem

- Écart de classement : Godot teste le nom du matériau importé, l'hôte celui du GLB. Garde-fou : scénario B sur cinq circuits avec listes en dur obtenues en appliquant les anciennes expressions aux noms du GLB (prompt 02), puis `Bloqué (décision)` si un nom contient un caractère qu'un import assainit.
- Un rôle publié mais non appliqué par Unreal : scénario C (champ lu par les scripts) et mention « Essai final » (réimport `prepare.ps1 -Force`).
- Régression visuelle sous Godot : valeurs transcrites à l'identique (bornes et défauts du code Godot), build du client, essai en jeu Imola, Sebring, Road Atlanta.
- Dérive du JSON natif : scénario D.

## Décisions

- Aucune version d'API : champs ajoutés au JSON de description version 1 (même export `rg_content_describe_stage`). Si un export natif nouveau devenait nécessaire, c'est une question ouverte à poser à l'utilisateur, pas une version à réserver (v14, v15, v16 sont prises).
- `road_materials.json` (genres route et vibreur) et `materials.json` (multicouches) : lus par les deux clients avec la même clé, sans règle de nom propre à Godot ; rangés O par l'inventaire sauf écart mesuré ; signalés au rapport final.
- Les conditions de rendu (matériau opaque, déjà converti, qualité atteinte) restent dans le client : la description ne publie que la correspondance de nom ou de nœud et les valeurs de contenu.
- Pas de banc : la description est lue une fois à la composition ; le plan ne touche ni la boucle temps réel ni le pas.

## Questions ouvertes

- Noms de nœuds : l'import Godot assainit certains caractères (`.`, `:`, `/`) ; le prompt 01 mesure les noms concernés (`hiddenNodes`, `flagNodes`) et le prompt 04 s'arrête sur un `Bloqué (décision)` si un nom diffère.
- Effets sans équivalent Unreal (traînées de famille, eau de ville, drapeaux animés) : lus par le script, appliqués ou déclarés `[moteur]` dans `UnrealNotRead` avec raison ; l'utilisateur tranche à l'essai final.
- Export natif supplémentaire : aucun identifié.

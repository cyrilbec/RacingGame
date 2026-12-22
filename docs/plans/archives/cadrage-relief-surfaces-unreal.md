# Cadrage : relief des surfaces Unreal

**Statut** : décidé (C, Imola hors périmètre) ; plan 122 clos sans être lancé le 2026-12-14, absorbé par [cadrage-realisme-rendu-circuits.md](../etudes/cadrage-realisme-rendu-circuits.md) (relief des sols et des murs repris, branche vibreurs abandonnée)
**Date** : 2026-12-13

## Symptôme

Sous Unreal, les surfaces des circuits paraissent plates : gravier et bas-côtés, vibreurs sans épaisseur, murs et bordures, chaussée sans grain en lumière rasante. Les maillages viennent de glTF pensés pour des moteurs anciens ; le relief n'est simulé que par les normales. Le rendu est par ailleurs au plafond de UE 5.8 (Lumen matériel, VSM, Nanite, Substrate) : le gain restant est dans le contenu.

## Réussi si

- Scénario / mesure :
  - Headless : le profil des vibreurs publié aux clients est identique au bit à celui de `KerbTeethField` (4 circuits) ; les amplitudes de relief par classe sont publiées par le cœur et lues par les deux clients ; contrôles de frontière verts (« formules en double », « aucun client ne cite l'autre », « client Godot sans fichier de contenu »).
  - Import : amplitude ≤ plafond de la classe, sinon échec (`stageRender.displacement`, contrat du plan 86).
  - Planche `capture-track-render.ps1` (Haut, Sebring, Daytona, Long Beach, Road Atlanta) : relief coupé et actif côte à côte sur des vues rasantes par classe ; aucune ligne `LogMaterial Error` ni cvar absente.
  - Coût : `gpu.txt` de la planche, relief actif en Haut ≤ +1,0 ms par rapport au relief coupé à Sebring (plafond proposé, à confirmer au prompt de mesure) ; relief coupé = référence ± 0,1 ms.
- Essai en jeu : Sebring, Porsche 992 GT3 Cup, Haut, soleil bas. Vue capot et intérieure : dents des vibreurs visibles et en phase avec ce que transmet le FFB ; à l'arrêt en vue rasante, gravier, terre et murs en relief ; ni fissure, ni clignotement, ni roue qui flotte ou s'enfonce.

## Priorité et hors périmètre

- Priorité : coût GPU d'abord. Le relief se règle par préréglage et se coupe ; la cadence n'est jamais sacrifiée.
- Hors périmètre : Imola (ni `kerbs.json` ni vues de capture) ; géométrie de la chaussée (normales seules, ≤ 3 mm) ; physique et contenu (`content/` non modifié) ; végétation.

## Contraintes dures

- Rendu seul : aucun effet sur le contact des roues ni sur la boucle à 2 000 Hz ; sortie de l'hôte identique au bit pour la physique.
- Frontière client : toute amplitude ou profil utile aux deux clients se publie par le cœur (description de scène ou constante du contrat), jamais recopié ; les valeurs codées en dur des shaders Godot passent sur la valeur publiée.
- Un réglage reste neutre quand il est coupé (coût et image de référence).

## État existant (fichiers et symboles ; repris par /write-plan)

- Classement et maîtres : `rg_ground_import.classify` / `reparent_stage_materials` (multicouche → `M_RgMultilayer`, sol → `M_RgGroundSimple`, feuillage → `M_RgFoliage` ; la route garde son `M_GLTF`) ; maîtres créés par `rg_ground_materials.build_all` (tous `used_with_nanite`) ; calques `rg_layer_materials.build_all` (`MF_RgSoilDetail` : relief procédural par normales) ; murs par `rg_look_import.LookImport.surface` → `M_RgSurfaceLayers`.
- Classes du sol : `rg_ground_scan.classes_of` (herbe par `grassMaterials`, gravier par nom, sinon terre ; vibreur = `roadMaterials` de kind `kerb` via `rg_scene.road_names`). Jumeaux `<MI>_Scan` : `rg_ground_scan.build_twins`, choisis par `RacingRender::ChooseGroundMaterial` (`RacingGroundLook.cpp`) ; route et vibreur y sont recréés en instance de `M_RgGroundSimple`.
- Nanite : `import_content.configure_stage_mesh` (opaques seulement ; `keep_full_detail` et le vent l'excluent). Seule cvar posée : `r.Nanite.ProjectEnabled` (`DefaultEngine.ini`). Aucune tessellation, POM ni WPO sur sol, route et murs.
- Cartes de hauteur Poly Haven : importées en `TC_DISPLACEMENTMAP` par `rg_polyhaven_import.py` (`polyhaven.json`), lues par aucun maître.
- Plafonds par classe : `docs/plans/archives/86-rendu-contenu/contrat-sol.md` (route et `kerb_paint` 3 mm, `grass_ground` 30, `dirt` 20, `gravel` 15, murs 0). Sonde S5 du plan 86 négative (aucun déplacement visible, cause non établie : Material Attributes ou capture sans tessellation).
- Godot : relief codé en dur, `Track/SoilGround.gdshader` (POM, `relief` 0,03 m, contre 15 mm au contrat), `Track/GrassGround.gdshader` (0,0045 / 0,018 m), `Track/KerbDetail.gdshaderinc` (`KERB_PAINT_HEIGHT` 0,002 m). Non publié par le cœur.
- Vibreurs physiques : `kerbs.json` (Daytona, Long Beach, Road Atlanta, Sebring) lu par `StagePackage`, `KerbStripDefinition` (HalfWidthMeters, PitchMeters, HeightMeters, phase, points) → `KerbTeethField` (`src/RacingGame.Physics/Track/KerbTeeth.cs`) ; Sebring : 8 mm, pas 0,3 m. Absent de la description de scène.
- Réglages : `HostRenderSetting` (`HostRenderData.cs`, rangs 37 `UnrealNaniteDisplacement` et 38 `UnrealDisplacementDetail` réservés), `RenderSettingTable` (libellés, `UnrealPreset`), `OptionHelp.cs`, en-tête `rg_frame_view.h` par `RacingGame.HeaderGenerator`, publication dans `URacingHostSubsystem::Apply` (liste de rangs explicite), application dans `RacingRender::ApplySettings` ; valeurs Auto C++ dans `RacingRenderQuality.cpp`, à garder alignées sur `UnrealPreset`. Procédés procéduraux comparables : `ARacingRibbons`.
- Mesure : `RG_PERF` (`RacingPerf::Sample`, en conduite) ; `RG_CAPTURE` et `gpu.txt` par vue (`capture-track-render.ps1`, vues dans `tools/godot/capture_track_views.json`, `-Compare` = planche sans écart chiffré).

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Parallaxe (cartes Poly Haven, relief procédural) | Grain rasant sur sols et murs ; silhouettes plates ; vibreurs inchangés | ~4, Sonnet | Faible | Non |
| B. Déplacement Nanite par classe, plafonds du plan 86 | Vrai relief ombré partout ; vibreurs à 3 mm tirés de la texture, contre 8 mm sentis | ~7, Sonnet sauf sonde | Élevé : S5 négative, bugs signalés en 5.7–5.8 | Non |
| C. On voit ce que la roue touche | Vibreurs en géométrie issue du profil physique publié ; sols et murs par déplacement Nanite si la sonde réussit, sinon parallaxe ; chaussée par normales | ~8, dont 1 de contrat | Moyen : repli prévu ; API C étendue | Non |

## Option retenue et pourquoi

C. Les simulateurs du commerce modèlent les vibreurs avec la géométrie qui sert au contact ; ici le profil existe déjà côté physique (`KerbTeethField`), le publier supprime l'écart entre l'image et le FFB et sert aussi Godot. Pour les sols et murs, la sonde rejouée tranche entre déplacement Nanite et parallaxe : le plan ne dépend pas de son issue. La publication des amplitudes par le cœur est imposée par la frontière client dans tous les cas.

## Mesures préalables (premier prompt du plan)

1. Référence : planche Haut sur les 4 circuits avec des vues rasantes par classe ajoutées (gravier, terre, herbe, vibreur, mur) et `gpu.txt` ; fixe le plafond de coût.
2. Sonde S5 rejouée : matériau Substrate natif (sans Material Attributes), sortie de déplacement, réglage de déplacement Nanite du maillage, `r.Nanite.Tessellation` ; preuve = écart visible en capture, relief coupé contre actif. Issue consignée dans l'index : Nanite ou parallaxe pour la suite.

## Pré-mortem : causes et contre-mesures

- Sonde encore négative → repli parallaxe décidé dès le prompt 1, sans prompt perdu.
- Vibreurs procéduraux décalés du maillage d'origine (flottent, s'enfoncent, scintillent) → hauteur posée sur la surface de l'hôte ; critère d'écart vertical en vue rasante ; repli : relief dans le matériau du vibreur.
- Dents visuelles déphasées des dents physiques → mêmes valeurs publiées ; scénario d'identité au bit.
- Fissures aux coutures des maillages AC sous déplacement → déplacement centré (gris moyen = 0), amplitudes bornées, vue de contrôle des coutures sur la planche.
- Relief invisible sur la planche (vues trop lointaines) → vues rasantes ajoutées au prompt 1.
- Surcoût au-delà du plafond → réglage par préréglage (Coupé en Bas), distance d'atténuation, mesure à chaque prompt de rendu.
- Réglage ignoré par Unreal (rang absent de la liste de `URacingHostSubsystem::Apply`) → critère : `RG_RENDER_SETTINGS` montre la valeur choisie au lanceur.
- Valeurs Auto divergentes entre `UnrealPreset` et `RacingRenderQuality.cpp` → les deux modifiées au même prompt.
- Godot change d'aspect quand il lit la valeur publiée (gravier 30 → 15 mm) → décision ci-dessous ; capture Godot avant et après.

## Questions ouvertes

- Plafond de coût : +1,0 ms GPU en Haut à Sebring, à confirmer avec la mesure de référence.
- Amplitude publiée pour le gravier : 15 mm (contrat du plan 86) ou 30 mm (Godot actuel) ? À trancher à l'écriture du plan.
- Hors chantier, à vérifier : les rangs 24 à 35, 46 et 95 à 99 seraient absents de la publication de `URacingHostSubsystem::Apply` (choix du lanceur ignorés sous Unreal).

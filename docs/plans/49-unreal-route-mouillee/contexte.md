# Chantier « unreal-route-mouillee » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Suite du plan 46 (archivé, `docs/plans/archives/46-unreal-lumiere/`, section « Suite », point 1).

## Fiche de cadrage (2026-12-04)

- **Symptôme** : sous la pluie, la route du client Unreal reste sèche et uniforme. Pas de trajectoire gommée, pas de film d'eau ni de flaques, pas de traces de pneus. Godot montre les trois, à partir des données que l'hôte calcule déjà.
- **Réussi si** : planches `route` (états `gomme`, `humide`, `mouille`) où l'on voit la trajectoire gommée, l'assombrissement du film, l'eau stagnante en miroir avec ses anneaux de gouttes, et les traces. Scénario « natif : état de route » vert. Essai en jeu : Porsche 992 Cup à Imola, pluie constante, détrempé : flaques réfléchissantes animées, film qui ruisselle, traces qui restent.
- **Priorité** : le rendu d'abord. Les planchers de cadence du plan 46 sont mesurés, pas imposés (décision de l'utilisateur).
- **Hors périmètre** : humidité du bord de piste (herbe, terre, vibreurs hors calque) → plan « sols et végétation » ; `VehicleVisualInfo` → plan carrosserie ou dégâts ; gerbes, pare-brise → plan pluie.
- **Dette du plan 46 ignorée** (décision de l'utilisateur) : les planches en 1536×864 viennent du bureau à distance, pas d'un défaut.

## Faits établis (2026-12-04, worktree depuis `racinggame-github/main` 9d4748f)

- L'hôte calcule tout côté C#. Maillage de la superposition : `StageInfo.OverlayMesh` (Task, positions et normales en repère moteur, UV = (station m, décalage m), sommets à +1 cm, construit au `Compose`) (`src/RacingGame.Host/SessionInfo.cs` l.27-45). Grilles : `RubberGridInfo`, `WaterGridInfo` (l.48, l.51). Textures repliées : `HostBuffers.RubberTexture` (RGB8), `HostBuffers.WaterTexture` (R8) (`HostBuffers.cs` l.40-43), copiées dans `GameHost.Tick.cs` l.172-192. Traces : `HostBuffers.SkidPoints` (`SkidPointView`, Pack 4, 36 octets), vidées à chaque tick (`GameHost.Tick.cs` l.195-215, file de 16 384).
- L'API C (version 2, 18 exports) ne publie que `ground.rubber_revision`, `ground.water_revision` et `ground.skid_point_count` (`rg_frame_view.h` l.254-258). Ni maillage, ni textures, ni points.
- Grille de gomme : 0,5 m × 0,125 m. Grille d'eau : 0,5 m × 0,25 m. Imola : 9 881 × 192 cellules, longueur ≈ 4 940 m, demi-largeur ≈ 12 m (`FrontiereChargementPisteScenarios.cs` l.28-29). Repli : largeur ≤ 16 384 (`RubberOverlayGeometry.cs` l.69-120).
- Godot : `Track/RoadState.gdshaderinc` (formules gomme, eau, anneaux), `Track/RoadStateTextures.cs` (envoi au plus toutes les 0,25 s quand la révision change), `Track/SkidMark.gdshader` et `SkidMarkRenderer.cs` (16 blocs × 2 048 quads en anneau). Densité de pluie = `hud_intensity_percent / 100` (`RacingGameRoot.cs` l.351). `Wetness` (gomme mouillée) n'est jamais réglée côté Godot : elle vaut 0.
- Unreal : la route importée n'est identifiée par aucun nom ni matériau (`tools/unreal/import_content.py`). Substrate est actif (plan 46, prompt 13). Matériaux générés par `tools/unreal/rg_materials.py` et `build_materials.py`.
- Demi-précision : les UV des maillages Unreal sont souvent stockées en 16 bits. À 4 940 m, le pas d'un flottant 16 bits vaut 4 m : une station brute en UV serait inutilisable.

## Options comparées

| Option | Contenu | Verdict |
|---|---|---|
| Minimal sans API | Humidité globale sur un calque uniforme | Écartée : ni gomme, ni flaques localisées, ni traces ; inférieure à Godot |
| Parité Godot | API v3 + calque reproduisant les formules Godot | Comprise dans l'option retenue |
| **AAA (retenue)** | Parité, plus anneaux et impacts de gouttes, ruissellement le long de la pente, reflets Lumen sur l'eau stagnante, qualité par préréglage | Choisie par l'utilisateur |

Modification des matériaux importés de la route : écartée, car la route n'est pas identifiable à l'import. La superposition de l'hôte couvre exactement la bande de route.

## Décisions de conception

- **Décalques maillés DBuffer** sur le maillage de la superposition, au lieu d'un calque translucide. Couleur, rugosité et normale entrent dans le GBuffer avant l'éclairage : Lumen éclaire et reflète la route mouillée comme une surface opaque. Une translucidie aurait de mauvais reflets Lumen.
- **Trois sections par bloc** (couleur, surface, normale) : chaque groupe d'attributs du décalque a sa propre opacité. Une chaîne de `lerp` sur une base inconnue s'écrit exactement sous la forme base·(1−O) + C. Les formules de Godot se reportent donc sans approximation, sauf la spéculaire (base supposée à 0,5, valeur par défaut d'Unreal).
- **Blocs de 64 m en station**, base dans les données de primitive (Custom Primitive Data) : la station locale reste sous 70 m, où le pas en 16 bits vaut 3 cm, ce qui suffit pour des cellules de 0,5 m. Pas de dépendance à la précision des UV.
- **Expérience décisive au prompt 04** : décalque maillé sur `UProceduralMeshComponent` sous Substrate, vérifié avec un motif de diagnostic. Replis contractuels si invisible : décalque GBuffer, puis `UStaticMesh` construit à l'exécution.
- `Wetness` (gomme mouillée) = `look.off_road_wetness` de l'hôte : écart voulu avec Godot, où elle vaut toujours 0.
- Nouvel ensemble d'états de capture `route` (`gomme`, `humide`, `mouille`) avec niveau de gomme 1 et eau initiale imposée, pour que la gomme et l'eau existent dès la première image.

## Pré-mortem

- Décalque invisible (procedural mesh, Substrate, sens des faces) → prompt 04 en expérience, matériau `TwoSided`, replis écrits.
- Station imprécise (bandes en escalier loin du départ) → blocs de 64 m, et motif de diagnostic contrôlé à l'œil sur une vue lointaine (`ligne`).
- Eau absente en capture (révision 0, eau pas encore simulée) → état `mouille` avec `initialWater` = 3 (détrempé), plus la ligne `RG_ROAD textures` dans le journal.
- Flaques en miroir sans reflet (Lumen ne trace pas, rugosité tronquée) → prompt 09 sur les reflets, avec planche Haut contre Ultra.
- Normale de route aplatie partout → section normale séparée, d'opacité nulle hors eau stagnante et hors film animé.
- Coût GPU des anneaux → réglage par préréglage (Bas sans effet), `gpu_ms` relevé.

## Suite

Le plan suivant de la liste du 46 : carrosserie (Substrate, film d'eau de la carrosserie, `VehicleVisualInfo`).

## Décisions

- 2026-12-04 : option AAA, bande de route seule, rendu prioritaire sur la cadence (utilisateur).

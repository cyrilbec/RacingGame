# Dashboards décrits en JSON : plan à valider

Statut : proposition, aucune modification de code. Objectif : toute dashboard est décrite dans `vehicle.json` (`dashboardDisplay`, `lapTimerDisplay`), validée par `vehicle.schema.json`, évaluée par l'hôte et dessinée telle quelle par chaque client ; plus aucun gabarit codé (`generic`, `gt3`, `amg`, `lapTimer`).

## 1. Principe

- **Hôte** : compile la description au chargement (modèles de texte, conditions, couleurs), puis à chaque image calcule pour chaque élément visible son texte, ses couleurs, sa fraction et sa visibilité, à partir d'un catalogue de sources nommées. Aucune branche par véhicule ni par mise en page.
- **Client** : reçoit la géométrie dans `SessionInfo` (une seule fois) et les valeurs dans `FrameView` (par image) ; il dessine des primitives (rectangle, texte, barre, arc, LED, image). Il ne formate ni ne compare rien.
- Le bandeau de notification (« valeur changée ») reste une donnée d'événement : son cadre est décrit en JSON (`notice`), le texte vient des événements comme aujourd'hui.

## 2. Schéma JSON retenu

Écran (`dashboardDisplay`, `lapTimerDisplay`, même définition `$defs/dashboardScreen`) :

| Clé | Rôle |
|---|---|
| `node`, `widthPixels`, `heightPixels`, `uvOrigin`, `uvSize`, `uvTransposed` | inchangés |
| `background` | couleur de fond (défaut `#040508`) |
| `colors` | palette nommée de l'écran : `{ "label": "#9EABBD", … }` ; toute couleur est un nom de la palette ou `#RRGGBB[AA]` |
| `pages` | **obligatoire** : `[{ "id": "race1", "elements": [ … ] }]`, ids distincts |
| `firstPage` | id d'une page (défaut : la première) |
| `layers` | groupes dessinés sur toutes les pages, après la page, dans l'ordre : `{ "when": cond, "hidesPage": bool, "elements": [ … ] }` ; un calque actif `hidesPage` masque la page et les calques qui le précèdent |
| `notice` | cadre de la notification : `x, y, w, h, color, stroke, strokeWidth, textColor, size, textY, padding, align, maxLines, fade` |

Élément (champs communs `type, x, y, w, h, when, cases`) :

| `type` | Champs propres | Publié par image |
|---|---|---|
| `rect` | `color` (remplissage), `stroke`, `strokeWidth` | couleurs |
| `text` | `text` (modèle), `size`, `align` (`left`, `center`, `right` ; `x` = bord gauche, centre ou bord droit, `w` = largeur de la boîte), `font` (`default`, `sevenSegment`), `maxLines`, `missing` (défaut « — »), `color` ; `y` = ligne de base (haut des chiffres en `sevenSegment`) | texte, couleur |
| `bar` | `value`, `direction` (`right`, `left`, `up`, `down`, `centered` de −1 à 1), `color`, `track` | fraction, couleurs |
| `arc` | `value`, `startDeg`, `endDeg`, `thickness`, `color`, `track` | fraction, couleurs |
| `led` | `color` (disque inscrit dans la boîte) | couleur |
| `image` | `image` (chemin relatif au paquet), `color` (teinte) | couleur |
| `segments` | `count`, `gap`, `value`, `zones: [{ "above": n | "aboveSource": s, "offset": n, "color": c }]`, `unlitAlpha` ; **développé par l'hôte** en `count` rectangles | couleur par segment |
| `pageDots` | `radius`, `gap`, `align`, `color`, `currentColor` ; **développé par l'hôte** en une LED par page | couleur par point |

- **Valeur** : `value: { "source": s, "min": n | "minSource": s, "max": n | "maxSource": s }` → fraction bornée (min > max inverse l'échelle).
- **Modèle de texte** : littéral avec `{source}`, `{source:format}`, `{source*k+o:format}` ; formats : numérique .NET (`0`, `0.0`, `+0.00;-0.00;0.00`), `int` (troncature), `time` (`m:ss.000`), `minutes` (`N min SS s`), `gear` (`R`, `N`, rapport). Une source absente remplace tout le texte par `missing`, ou seulement le groupe `[ … ]` qui la contient. `{{ }} [[ ]]` échappent.
- **Condition** (`when`, `cases[].when`) : `{ "source": s }` (disponible et > 0,5) ; `{ "source": s, "available": bool }` ; `{ "source": s, "op": "<|<=|>|>=|==|!=", "value": n }` ou `"ref": s, "offset": n` (comparaison à une autre source) ; `{ "blinkHz": f }` (phase allumée) ; `{ "page": id }` ; `{ "source": s, "changedWithinSeconds": t }` ; `all`, `any`, `not`.
- **Cas** : `cases: [{ "when": cond, "text"?, "color"?, "stroke"?, "track"?, "fraction"?, "hidden"? }]`, le premier vrai s'applique.

Exemple court (rapport rouge clignotant au limiteur, calque stand) :

```json
"dashboardDisplay": {
  "node": "Asset/Cockpit/Display", "widthPixels": 1024, "heightPixels": 390,
  "colors": { "white": "#F2F7FF", "red": "#FF331F", "pit": "#05611F" },
  "pages": [{ "id": "race", "elements": [
    { "type": "text", "text": "{gear:gear}", "x": 512, "y": 268, "w": 484, "size": 205, "align": "center", "color": "white",
      "cases": [{ "when": { "all": [{ "source": "revLimiter" }, { "blinkHz": 8 }] }, "color": "red" }] },
    { "type": "text", "text": "[{oilTempC:0}°] / [{waterTempC:0}°]", "x": 20, "y": 360, "size": 24, "color": "white" }
  ]}],
  "layers": [{ "when": { "source": "pitLimiter" }, "hidesPage": true, "elements": [
    { "type": "rect", "x": 0, "y": 0, "w": 1024, "h": 390, "color": "pit" },
    { "type": "text", "text": "{speedKph:0} / {pitLimitKph:0} km/h", "x": 512, "y": 200, "w": 1024, "size": 96, "align": "center", "color": "white" }
  ]}]
}
```

## 3. Catalogue de sources

Les 29 signaux actuels (mêmes noms, mêmes indices), puis :
`idleRpm, redlineRpm, pitLimitKph, waterAlarmC, oilAlarmC, rpmFraction, upshiftFraction, fuelLiters, fuelUsedLiters, fuelPerRunLiters, fuelFlowLitersPerMinute, fuelRangeSeconds, engineOff, engineMapCount, engineMapFraction, runTimeSeconds, lapTimeSeconds, lastRunSeconds, stageElapsedSeconds, timerSeconds, bestSeconds, deltaSeconds, predictedSeconds, stageWaiting, stageRunning, stageFinished, stageProgress01, checkpointsPassed, checkpointCount, pageIndex, pageCount` ;
par roue (suffixe `.fl .fr .rl .rr`) : `tireTempC, tirePressureBar, tireWear01, brakeTempC, tireOptimalMinC, tireOptimalMaxC, flatSpotMm` ;
texte : `engineMapName`.
Liste dans `Physics/Dashboard/DashboardSource.cs` (validation), jumelle `DashboardSourceId` dans le contrat, `enum` du schéma.

## 4. Ajouts au contrat (`RacingGame.Host.Contract`, sans logique)

- `DashboardDisplayInfo` : retrait de `Layout` ; ajout de `Background`, `PageLayouts` (`DashboardPageInfo(Id, Elements)`), `Layers` (éléments des calques, à plat), `Notice` (`DashboardNoticeInfo`).
- `DashboardElementInfo(Kind, Slot, X, Y, Width, Height)` + `FixedText, FontSize, Align, Font, MaxLines, StrokeWidth, Direction, StartDegrees, EndDegrees, Thickness, ImagePath` ; énumérations `DashboardPrimitiveKind` (Rect, Text, Bar, Arc, Led, Image), `DashboardTextAlign`, `DashboardFont`, `DashboardBarDirection`.
- `FrameView` : `DashElementView { Utf8Text32 Text; HudColor Color, Secondary; float Value; byte Visible; }`, `DashElements` (160 au plus, 7,7 Ko), `DashboardScreenView.Elements`, `DashboardScreenView.LapTimerPage` ; `FrameView.CurrentVersion` 22 → 23. `Slot` d'un élément = indice global dans `Elements` (écran principal d'abord ; dans un écran, calques puis page, les pages se partageant la même plage).
- `DashboardSourceId` : constantes du catalogue.
- Pas de nouvelle méthode d'interface : `RG1003` inchangé. `rg_frame_view.h` à régénérer (`HeaderGenerator --write`).

## 5. Suppressions

- Godot : `GenericDashboardScreen`, `Gt3DashboardScreen`, `AmgDashboardScreen`, `LapTimerDashboardScreen`, le `switch` de `DashboardScreen.Create`, `DashboardScreenLimits`. `DashboardScreen` devient l'unique interprète (primitives + police sept segments déplacée dans un utilitaire de dessin générique).
- Hôte : `PublishGt3`, `PublishAmg`, `PublishGeneric`, `PublishTimer` et les formats qui ne servent qu'à eux ; suivi carburant et chrono déplacé dans `DashboardSourceValues` ; nouveau `DashboardScreenProgram` (évaluation).
- Physique : `DashboardLayout`, `DashboardPage`, `Layout` et sa valeur par défaut `generic`, `EffectivePages`.
- Contrat : `DashboardLayoutId`, `DashboardPageId`, `PresentationConstants.Gt3BiasBarSeconds` (porté par le JSON : `changedWithinSeconds: 3`).
- Gardés, transitoires pour Unreal jusqu'à son adaptation : `DashSlot`, `Slots`, `Wheels`, `DeltaSeconds` ; seuls les créneaux communs (`PublishCommon`, `PublishWheels` sans cas `gt3`) restent écrits.
- Schéma et README de `content/vehicles` : `layout` et l'énumération des pages remplacés par la définition ci-dessus.

## 6. Migration des véhicules

| Véhicule | Écran actuel | JSON |
|---|---|---|
| `porsche_992_gt3_cup` | `gt3` (race1, race2, qual) | transcription à l'identique des coordonnées de `Gt3DashboardScreen` (colonnes, pneus en kPa, calques stand, carburant bas) ; même bloc que la GT3 R |
| `2024_porsche_992_gt3_r` | `gt3` + `lapTimer` | idem ; second écran : deux textes `sevenSegment` (`{timerSeconds:time}` ; écart, « FIn », « PrEt » par cas) |
| `mercedes_amg_gt3` | `amg` (drive, tyres, timing) + `lapTimer` | bandeau ABS/TC/MAP/BB en calque, pages transcrites, bannières moteur et carburant, calque stand ; chrono comme ci-dessus |
| `indycar_2026_road` | `generic` (race, tyres, timing) | barre de régime en `segments` (zones vert, orange à `upshiftFraction − 0,12`, rouge), puces, ligne du chrono par cas, pied de page avec `pageDots`, calque « moteur coupé » qui masque la page |

## 7. Écarts et écrans non reproduits à l'identique

- Pages `engine` et `setup` du gabarit `generic` : offertes par aucun véhicule, non migrées.
- Texte de notification multiligne : `maxLines` reproduit le rendu GT3 ; aucun autre écart attendu.
- Source absente : affiche `missing` au lieu de « 0 » pour vitesse et régime (aujourd'hui 0 par défaut).
- Barre de répartition GT3 : visible 3 s après un changement de valeur (`changedWithinSeconds`), mesuré sur l'horloge de l'hôte au lieu de celle du client.
- Clignotements : phase calculée par l'hôte (horloge publiée) au lieu du client ; même fréquence.

## 8. Consommateurs Unreal à adapter (hors de ce chantier)

`RacingDashboard.cpp/.h`, `RacingDashboardLayouts.cpp`, `RacingDashboardScreen.cpp/.h`, `RacingCarPawn.cpp/.h` (lecture de `Layout`, de `Gt3BiasBarSeconds` et des créneaux), `Tests/VerificationPresentationTest.cpp`, `RacingHostSubsystem`, et `RgDisplayInfo` (`Layout` laissé nul) dans `Host.Native/VehicleVisualBlock.cs` et `rg_host.h` : les éléments n'y sont pas encore exposés (ajout d'exports `rg_*` à concevoir avec l'adaptation Unreal).

## 9. Alternative écartée : image dessinée par l'hôte

L'hôte dessinerait chaque écran dans une image en mémoire ; le client se contenterait de l'afficher. Écartée pour les raisons suivantes.

- **Souplesse** : équivalente, puisque le même JSON piloterait le dessin.
- **Coût** : l'hôte ferait le dessin sur le CPU à chaque image (sur le fil principal, hors boucle physique). L'image ferait 1,6 Mo pour 1024 × 390 et 3,2 Mo pour 1024 × 776, contre 7,7 Ko de valeurs, et serait envoyée chaque image à la carte graphique par les deux clients.
- **Dépendances** : il faudrait un moteur de dessin et de polices écrit dans le projet. Les paquets d'exécution sont interdits hors du launcher, et le code natif est limité à quelques projets.
- **Contrat** : il serait plus simple (un tampon de pixels et un export `rg_*` de plus).
- **Rendu** : il serait identique au pixel près entre Godot et Unreal, mais figé à la résolution de l'image, sans lissage du texte par la carte graphique.

Pour approcher ce rendu identique sans ce coût, deux ajouts au plan :

- une police unique, livrée dans `content/` et référencée par le JSON (`fonts: { "nom": "chemin.ttf" }`, `font` d'un élément) ;
- une spécification écrite de chaque primitive (ligne de base, alignement, ordre de dessin), suivie par les deux clients.

Les scénarios headless vérifient les valeurs évaluées (textes, couleurs, fractions), qui sont déterministes. Le schéma ne ferme pas la porte à un dessin par l'hôte plus tard, si l'identité au pixel près devient prioritaire.

## 10. Reste à faire après implémentation

- Régénérer `rg_frame_view.h` ; build complet.
- Scénarios headless réécrits sans être lancés : `CockpitScenarios`, `DashboardScenarios`, `FrontiereConfigurationScenarios`, `FrontierePresentationScenarios` (écran JSON équivalent, plus valeurs, interpolations, transformations, séquence d'images, mélange de couleur), `NativeHostScenarios.Visual` ; `HoteCalculeScenarios.Equivalence` inchangé (créneaux communs conservés) ; `tools/godot/verify_dashboard_display.gd`. À lancer, ainsi que « frontière : champs consommés (Unreal) » pour les nouveaux champs.
- Extension : `values`, `animations`, `transform`, `images` + `frame`, `colorTo` + `colorMix`, `value.expr`, source `clockSeconds` (ARCHITECTURE.md, « Écrans de bord ») ; coût par image à mesurer au banc sur un écran chargé (plafonds 64 valeurs, 32 interpolations, 256 caractères).
- Guide d'intégration : `docs/dashboards-guide.md`.
- `tools/content/validate_vehicle_schema.py` sur les quatre manifestes ; contrôle visuel en jeu de chaque écran.

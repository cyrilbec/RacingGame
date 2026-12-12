# Créer l'écran de bord d'une nouvelle voiture

Guide pour les agents qui intègrent un véhicule. **Tout se fait en JSON**, dans `content/vehicles/<id>/vehicle.json` : aucune ligne de C#, de GDScript ni de C++ propre à une voiture ou à une mise en page. L'hôte lit la description, évalue les textes, couleurs, fractions, animations et la visibilité ; chaque client (Godot, Unreal) dessine les primitives reçues.

Référence normative : [docs/ARCHITECTURE.md, « Écrans de bord »](ARCHITECTURE.md#écrans-de-bord) (schéma, conditions, sources, spécification des primitives) et `$defs/dashboardScreen` de `content/vehicles/vehicle.schema.json`. Ce guide en donne la procédure ; en cas d'écart, la référence fait foi.

## 1. Procédure

### 1.1 Placer les fichiers

- **Images** (fond, pictogrammes, séquences) : dans le paquet du véhicule, par exemple `content/vehicles/<id>/dashboard/logo.png`. Les chemins du JSON sont relatifs au paquet (`"image": "dashboard/logo.png"`).
- **Police** : la police commune est `content/fonts/dashboard.ttf`, référencée `"fontFile": "../../fonts/dashboard.ttf"` (voir `content/fonts/README.md`). Une police propre à la voiture va dans le paquet (`"fontFile": "dashboard/ma-police.ttf"`), sous licence libre et couvrant le français. Police absente ou illisible : le client prend sa police par défaut et l'écrit dans le journal.
- Le client Godot voit `content/` par des jonctions (`tools/content/link-content.ps1`, dont `fonts`) : ne rien copier dans `src/clients/`.

### 1.2 Identifier le nœud de l'écran

`node` est le chemin, depuis la racine du modèle, du nœud dont les maillages reçoivent l'image (par exemple `Asset/COCKPIT_HR_185/DISPLAY_243`).

1. Ouvrir le GLB dans Blender (Outliner) ou la scène `model.tscn` dans Godot, et repérer la vitre de l'écran : souvent un quad au matériau `DISPLAY`, `Screen` ou équivalent.
2. Pour un inventaire écrit des matériaux et chemins de nœuds : `tools/godot/dump_vehicle_materials.gd` (usage en tête du script).
3. Noter le chemin complet. Un nœud introuvable produit un avertissement en jeu et laisse la texture d'origine.

Second écran (chrono, boîtier séparé) : même démarche dans `lapTimerDisplay`.

### 1.3 Dimensionner : `widthPixels`, `heightPixels`, `uvOrigin`, `uvSize`, `uvTransposed`

- **Taille de l'image** : garder le rapport largeur/hauteur de la vitre (mesurée dans Blender). Exemple : vitre de 0,246 × 0,093 m → 1024 × 390 px. Bornes : 128 à 4096 × 64 à 4096.
- **Rectangle UV** : dans l'éditeur UV de Blender, lire les coordonnées des coins de la vitre.
  - `uvOrigin` = UV du coin haut gauche de l'image ; `uvSize` = étendue (U, V) couverte. Une valeur négative retourne l'axe (cas fréquent en V : `"uvOrigin": [0, 1.885], "uvSize": [1, -0.76]`).
  - UV tournées d'un quart de tour (l'axe horizontal de l'image suit V) : `"uvTransposed": true`, et `uvOrigin`/`uvSize` s'écrivent alors (V, U).
- Contrôle : afficher temporairement un `rect` de contour sur toute l'image (`x` 0, `y` 0, `w` = `widthPixels`, `h` = `heightPixels`, `stroke`) et vérifier en jeu qu'il borde la vitre, à l'endroit.

### 1.4 Écrire pages, calques et éléments

1. `colors` : la palette nommée (`"label": "#9EABBD"`) ; ensuite, n'écrire que des noms.
2. `pages` : une entrée par page défilée par le pilote, ids distincts ; `firstPage` si ce n'est pas la première.
3. `layers` : ce qui s'affiche sur toutes les pages (bandeau, alerte) ; `hidesPage` pour un écran plein (limiteur de stand, moteur coupé).
4. Éléments : coordonnées en pixels de l'image, origine en haut à gauche. Un texte de police `default` a `y` sur sa **ligne de base** ; `sevenSegment` a `y` en haut des chiffres.
5. `values` et `animations` pour ce qui se combine ou s'anime (section 4).

Budget : les deux écrans ensemble ont au plus **160 éléments** (calques plus la plus grande page ; `segments` compte `count` éléments, `pageDots` un par page).

### 1.5 Valider

1. Schéma : `python -I tools/content/validate_vehicle_schema.py content/vehicles/<id>/vehicle.json` (refuse les clés inconnues et les sources hors catalogue).
2. Chargeur, qui fait foi sur les règles croisées (sources locales, pages citées, couleurs de la palette, modèles de texte, expressions) : `dotnet run --project src/RacingGame.Physics.Headless -- --check-vehicle <id>`. Les erreurs nomment le chemin JSON, par exemple « pages.race.text: source inconnue « rpmm » ».
3. En jeu : position, lisibilité, chaque page, chaque calque (limiteur, carburant bas, etc.) et chaque animation.
4. Mettre à jour `SPECIFICATIONS.md` du véhicule (nœud, UV, pages, sources de la disposition, hypothèses).

## 2. Exemple minimal complet

```json
"dashboardDisplay": {
  "node": "Asset/Cockpit/Display",
  "widthPixels": 800, "heightPixels": 400,
  "uvOrigin": [0, 0], "uvSize": [1, 1],
  "background": "#040508",
  "fontFile": "../../fonts/dashboard.ttf",
  "colors": { "white": "#F2F7FF", "grey": "#9EABBD", "red": "#FF331F", "green": "#2BD957", "pit": "#05611F" },
  "values": { "rpmK": "rpm / 1000" },
  "animations": { "gearPop": { "target": "gear", "durationSeconds": 0.25, "easing": "easeOut" } },
  "pages": [
    { "id": "race", "elements": [
      { "type": "segments", "x": 20, "y": 10, "w": 760, "h": 36, "count": 20,
        "value": { "source": "rpm", "minSource": "idleRpm", "maxSource": "redlineRpm" },
        "zones": [{ "color": "green" }, { "above": 0.7, "color": "#FFD21F" }, { "aboveSource": "upshiftFraction", "color": "red" }] },
      { "type": "text", "text": "{gear:gear}", "x": 400, "y": 270, "w": 300, "size": 180, "align": "center", "color": "white",
        "transform": { "scale": "1 + 0.3 * clamp(abs(gear - gearPop), 0, 1)" },
        "cases": [{ "when": { "all": [{ "source": "revLimiter" }, { "blinkHz": 8 }] }, "color": "red" }] },
      { "type": "text", "text": "{rpmK:0.0} k", "x": 40, "y": 370, "size": 32, "color": "grey" },
      { "type": "text", "text": "{speedKph:0} km/h", "x": 760, "y": 370, "w": 300, "size": 32, "align": "right", "color": "white" },
      { "type": "bar", "x": 300, "y": 340, "w": 200, "h": 14, "value": { "source": "fuelFraction" }, "color": "white",
        "colorTo": "red", "colorMix": "step(fuelFraction, 0.1)" }
    ]},
    { "id": "temps", "elements": [
      { "type": "text", "text": "Huile [{oilTempC:0} °C]", "x": 40, "y": 120, "size": 40, "color": "white",
        "cases": [{ "when": { "source": "oilTempC", "op": ">", "ref": "oilAlarmC" }, "color": "red" }] },
      { "type": "text", "text": "Eau [{waterTempC:0} °C]", "x": 40, "y": 180, "size": 40, "color": "white" }
    ]}
  ],
  "layers": [
    { "elements": [{ "type": "pageDots", "x": 400, "y": 390, "radius": 4, "gap": 16, "align": "center", "color": "grey", "currentColor": "white" }] },
    { "when": { "source": "pitLimiter" }, "hidesPage": true, "elements": [
      { "type": "rect", "x": 0, "y": 0, "w": 800, "h": 400, "color": "pit" },
      { "type": "text", "text": "PIT {speedKph:0} / {pitLimitKph:0}", "x": 400, "y": 230, "w": 800, "size": 80, "align": "center", "color": "white" }
    ]}
  ]
}
```

## 3. Catalogue des sources

Les seuls noms admis hors `values` et `animations` sont ceux de `DashboardSource` (`src/RacingGame.Physics/Dashboard/DashboardSource.cs`) ; l'énumération `dashboardSource` du schéma en est la copie.

| Famille | Sources |
| --- | --- |
| Signaux du tableau de bord | `engineRunning`, `revLimiter`, `absActive`, `tcActive`, `pitLimiter`, `pitSpeeding`, `lowFuel`, `engineAlarm`, `rainLight`, `rpm`, `gear`, `speedKph`, `upshiftRpm`, `fuelFraction`, `fuelKg`, `waterTempC`, `oilTempC`, `tireTempMaxC`, `tirePressureMaxBar`, `brakeTempMaxC`, `absLevel`, `tcLevel`, `brakeBiasFrontPercent`, `throttleShape`, `engineMap`, `lapDeltaSeconds`, `stageState`, `engineDamage01`, `damageWarning` |
| Limites du véhicule | `idleRpm`, `redlineRpm`, `pitLimitKph`, `waterAlarmC`, `oilAlarmC` |
| Moteur et carburant | `rpmFraction`, `upshiftFraction`, `fuelLiters`, `fuelUsedLiters`, `fuelPerRunLiters`, `fuelFlowLitersPerMinute`, `fuelRangeSeconds`, `engineOff`, `engineMapCount`, `engineMapFraction` |
| Chrono et spéciale | `runTimeSeconds`, `lapTimeSeconds`, `lastRunSeconds`, `stageElapsedSeconds`, `timerSeconds`, `bestSeconds`, `deltaSeconds`, `predictedSeconds`, `stageWaiting`, `stageRunning`, `stageFinished`, `stageProgress01`, `checkpointsPassed`, `checkpointCount` |
| Écran | `clockSeconds` (horloge de l'hôte, pour les séquences et clignotements), `pageIndex`, `pageCount` |
| Par roue (`.fl`, `.fr`, `.rl`, `.rr`) | `tireTempC`, `tirePressureBar`, `tireWear01`, `brakeTempC`, `tireOptimalMinC`, `tireOptimalMaxC`, `flatSpotMm` |
| Texte | `engineMapName` (modèles de texte et `{ "source": "engineMapName", "available": … }` seulement) |

Une source peut être **absente** (valeur non simulée, pas encore de meilleur temps) : le texte affiche `missing` (« — »), une comparaison est fausse, une barre est vide. Prévoir ce cas plutôt que de le contourner.

## 4. Primitives et champs

Commun à tous les éléments : `type`, `x`, `y`, `w`, `h`, `when` (condition d'affichage), `cases`, `transform`, `colorTo` + `colorMix`.

| Type | Champs propres | Remarques |
| --- | --- | --- |
| `rect` | `color` (remplissage), `stroke`, `strokeWidth` | Sans `color` : contour seul. |
| `text` | `text`, `size`, `align`, `font` (`default`, `sevenSegment`), `maxLines`, `missing`, `color` | `align` : `x` est le bord gauche, le centre ou le bord droit d'une boîte de largeur `w`. |
| `bar` | `value`, `direction` (`right`, `left`, `up`, `down`, `centered`), `color`, `track` | `centered` : fraction −1 à 1 depuis le milieu. |
| `arc` | `value`, `startDeg`, `endDeg`, `thickness`, `color`, `track` | 0° à droite, sens horaire. |
| `led` | `color`, `stroke`, `strokeWidth` | Disque inscrit dans la boîte. |
| `image` | `image`, ou `images` + `frame` ; `color` (teinte) | Séquence : image `floor(frame)` modulo le nombre d'images. |
| `segments` | `value`, `count`, `gap`, `zones`, `unlitAlpha`, `direction` | Développé en `count` rectangles. |
| `pageDots` | `radius`, `gap`, `align`, `color`, `currentColor` | Un point par page, `gap` d'un centre à l'autre ; `x`, `y` = centre du premier point (`left`), du dernier (`right`) ou du milieu de la rangée (`center`). |

- **`value`** : `{ "source" | "expr", "min" | "minSource", "max" | "maxSource" }` → fraction bornée.
- **Modèle de texte** : `{source}`, `{source:format}`, `{source*k+o:format}` ; formats : numérique .NET (`0`, `0.0`, `+0.00;-0.00;0.00`), `int`, `time` (`m:ss.000`), `minutes`, `gear` (`R`, `N`, rapport). `[ … ]` délimite le groupe remplacé par `missing` si une de ses sources manque ; `{{ }} [[ ]]` échappent.
- **Conditions** : `{ source }` (vraie si > 0,5), `{ source, available }`, `{ source, op, value | ref, offset }`, `{ source, changedWithinSeconds }`, `{ blinkHz }`, `{ page }`, `all`, `any`, `not`.
- **`cases`** : chaque champ (`text`, `color`, `stroke`, `track`, `fraction`) prend la valeur du premier cas vrai qui le donne ; un cas vrai `hidden` masque l'élément.
- **Expressions** (`values`, `animations.target`, `value.expr`, `transform.*`, `frame`, `colorMix`) : `+ - * /`, parenthèses, `min`, `max` (2 à 8 arguments), `clamp(x, bas, haut)`, `abs`, `floor`, `lerp(a, b, t)`, `step(seuil, x)` ; 256 caractères au plus.
- **`transform`** : `offsetX`, `offsetY` (px), `scale` (1 = taille d'origine), `rotationDeg` (sens horaire), `opacity` (0 à 1) ; pivot `pivotX`, `pivotY` en px depuis le coin haut gauche de la boîte, défaut le centre.
- **`values`** : `"nom": "expression"`, évaluées dans l'ordre (une valeur lit les précédentes). **`animations`** : `"nom": { "target", "durationSeconds" (0,2), "easing" (`linear`, `easeIn`, `easeOut`, `easeInOut`) }`. Les deux deviennent des sources de l'écran ; leurs noms (lettres et chiffres) ne reprennent pas ceux du catalogue.

**Cadence** : valeurs, interpolations et champs animés sont évalués à chaque image. Plafonds : 64 valeurs et 32 interpolations par écran. Rester sobre (quelques interpolations par écran) ; un écran chargé d'animations se mesure au banc.

## 5. Erreurs fréquentes

- **Inventer une source** (« oilPressureBar », « lapNumber »…) : le chargement la refuse. Si la donnée existe dans la simulation sans être publiée, l'ajouter au catalogue (`DashboardSource`, jumeau `DashboardSourceId` du contrat, calcul dans `DashboardSourceValues`) : c'est une modification du code commun, à faire hors de l'intégration du véhicule, jamais par contournement dans le JSON.
- **Mettre de la logique dans le JSON** : une expression sert à mettre en forme ou animer (conversion d'unité, échelle, rebond, mélange de couleur). Une grandeur physique ou de jeu (consommation par tour, autonomie, temps prédit, état d'alarme) est une **source** calculée par l'hôte ; si elle manque, la demander au catalogue plutôt que de la reconstituer par une chaîne de `values`.
- **Écrire du code propre à la voiture** (classe d'écran, branche sur l'id du véhicule) : interdit. Tout manque de primitive ou de champ se traite dans le schéma commun, documenté dans ARCHITECTURE.md, pour toutes les voitures.
- **Coordonnée `y` d'un texte prise pour le haut** : en police `default`, `y` est la ligne de base.
- **UV inversées ou tournées** : image à l'envers ou en miroir → signe de `uvSize` ; image couchée → `uvTransposed`.
- **Couleur hors palette** : une couleur est `#RRGGBB`, `#RRGGBBAA` ou un nom de `colors`.
- **Dépasser 160 éléments** : un `segments` de 40 compte 40 ; préférer une `bar` si la rangée n'est pas indispensable.
- **Oublier l'absence** : `{bestSeconds:time}` sans groupe affiche « — » avant le premier temps ; utiliser `[ … ]` pour ne remplacer qu'une partie du texte.
- **Page citée inconnue** (condition `page` qui nomme une page absente de `pages`) : refusée au chargement.

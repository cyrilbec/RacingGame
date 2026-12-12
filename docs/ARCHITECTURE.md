# Architecture

Structure du code, règles d'architecture, threads et trajet d'une commande. Les détails propres à un module sont dans son README.

## Modules

Le jeu doit pouvoir changer de client en conservant la physique, les règles de conduite et le chronométrage.

| Projet | Rôle | Dépend de |
|---|---|---|
| `RacingGame.Physics` | Solveur, contrats, chargement JSON, terrain ; `Presentation/` et `Dashboard/` : calculs de présentation purs. [README](../src/RacingGame.Physics/README.md) | — |
| `RacingGame.Session` | Session à pas fixe, boucle temps réel, interpolation, aides, parcours, chrono, rejeu ([replay](replay.md)), composition (`SessionComposer`), adversaires dans la session (`PhysicsSession.AddOpponent`, jusqu'à 31) et collisions entre voitures (`CarContactSolver`). | Physics |
| `RacingGame.AI` | Pilote virtuel (`IDriverCommandSource`) : lit la `DriverObservation` et le couloir du `StageSetup`, ni circuit ni voiture dans le code. Référencé par `Host`, qui en fait le pilote des adversaires ; `Session` ne le référence pas. [README](../src/RacingGame.AI/README.md) | Session |
| `RacingGame.ForceFeedback` | Filtrage du couple de direction, gain, plafond ; même traitement en simulé et sur matériel. [FFB](force-feedback.md#du-contact-à-la-base) | Session |
| `RacingGame.Controls` | Actions, profils (avec leurs réglages FFB), calibration, résolution, backend simulé, réglages par véhicule, runtime FFB (`ForceFeedbackRuntime`) qui reçoit son matériel injecté par `IForceFeedbackHardware`. [README](../src/RacingGame.Controls/README.md) | ForceFeedback, Physics, Session |
| `RacingGame.Controls.DirectInput` | Pile matérielle Windows : énumération, lecture, worker ; implémentation d'`IForceFeedbackHardware`. [README](../src/RacingGame.Controls.DirectInput/README.md) | Controls, ForceFeedback, Session |
| `RacingGame.Audio` | Conditionne l'état publié et les événements de session ; backends Null et Recording. Ne commande jamais le solveur. [README](../src/RacingGame.Audio/README.md) | Session, Physics |
| `RacingGame.Audio.Fmod` | FMOD Studio (banque du véhicule, seule source du son moteur) ; DSP Core pour vibrations des roues et essuie-glaces. Repli silencieux sans FMOD. | Audio |
| `RacingGame.Frontend` | Logique de présentation sans moteur : repères (`EngineCoordinates`), contenu, catalogues, réglages JSON, faune (`Frontend/Wildlife/` : `wildlife.json` et `species.json`, lus par `WildlifeData`, seul lecteur), caméra, météo, gomme et descriptions de scène (`Scene/` : grille des murs, matériaux, herbe et son placement, multicouches, routes, feuillage par essence, nœuds du véhicule ; lues par Godot et par l'import Unreal, qui ne relisent aucun fichier de contenu). | Controls, Physics, Session |
| `RacingGame.Host` | Façade `GameHost` : composition, cycle de vie, surfaces client (`FrameView`, `HostBuffers`, `SessionInfo`, `HostCommands`, `HostEvents`, `HostSettings`). Câble l'IA : fournit à la composition la fabrique d'`AiDriver` des adversaires (`OpponentDriverFactory`), créés une fois à la composition. Comportement des oiseaux (`Wildlife/` : `BirdWorld`, `BirdPublisher`, rien composé sans `wildlife.json` ou en densité None). Compose le backend FMOD (`HostOptions.Audio`), le catalogue d'options (`OptionCatalog`), les commandes (`HostControls`), la pause (`PauseArbiter`) et le dossier utilisateur par moteur (`HostUserData`, `EngineSession`). | Host.Contract, Host.Contract.Launcher, AI, Audio, Audio.Fmod, Controls, Controls.DirectInput, ForceFeedback, Frontend, Physics, Session |
| `RacingGame.Host.Contract` | Contrat d'hôte (plan 77) : données (vues, `SessionInfo`, descriptions de scène, constantes) et interfaces (`IHostFactory`, `IHostStartup`, `IGameSession`…) ; aucune dépendance, aucune logique (vérifié : « contrat d'hôte : assemblage de données »). Seul contrat vu des clients de jeu ; la parité avec l'API C (`RG1003`) ne porte que sur lui. | — |
| `RacingGame.Host.Contract.Launcher` | Contrat du launcher (plan 79) : `ILauncherFactory`, `ILauncherServices`, `IHostSettings`, `IHostControls`, `IOptionCatalog`, catalogues, rejeux et leurs données ; vu du launcher, de la composition et de l'hôte, jamais d'un client de jeu ni de `Host.Native`. | Host.Contract |
| `RacingGame.Analyzers` | Analyseur des garde-fous (netstandard2.0), chargé par le compilateur seul : branché par `src/Directory.Build.targets` sur `Host.Contract` et `Host.Native`, hors graphe de références ; paquet `Microsoft.CodeAnalysis.CSharp`. | — |
| `RacingGame.HeaderGenerator` | Générateur de `rg_frame_view.h` par réflexion sur le contrat : outil de build (cible `RgCheckFrameViewHeader` de l'API native) et de vérification, jamais publié avec le jeu ; `--write` régénère le fichier suivi. | Host.Contract |
| `RacingGame.Host.Native` | Adaptateur natif : API C (60 exports `rg_*`) pour un client non .NET (Unreal), écrite sur le seul contrat ; traduit les options C en `HostLaunch` et `SessionStart`. [README](../src/RacingGame.Host/README.md#racine-native-hostnative) | Host.Contract |
| `RacingGame.Composition` | Racine de composition du client Godot et du launcher : seul `HostComposer` (`IHostFactory` et `ILauncherFactory`), chargé par nom ; voit les contrats et l'hôte. | Host.Contract, Host.Contract.Launcher, Host |
| `RacingGame.Host.Loader` | Chargeur commun des clients .NET : `HostFactoryLoader.Load(dossier, assemblage)` charge la racine de composition par nom et rend son `IHostFactory` ; seule réflexion côté client. | Host.Contract |
| `RacingGame.Composition.Native` | Racine de composition de la DLL NativeAOT : relie l'adaptateur natif à l'hôte. | Host.Contract, Host, Host.Native |
| `RacingGame.Client.Godot` | Godot : affiche l'image et transmet les entrées (assemblage `RacingGameRoot`, chargement des ressources, caméra, HUD, rendu) ; ni menu, ni réglage, ni décision sur une touche. Charge `Composition` par nom (tâche MSBuild, jamais `ProjectReference` : vérifié par `ArchitectureScenarios.BuildTasks`). | Host.Contract, Host.Loader |
| `RacingGame.Client.Probe` | Client factice : lit les vues par le contrat seul (scénarios « frontière »). | Host.Contract |
| `RacingGame.Launcher` | Launcher Avalonia (`WinExe`) : seule interface d'avant-partie (partie, options, commandes, retour de force), client de l'hôte comme un autre par `ILauncherServices` (`ILauncherFactory`) ; aucune règle dans le projet. Charge `Composition` par nom (tâche MSBuild). Seul projet avec des paquets NuGet d'exécution (`Avalonia*`). | Host.Contract, Host.Contract.Launcher, Host.Loader |
| `RacingGame.Physics.Headless` | Validation sans Godot (scénarios, empreinte du solveur). | tous sauf Client.Godot, Launcher, Audio.Fmod et Composition.Native |

Le manifeste commun (`vehicle.json`) décrit la physique et référence le modèle visuel par un chemin relatif au package ; chaque client choisit les formats qu'il sait charger. Le headless lit les manifestes de `content/vehicles` comme données d'exécution. `StagePackage` lit le parcours et la géométrie physique importés, `StageSetup` fournit parcours et pose de départ au solveur.

Le ciel (heure, date, soleil, lumière) est calculé par l'hôte (`SkyPublisher`, `SiteClock`, `SkyLightModel`) et publié aux clients dans le bloc `SkyView` de `FrameView` ; les clients ne calculent rien.

## Écrans de bord

Tout écran de bord est décrit dans `vehicle.json` (`dashboardDisplay`, écran principal ; `lapTimerDisplay`, second écran) selon `$defs/dashboardScreen` de `vehicle.schema.json`. Aucune mise en page n'est codée.

1. `DashboardDisplayConfiguration` (`Physics/Dashboard`) lit et valide la description au chargement.
2. `DashboardScreenLayout` (`Host/Presentation`) développe `segments` et `pageDots` en primitives et attribue les créneaux.
3. `VehicleConfigurationInfo.Displays` publie la géométrie dans `SessionInfo` (`DashboardDisplayInfo`).
4. À chaque image, `DashboardScreenProgram` évalue les valeurs et interpolations de l'écran, puis calcule le texte, les couleurs, la fraction, la transformation, l'image d'une séquence et la visibilité de chaque élément de la page affichée et des calques, à partir de `DashboardSourceValues`.
5. Il écrit ces valeurs dans `FrameView.DashScreen.Elements[Slot]`.
6. Le client (`DashboardScreen` pour Godot) dessine les primitives sans rien formater ni comparer.

Variante écartée, dessin de l'image par l'hôte : [étude](plans/etudes/dashboards-json.md).

**Écran** : `node`, `widthPixels`, `heightPixels`, `uvOrigin`, `uvSize`, `uvTransposed`, `background`, `fontFile` (police TrueType relative au paquet ; police commune `../../fonts/dashboard.ttf`), `colors` (palette nommée ; une couleur est un nom ou `#RRGGBB[AA]`), `pages` (`[{ id, elements }]`), `firstPage`, `layers` (`{ when, hidesPage, elements }`, dessinés après la page ; un calque actif `hidesPage` masque la page et les calques précédents), `notice` (cadre de la notification d'une valeur changée), `values` (expressions nommées, 64 au plus), `animations` (interpolations nommées, 32 au plus).

**Élément** : `type` parmi `rect`, `text`, `bar`, `arc`, `led`, `image`, `segments`, `pageDots`. Champs : `x`, `y`, `w`, `h`, `when` (condition d'affichage), `cases`, puis les champs propres au type :

- texte : `text`, `size`, `align`, `font` (`default` ou `sevenSegment`), `maxLines`, `missing` ;
- couleurs : `color`, `stroke`, `strokeWidth`, `track` ;
- barres et arcs : `value` (`{ source | expr, min | minSource, max | maxSource }`), `direction`, `startDeg`, `endDeg`, `thickness` ;
- segments et points de pages : `count`, `gap`, `zones` (`{ above | aboveSource, offset, color }`), `unlitAlpha`, `radius`, `currentColor` ;
- image : `image`, ou `images` (séquence, 256 au plus) et `frame` (expression ; image affichée = partie entière modulo le nombre d'images) ;
- tous types : `transform` (`offsetX`, `offsetY`, `scale`, `rotationDeg`, `opacity` : expressions ; `pivotX`, `pivotY` : nombres, depuis le coin haut gauche de la boîte, défaut son centre), `colorTo` et `colorMix` (mélange de `color`, après les cas, vers `colorTo`, borné à [0, 1]).

**Expression** (`DashboardExpression`, 256 caractères au plus) : nombres, sources, `+ - * /`, parenthèses, `min(a, b, …)`, `max(a, b, …)` (2 à 8 arguments), `clamp(x, bas, haut)`, `abs(x)`, `floor(x)`, `lerp(a, b, t)`, `step(seuil, x)` (1 si x ≥ seuil). Une source absente ou un résultat non fini rend l'expression absente : la valeur locale devient absente, un champ de `transform` reprend sa valeur neutre, `frame` vaut 0, `colorMix` est ignoré.

**Valeurs et interpolations** : chaque entrée de `values` (`"nom": "expression"`) et de `animations` (`"nom": { target, durationSeconds, easing }`) devient une source de l'écran, utilisable partout (modèles, conditions, `value`, expressions). L'hôte évalue à chaque image les valeurs dans l'ordre (une valeur lit les précédentes), puis les interpolations : quand `target` change, la valeur repart de sa position courante et rejoint la cible en `durationSeconds` (0,2 par défaut, au plus 60) selon `easing` (`linear`, `easeIn`, `easeOut` par défaut, `easeInOut`). Les noms locaux ne reprennent pas ceux du catalogue. Coût : chaque valeur, interpolation et champ animé est évalué à chaque image de présentation ; les plafonds (64 valeurs, 32 interpolations, 256 caractères) bornent ce coût, à mesurer au banc si un écran en abuse.

Dans `cases`, chaque champ (`text`, `color`, `stroke`, `track`, `fraction`) prend la valeur du premier cas vrai qui le donne ; un cas vrai `hidden` masque l'élément.

**Modèle de texte** : littéral avec `{source}`, `{source:format}` ou `{source*k+o:format}`. Formats :

- format numérique .NET (`0`, `0.0`, `+0.00;-0.00;0.00`) ;
- `int` : troncature ;
- `time` : `m:ss.000` ;
- `minutes` : `N min SS s` ;
- `gear` : `R`, `N` ou le rapport.

Une source absente remplace tout le texte par `missing` (« — » par défaut), ou seulement le groupe `[ … ]` qui la contient. `{{ }} [[ ]]` échappent.

**Condition** : exactement une des formes suivantes.

- `{ source }` : vraie si la source est disponible et vaut plus de 0,5.
- `{ source, available }` : présence de la source.
- `{ source, op, value | ref, offset }` : comparaison `<`, `<=`, `>`, `>=`, `==`, `!=` à une valeur ou à une autre source ; fausse si une source manque.
- `{ source, changedWithinSeconds }` : la source a changé depuis moins de N s.
- `{ blinkHz }` : phase allumée d'un clignotant, sur l'horloge de l'hôte.
- `{ page }` : page affichée.
- `all`, `any`, `not`.

**Sources** (`DashboardSource`, jumeau `DashboardSourceId` du contrat ; à étendre dans `DashboardSourceValues`) :

- les 29 signaux de `DashboardSignal` ;
- limites du véhicule : `idleRpm`, `redlineRpm`, `pitLimitKph`, `waterAlarmC`, `oilAlarmC` ;
- moteur et carburant : `rpmFraction`, `upshiftFraction`, `fuelLiters`, `fuelUsedLiters`, `fuelPerRunLiters`, `fuelFlowLitersPerMinute`, `fuelRangeSeconds`, `engineOff`, `engineMapCount`, `engineMapFraction` ;
- chrono : `runTimeSeconds`, `lapTimeSeconds`, `lastRunSeconds`, `stageElapsedSeconds`, `timerSeconds`, `bestSeconds`, `deltaSeconds`, `predictedSeconds`, `stageWaiting`, `stageRunning`, `stageFinished`, `stageProgress01`, `checkpointsPassed`, `checkpointCount` ;
- écran : `clockSeconds` (horloge de l'hôte), `pageIndex`, `pageCount` ;
- par roue (suffixe `.fl`, `.fr`, `.rl`, `.rr`) : `tireTempC`, `tirePressureBar`, `tireWear01`, `brakeTempC`, `tireOptimalMinC`, `tireOptimalMaxC`, `flatSpotMm` ;
- texte : `engineMapName`.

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

### Spécification des primitives

Godot et Unreal la suivent à l'identique. Coordonnées en pixels de l'image, origine en haut à gauche ; les valeurs viennent de `DashElementView` (`Text`, `Color` principale, `Secondary`, `Value`, `OffsetX`, `OffsetY`, `Scale`, `RotationDegrees`, `Opacity`, `Frame`, `Visible`) et la géométrie de `DashboardElementInfo`.

- **Transformation** : si `OffsetX`, `OffsetY`, `RotationDegrees` sont non nuls ou `Scale` différent de 1, la primitive est dessinée avec la matrice « translation −pivot, échelle uniforme `Scale`, rotation `RotationDegrees` (sens horaire), translation pivot + (`OffsetX`, `OffsetY`) », pivot (`PivotX`, `PivotY`) de `DashboardElementInfo` ; matrice identité ensuite.
- **Opacité** : l'alpha de `Color` et de `Secondary` est multiplié par `Opacity` ; à 0, l'élément n'est pas dessiné.

- **Fond** : rectangle plein de `Background` sur toute l'image.
- **Ordre** : éléments de la page `Page` (second écran : `LapTimerPage`) dans l'ordre, puis `Layers` dans l'ordre, puis la notification. Un élément dont `Visible` vaut 0 n'est pas dessiné.
- **Rect** : remplissage `Color` si son alpha est non nul, puis contour `Secondary` d'épaisseur `StrokeWidth` si elle est positive.
- **Text** : `FixedText`, ou à défaut `Text` (UTF-8, 31 octets au plus), couleur `Color`, taille `FontSize` en pixels.
  - Police `Default` : police `FontFile` de l'écran, sinon celle du client. `Y` est la ligne de base. Selon `Align`, `X` est le bord gauche, le centre ou le bord droit d'une boîte de largeur `Width` (`Width` = 0 : aucune boîte, texte à partir de `X`). `MaxLines` > 1 : texte replié dans la boîte.
  - Police `SevenSegment` : chiffres italiques à sept segments, en polygones (pente 0,12, pas 0,64 × hauteur, « : » et « . » 0,26, épaisseur 0,11, segments éteints à 8 % d'opacité). `Y` est le haut des chiffres, `FontSize` leur hauteur ; l'ensemble est réduit pour tenir dans `Width`.
- **Bar** : fond `Secondary` sur toute la boîte, puis remplissage `Color` sur la fraction `Value` bornée à [0, 1], selon `Direction` (`Right` depuis la gauche, `Left`, `Up` depuis le bas, `Down`). `Centered` : remplissage depuis le milieu, sur `Value` × demi-largeur, de −1 à 1.
- **Arc** : cercle inscrit dans la boîte, rayon diminué de la demi-épaisseur `Thickness`. Fond `Secondary` de `StartDegrees` à `EndDegrees`, puis `Color` sur la fraction `Value` ; angles en degrés, 0 à droite, sens horaire.
- **Led** : disque plein `Color` inscrit dans la boîte, contour `Secondary` si `StrokeWidth` est positif.
- **Image** : `ImagePaths[Frame mod nombre]`, relatif au paquet, étiré sur la boîte et teinté par `Color`.
- **Notification** (`DashboardNoticeInfo`) : affichée `DashboardNoticeSeconds` après une valeur changée (texte des événements de l'hôte). Cadre `Fill`, contour `Stroke`, texte `TextColor` dont la ligne de base est à `TextBaseline` du haut, dans la boîte réduite de `Padding` à gauche et à droite. Avec `Fade`, l'opacité décroît sur les `DashboardNoticeFadeSeconds` finales.

## Règles

« Vérifié » renvoie au contrôle qui échoue en cas d'écart ; `ArchitectureScenarios` est le scénario headless « architecture ».

### Dépendances

- Les références de projet sont exactement celles du tableau (source unique : `src/ProjectGraph.props` ; vérifié au build par `src/Directory.Build.targets`, erreur `RG0001`, et par le scénario « architecture »). Ajouter un projet, une référence ou un paquet modifie ce fichier et ce document dans le même changement. Aucune violation n'est tolérée.
- Le contrat d'hôte ne porte pas de logique : tout membre à corps y est l'erreur `RG1005`, sauf dans les types utilitaires de `src/contrat-utilitaires.txt` (liste fermée) et les constructeurs qui n'affectent que des champs (vérifié au build par `RacingGame.Analyzers`).
- Parité contrat et API C : tout membre d'une interface publique du contrat porte `[NativeExport("rg_…")]` nommant un `EntryPoint` de `Host.Native` (vérifié au build de `Host.Native`, erreur `RG1003`). `rg_host.h` déclare exactement les `EntryPoint` (`RG1004`) et `rg_frame_view.h` est celui que produit `HeaderGenerator` (`RG0004` ; régénérer : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`).
- `Session` ne référence pas `AI` : l'IA est câblée par l'hôte (`Host` → `AI`), la composition reçoit la fabrique de pilotes par `SessionCompositionRequest.OpponentDriverFactory` (vérifié : `ProjectGraph.props`).
- Godot seulement dans `Client` (seul projet en `Godot.NET.Sdk`) ; aucune référence binaire ; `PackageReference` d'exécution seulement dans `Launcher`, noms commençant par `Avalonia` ; les clients (`Godot`, `Probe`, `Launcher`) reçoivent de `Directory.Build.targets` l'analyseur `BannedApiAnalyzers` : réflexion, chargement natif et `System.IO.File`, `Directory`, `FileStream` y sont l'erreur `RS0030` (`src/BannedSymbols.*.txt`) ; seule exception, `NativeLibrary.SetDllImportResolver` pour Godot (code généré par son SDK), refusé dans ses sources écrites (`RG2010` au build). `Godot.ConfigFile` est `RS0030` pour les clients et `System.Diagnostics.Process` pour `Launcher` (`BannedSymbols.Launcher.txt`). `Launcher` n'a aucun jeton `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`, `Host.Native` (vérifié : scénario « frontière : launcher »), ni `DllImport`, `LibraryImport` (`RG2002`).
- Les dashboards sont décrits en JSON (`content/vehicles/<véhicule>/vehicle.json`, schéma `vehicle.schema.json`) et interprétés tels quels par chaque client : aucune classe ni logique de dashboard propre à un véhicule (non vérifié automatiquement).
- Seules les racines de composition voient l'hôte : un projet construit par une tâche MSBuild (jamais par `ProjectReference`) figure dans `ArchitectureScenarios.BuildTasks` (Godot et Launcher : `Composition` seulement), sinon « architecture » échoue.
- Code natif (P/Invoke) seulement dans `Session` (minuteries, affinité), `Audio.Fmod` et `Controls.DirectInput` (vérifié).
- `InternalsVisibleTo` seulement vers `RacingGame.Physics.Headless` (vérifié). L'API publique du solveur passe par `Physics/Contracts`.
- Compatibilité AOT : chaque projet hors `Client`, `Physics.Headless` et les outils de build (`Analyzers`, `HeaderGenerator`) déclare `IsAotCompatible` et la liste d'avertissements IL traités comme erreurs (vérifié).
- Garde-fous de compilation (G1-G7, codes `RG0001`, `RG1003` à `RG1005`, `RG0004`, `RS0030`) : G1 graphe des projets (`src/Directory.Build.targets`), G2 clients sans réflexion ni chargement natif (`BannedApiAnalyzers`, `src/BannedSymbols.Clients.txt`), G3 et G4 parité contrat ↔ API C et en-têtes (`RacingGame.Analyzers`, `HeaderGenerator`), G5 contrat sans logique (`RacingGame.Analyzers`, `src/contrat-utilitaires.txt`), G6 frontière Unreal et vocabulaire (`tools/unreal/check-boundary.ps1`, en tête de `build.ps1`), G7 garde-fous actifs partout (scénario « garde-fous »). Aucune dette tolérée : aucun fichier de dettes n'existe (G7 l'interdit). Un garde-fou ne se contourne ni par une suppression de `RG*`/`RS0030`, ni par un `ImportDirectoryBuild*`. Contrat et preuves : [contrat-gardes.md](../docs/plans/archives/78-garde-fous-compilation/contrat-gardes.md).

### Cœur et client

- `Client` ne contient aucune règle de simulation (physique, chrono, aides) ni composition : il affiche, applique `FrameView` et lit les ressources. `GameHost` (`RacingGame.Host`) compose ; `RacingGameRoot` le crée et assemble la scène Godot.
- Le client ne compose rien : `SessionComposer`, `RealtimePhysicsLoop`, `StagePackage.Read`, `VehicleConfigLoader` et `new AudioRuntime` n'apparaissent dans aucun .cs de `Client`, commentaires compris (vérifié).
- `ConfigFile` (.cfg) n'est lu nulle part dans `src/` (vérifié).
- Repère ISO 8855 (+X avant, +Y gauche, +Z haut) et unités SI dans le cœur ; l'unité en suffixe des noms (`Nm`, `Kph`, `Meters`, `C`). Conversion seulement à la frontière : `EngineCoordinates` porte les préréglages Godot, Unreal et Unity (Godot : `(x, y, z) → (-y, z, -x)`) et `CoordinateConverter` lui délègue. Aucune conversion écrite à la main ailleurs (vérifié : `ArchitectureScenarios`).
- Le solveur (`RacingGame.Physics`, `Contracts`, `Track`, `Threading`) n'utilise de `Presentation/` et `Dashboard/` que des données (structs, enums) ; la présentation ne lit ni `VehicleSimulator` ni ses types internes (vérifié). Rien n'est renvoyé au solveur.

### Frontière client

Stricte pour tous les projets du cœur, sans liste tolérée.

Les deux clients lisent la même vue ; une exception de lecture ou d'écriture est transitoire et nomme le plan qui la supprime.
Contrat d'un moteur par l'API C : [contrat-client.md](contrat-client.md).
- Réglages fins de rendu (plan 82) : chaque `RenderSetting` du catalogue par moteur est appliqué par Godot et par Unreal, ou marqué `AppliedByHost`. Scénario « rendu : réglages traités par les deux clients » (`VerifyBothClients`) : un réglage non traité par un client fait échouer le contrôle ; « rendu : catalogue par moteur » (`VerifyCatalog`) vérifie le catalogue.

- Plan 77 : `Client` (Godot), le client factice, l'adaptateur natif et le launcher ne référencent que `RacingGame.Host.Contract` (données et interfaces, aucune dépendance), plus `Host.Loader` pour Godot et le launcher, et `RacingGame.Host.Contract.Launcher` pour le seul launcher (plan 79) ; l'hôte s'ouvre par `IHostFactory`, fournie par une racine de composition (`RacingGame.Composition` chargée par nom, `RacingGame.Composition.Native` pour la DLL) ; une violation ne compile pas (scénarios « contrat d'hôte »).
- `Client` ne référence que le contrat et ne contient aucun jeton `RacingGame.Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`, commentaires compris (vérifié : « frontière : accès directs », « frontière : références du client »).
- Plan 79 : Godot et Unreal n'ont plus aucun menu ; `IPresentationServices` a disparu. Les calculs de présentation (filet, voyants, eau du pare-brise, sillage, herbe, bas-côtés, pneus) sont tenus par l'hôte (`FrameView` 15, API C 25) ; le contrat du launcher est `RacingGame.Host.Contract.Launcher`, séparé de `Host.Contract`.
- Les clients affichent et transmettent : ni menu, ni écran de réglage, ni décision sur une touche, ni audio, ni écriture de réglages, ni composition. Dans `Client`, hors `Controls/ControlsHost.cs`, aucun jeton `InputEventKey`, `InputEventMouse*`, `PhysicalKeycode`, `Input.IsPhysicalKeyPressed`, `Input.IsKeyPressed` (`RG2011` au build) ; nulle part `AtomicJsonFile`, `SettingsFile`, `FmodCoreAudioBackend` ; ni `OptionCatalog` (vérifié : « frontière : client image seule »).
- Tout le reste est dans `Host` : pause et reprise (`PauseArbiter`, un seul appelant de `RealtimePhysicsLoop.SetPaused`, vérifié : « pause : arbitre » et `ArchitectureScenarios`), touches du rejeu et de la caméra libre (`InputRouter`), clavier composé (`HostKeyboard`, à partir des codes `HostKeys` du contrat), commandes et retour de force (`HostControls`, `FfbTuner`), FMOD, options (`OptionCatalog`). Le launcher est un client de plus (voir « Launcher »).
- Trois surfaces seulement pour un client de jeu, toutes dans `RacingGame.Host.Contract`, sans type de ces projets dans leurs signatures publiques, sans exception (vérifié : « frontière : surface de l'hôte ») : l'image (`FrameView`, `HostBuffers`), le chargement (`SessionInfo`), les entrées (`HostCommands`, `HostEvents`, réglages de rendu `IHostRenderSettings` (qui porte aussi `RenderSetting`, réglages fins), `IGameSession.NotifyKeyPress`, `SetFocused`, `NotifyPointer`). Toute donnée qui change au fil de la session passe par l'image : le client ne lit ni `VehiclePresentation`, ni `StageStatus`, ni météo, ni tampon de l'hôte autrement.
- Un calcul de présentation dont un autre moteur aurait besoin (déformation de pneu, aspect du ciel, texture de gomme, état de la piste du HUD) est fait par l'hôte et publié ; le client applique et ne calcule pas. Chaque transfert est relevé par « frontière : équivalence <domaine> ». Les tirages de l'herbe (`rg_host_grass_chunk`, `GrassInfo.PointOrder`), la courbe de densité de l'herbe selon la distance (`GrassInfo.DensityByDistance`, `SceneConstants.GrassDensitySamples` échantillons ; les clients l'interpolent et appliquent `PresentationConstants.GrassDensityBoost`), la carte des bas-côtés (tampon) et les voitures du sillage (`FrameView.Wake`) sont calculés par l'hôte ; les constantes de rubans et de bord de piste sont dans le contrat (`SceneConstants`) : le client ne les recopie pas.
- Particules (plan 81) : l'hôte publie chaque particule (`ParticleSpawns`, `rg_host_particle_spawns`) et la table d'apparences (`ParticleLooks`) ; Godot (`GpuParticles3D`) et Unreal (Niagara) ne font que les émettre (vérifié : « frontière : particules »).
- `RacingGame.Host.Native` est un client comme un autre : il ne référence que `Host.Contract` ; l'hôte lui est relié par la racine `Composition.Native` ; aucun client ne le référence. Un client natif (Unreal) transmet touches, focus et souris comme Godot (`rg_host_notify_key`, `rg_host_set_focused`, `rg_host_notify_pointer`) ; la règle de chaque touche ou clic reste dans `Host`.
- **Launcher** : ne référence que `Host.Contract` et `Host.Loader` (réglages, commandes, partie lancée par `ILauncherUserData`, `IHostControls`, `ILauncherSession`, `ILauncherServices`), charge `Composition` par nom, seuls paquets NuGet `Avalonia*`, ni code natif ni lancement de processus (vérifié : « frontière : launcher », « architecture »). Le jeu est seul écrivain des réglages de son moteur tant qu'il tourne ; un dossier utilisateur par moteur (vérifié : « options : verrou », « options : lecture seule », « options : dossier utilisateur »). Le volant n'est jamais ouvert par deux processus (vérifié : « contrôles : suspension »).
- **Lien launcher** : le client n'a aucune logique de lien. `RacingGameRoot` lit seulement l'argument `--link` (`ReadLinkName`) et le passe à `HostOptions.LinkName` ; le bandeau de pause lit `FrameView.PauseState` (`HostPauseState.PausedInLauncher`). Le jeu reste seul écrivain de ses réglages et seul propriétaire du volant pendant la pause : le launcher ne fait que demander un réglage par `set`, appliqué par le catalogue du jeu. Liaisons, profils, calibration et test d'effet restent hors partie.
- Un champ publié dans le bloc `Damage` de la vue est lu par les deux clients ou figure dans la liste de décisions utilisateur nommée (`DecisionUtilisateur`, vérifié : « frontière : dégâts lus par tous les clients »).
- Le client Godot est soumis au contrôle « frontière : client Godot sans fichier de contenu » (aucun nom de fichier de contenu codé, deux entrées admises). La grille des murs est calculée par le cœur (`WallGroundGrid`, `RacingGame.Frontend/Scene`) et publiée (`StageSceneInfo.WallGround`) ; les constantes de règle des deux clients sont dans `PresentationConstants`, vérifiées par « frontière : constantes de présentation ».
- Une règle de présentation n'est codée qu'une fois, dans le cœur ; les clients (Godot, Unreal) et l'import (`tools/unreal`, `tools/reference_client`) l'appliquent. Deux contrôles le verrouillent pour Unreal : « frontière : client Unreal sans règle » (aucun nom de symbole supprimé, aucun nom de fichier de contenu dans un script, JSON lu seulement par les fichiers admis) et « frontière : champs consommés (Unreal) » (chaque champ feuille de `FrameView` lu par son chemin dans le code d'Unreal, relevé `RacingViewReadout.cpp` exclu ; attentes dans `ClientRegistry.NotRead`). Hachage et constantes de placement de l'herbe, libellés du retour de force, matériaux multicouches et de route, feuillage par essence viennent de la description de scène ou de `rg_session_info`.
- Trois contrôles empêchent qu'une règle passe d'un client à l'autre : « frontière : aucun client ne cite l'autre » (aucune source d'Unreal, de `tools/unreal` ni de Godot ne nomme un fichier ou un type de l'autre client), « frontière : formules en double » (aucun littéral numérique caractéristique, soit un exposant, trois chiffres significatifs ou trois décimales, n'est commun aux deux clients hors du reliquat fermé `src/RacingGame.Physics.Headless/doublons-formules.txt`, qui ne grossit pas ; la loi de phase de la lune sert d'auto-test) et « frontière : table de densité de l'herbe » (taille de la table du shader Godot et du matériau Unreal égale à `SceneConstants.GrassDensitySamples`). Les deux contrôles de symboles refusent aussi les noms des anciennes formules (température de couleur, courbe de densité de l'herbe, loi de phase) dans Godot comme dans Unreal.
- Une donnée manquante au client s'ajoute au contrat de frontière, jamais par un accès direct. Ajouter un champ à `FrameView` : procédure dans [RacingGame.Host](../src/RacingGame.Host/README.md#ajouter-un-champ-à-frameview), vérifiée par « frontière : champs consommés ». Un client qui n'utilise que `RacingGame.Host.Contract` doit suffire (« frontière : client factice », « client de référence : API seule »).
- « frontière : couverture du contrat (<client>) », un par client du registre : chaque export de `rg_host.h` et chaque option de session (`OfflineStep`, `ReplayCameras`, `ReplayPath`) est utilisé par le client, sauf plomberie C, diagnostic, équivalent en données (`CsClientReader.DataEquivalents`) ou dérogation `FrontiereCouvertureScenarios` (`plan 84, prompt NN`, retirée par ce prompt).

### Solveur

- `VehicleSimulator` orchestre ; chaque sous-système est un composant `internal sealed` de `Physics/Simulation/` (`*Model`) qui possède son état, expose `Reset` et des méthodes de pas à entrées explicites, des sorties en lecture seule, et ne référence pas `VehicleSimulator` (vérifié). Les partiels de `VehicleSimulator` gardent la chaîne du pas. [Composants et règles de modification](../src/RacingGame.Physics/README.md#organisation-interne-de-vehiclesimulator)
- Aucune allocation dans `Step` : objets créés au constructeur ou au `Reset`, tableaux préalloués ; ni interface, ni méthode virtuelle, ni LINQ, ni fermeture dans le pas (vérifié : 0 octet par pas, `SolverFingerprintScenarios`).
- Déterminisme : à version, véhicule, circuit et fréquence identiques, un même flux de commandes donne le même résultat au bit près (vérifié : `fingerprints/solver.json`, rejeu). Une refactorisation conserve l'ordre des opérations flottantes et les types (`float`/`double`). Un changement de comportement voulu régénère l'empreinte (`--update-fingerprints`) dans un commit qui le justifie.
- Déterminisme des contrôles : voir `docs/regles-agents.md` (« Scénarios et seuils ») ; le build le vérifie (`RG2009`, exceptions dans `src/determinisme-adaptateurs.txt`).
- `SolverRevision.Current` s'incrémente avec chaque changement de comportement qui régénère `fingerprints/solver.json` (vérifié : `SolverFingerprintScenarios`, « incrémenter SolverRevision »). Un rejeu enregistré sous une autre révision est refusé (vérifié : `ReplayCompatibility`).

### Règles de threads

- Chaque état partagé a un seul écrivain. Les échanges entre threads passent par `TripleBuffer` (valeur récente) ou des anneaux SPSC sans verrou.
- Aucun verrou dans le solveur ni dans le callback DSP. Côté session, seuls des verrous courts, sans allocation, protègent la remise des commandes du thread principal (`ConfiguredDriver`, `WheelDriver`) et les métriques de boucle ; ne pas en ajouter d'autres. La phase des adversaires synchronise par compteurs `Interlocked` et un `ManualResetEventSlim` armé une fois par lot, sans verrou. L'API Godot seulement sur le thread principal.

### Données et code

- Contenu commun (véhicules, circuits, surfaces, végétation) dans `content/`, jamais dans un projet de client : aucun `vehicle.json`, `stage.json`, `vegetation.json` ni `species.json` sous `src/`, jonctions non suivies (vérifié : « architecture : contenu hors de src »).
- Une valeur par défaut est définie une seule fois (constante `Default*` ou instance de specs), jamais recopiée entre configuration et specs.
- Un champ de manifeste touche client et validation : il passe par `vehicle.schema.json` et `tools/content/validate_vehicle_schema.py`.
- Le vocabulaire de matériaux de spéciale (`StageLook` et ses énumérations) est fermé : chaque valeur est traitée par Godot (`case Enum.Valeur`) et par l'import Unreal (`HANDLERS` de `rg_look_import.py`), et `tools/unreal/rg_vocab.py` est la sortie de `HeaderGenerator --write`. Une valeur sans gestionnaire ou un `rg_vocab.py` périmé fait échouer le build (vérifié : garde-fou G6 `check-boundary.ps1 -DossierUnreal`, scénario « vocabulaire : tous les clients »). Aucune clé propre à un circuit.
- 500 lignes au plus par fichier de production (hors `Physics.Headless`) ; les exceptions temporaires sont listées avec leur raison. Les quatre liaisons du SDK FMOD (`src/RacingGame.Audio.Fmod/Bindings/`, code tiers) sont hors de la règle, nommées une par une dans une liste distincte (vérifié).
- Les réglages communs dans `src/Directory.Build.props` activent l’optimisation du compilateur pour tous les projets, y compris depuis l’éditeur Godot et dans les exports Debug. Le style est défini dans `.editorconfig`.
- La compilation NativeAOT (`RacingGame.Host.Native`) vise `x86-64-v3` et privilégie la vitesse : la DLL exige un processeur avec AVX2 et FMA. Ne pas abaisser ce niveau : en `x86-64-v2`, l’empreinte du solveur diffère de celle du JIT. Contrôle : `./tools/native/run-bench.ps1`.

## Flux d'une commande

Le client transmet la touche (`ControlsHost` → `IGameSession.NotifyKeyPress`, thread principal) ; l'hôte la décide (`HostControls`, `PauseArbiter`, `InputRouter`) puis lit clavier et instantanés DirectInput → `DrivingCommandMapper` (`RacingGame.Controls`, relevés et appuis → commande, effets demandés) → valeurs normalisées → `IDriverCommandSource` → `IVehicleSimulation.Step` → `VehicleFrame` brut → `StageTiming` → `PublishedStep` → `TripleBuffer` → `GameHost.Tick` (`VehiclePresentationInterpolator`) → `FrameView` (et `HostBuffers`) → `RacingGameRoot` applique aux nœuds : voiture, caméra, HUD.

1. `RealtimePhysicsLoop` cadence la session à pas fixes de 2,5 ms à 400 Hz, 1,25 ms à 800 Hz, 1 ms à 1 000 Hz (défaut) et 0,5 ms à 2 000 Hz (deux pas par échéance de 1 ms). Les échéances sont monotones. Après un retard, la boucle conserve jusqu’à quatre lots à rattraper par défaut et compte les lots excédentaires comme abandonnés. Le scénario « Rattrapage borné après un retard à 400 Hz » vérifie ce cas. La fréquence choisie prend effet au lancement suivant. Le pas effectif est `PhysicsSession.Rate`. [Fréquences](force-feedback.md#fréquence-de-simulation-et-de-traitement)
2. À partir de l'état brut du pas `n`, la session fournit une `DriverObservation` et demande la commande du pas `n + 1`. Une source scriptée, l'IA ou un `ReplaySource` peut remplacer les périphériques.
3. `StageTiming` évalue le segment entre deux positions brutes ; le temps de franchissement d'une porte est interpolé dans le pas. La publication rassemble véhicule, statut de la spéciale, tick, temps simulé et identifiant d'essai.
4. Le thread principal peut sauter des publications ; l'interpolateur reste au plus 5 ms derrière la dernière. Le chrono du HUD vient de `FrameView.Stage`, rempli par l'hôte depuis le `StageStatus` brut. Au reset, les publications de l'ancien essai sont écartées et le tick repart à zéro ; la session conserve le meilleur temps.

Les axes analogiques (volant, pédales) peuvent suivre un chemin court : le worker DirectInput publie les axes dans un `FastAxisChannel`, et `ConfiguredDriver` les relit à chaque pas. Une valeur d'une autre génération que la capture de l'image, ou plus vieille que 0,02 s (`FastAxisMaxAgeSeconds`), est ignorée. Pour le numérique (boutons, sélecteurs), la capture de l'image reste prioritaire. Les scénarios « retard de l'axe par l'image » et « par le canal rapide » (`PilotLoopScenarios`, banc) mesurent les deux chemins.

La session peut alimenter à chaque pas une file SPSC `SkidMarks` de points de contact interpolés, consommée par le thread principal. `ConfigureSkidMarks` active le flux : `SpacingMeters` fixe l'espacement (0,05 m), `OnsetSaturation` et `FullSaturation` la saturation du pneu où la trace commence puis devient pleine (1,2 et 2,5 ; 1 = toute l'empreinte glisse), `StartWatts` et `FullWatts` les seuils de puissance de frottement (4 000 et 30 000 W), `FrontWidthMeters` et `RearWidthMeters` la largeur (0,30 et 0,33 m). L'intensité est le produit des deux rampes (`SkidMarkSettings.Intensity`) : un pneu qui tient ne marque pas, quelle que soit l'adhérence qu'il utilise. Les pertes dues à une file pleine sont comptées par `Dropped` ; un nouvel essai ou une interruption de glisse ouvre un nouveau ruban.

La session publie un instantané de la grille de gomme toutes les 0,25 s au plus, après le pas du solveur. La conversion des cellules en octets utilise les instructions vectorielles quand elles sont disponibles. Le scénario « gomme : format, interpolation, adhérence et publication » compare les octets des trois canaux à la conversion scalaire. Le client met à jour sa texture à partir de `HostBuffers` ; la révision `FrameView.Ground.RubberRevision` indique quand la réécrire.

## Threads

| Thread | Responsabilité |
|---|---|
| Principal Godot | Transmission des entrées (`ControlsHost`), présentation dans `_Process`, interpolation, HUD, caméra, mise à jour FMOD Studio. |
| Simulation | `RealtimePhysicsLoop` → `PhysicsSession` : commandes, `Step`, chrono, publication dans un `TripleBuffer`. |
| Lien avec le launcher | Tâche de lecture du tube (`LinkEndpoint`) : les lignes JSON sont rangées dans une `ConcurrentQueue`. Les messages sont traités sur le thread principal, dans `GameHost.Tick` (jeu) et `EngineSession.Update` (launcher). |
| Adversaires (travailleurs) | `PhysicsSession` (`OpponentWorkers.cs`) : threads dédiés, à la priorité du thread de simulation, qui font avancer les grappes d'adversaires pendant la phase des adversaires d'un pas (`Math.Clamp(ProcessorCount / 2 - 2, 0, 6)`, aucun sous 4 adversaires). Le thread de simulation prend des grappes comme eux ; le journal d'eau est rejoué par indice ; ni joueur ni publication. Spin pendant un lot, au plus 50 µs entre deux lots, puis sommeil. Libérés par `Dispose` de la session. |
| Retour de force | `ForceFeedbackRuntime` (`RacingGame.Controls`) traite les publications à sa cadence. Le worker matériel de `DirectInputWheelService` (`RacingGame.Controls.DirectInput`) possède les périphériques ouverts et publie les axes analogiques dans `FastAxisChannel` (compilé par `FastAxisMap`). Un thread de découverte lui transmet la liste des périphériques via un `TripleBuffer`. Le tampon de couple n'a qu'un lecteur. |
| Callback DSP FMOD | Vibrations des roues et essuie-glaces, alimentés par `CabinVibrationQueue` et `WiperAudioQueue` (un élément par pas, SPSC). [Audio](../src/RacingGame.Audio/README.md) |

## Chemins de présentation

Le solveur publie dans `VehicleRenderSnapshot` → `VehicleFrame.Presentation` → `PublishedStep` → `GameHost.Tick` (`VehiclePresentationInterpolator` et calculs de présentation, côté hôte) → `FrameView` / `HostBuffers` → `RacingGameRoot` / `VehicleView`, qui n'appliquent que ces données.

- **Scène statique** : `StageSceneDescription` et `VehicleSceneDescription` (`RacingGame.Frontend/Scene`, copies dans `SessionInfo.StageScene` et `VehicleInfo.Scene`) donnent une fois les règles de la scène (matériaux, herbe, végétation, bord de piste, rubans, passages couverts, nœuds du véhicule). Godot les lit pour son rendu ; l'import Unreal les lit par `rg_content_describe_stage` et `rg_content_describe_vehicle` (API C version 15). La description du véhicule porte aussi `keychain` (activé, modèle) et `tireDeformation` (activé, pneus relatifs au groupe de roue), champs ajoutés au JSON v1 ; le pivot du marqueur « Keychain » est dans `nodes`. `materials_look.json` (version 2) y est publié en vocabulaire générique fermé (`StageSceneInfo.Look`, objet `look` du JSON depuis l'API 20) et, dérivés de lui, en rôles (`StageRoles` : listes de noms de matériaux et de nœuds du GLB, mêmes expressions que l'ancien Godot) et des valeurs (`StageValues` : réglages de contenu bornés), publiés dans le JSON de description version 1 (`roles`, `values`). Seul l'hôte lit `materials_look.json` ; Godot n'en relit que `vegetation.haut` (rendu Godot pur : niveaux de détail et ombres des arbres), liste `RenduGodotPur` du scénario « frontière : Godot ne lit pas materials_look.json ». Aucune copie de ces règles dans les clients. Oiseaux : `StageSceneDescription.Birds` (espèces, modèles, rig) fait partie de la scène statique (`SceneInfo.Birds`, JSON de description) ; Godot crée son `BirdField` seulement si la liste n'est pas vide, Unreal son `RacingWildlife` au même titre.

- **Tableau de bord** : `DashboardSignals` (signaux identifiés par des chaînes stables, calculés par l'hôte ; `FrameView.Dashboard` les porte, dont `lapDeltaSeconds` de la spéciale). `VehicleDashboardLights` évalue `DashboardLightsEngine` à l'heure réelle (section `dashboardLights` du package) ; les écrans (`dashboardDisplay`, `lapTimerDisplay`, voir « Écrans de bord ») sont dessinés par `DashboardScreen` dans un `SubViewport`, en vue intérieure seulement.
- **Télémétrie FFB** : `ForceFeedbackRuntime` → `FfbView` dans `FrameView` (version 7, `Transmission`) → `FfbTelemetryHud` ; la ligne est « périmée » après 0,25 s sans publication. Réglage au volant : actions `FfbTune*` traitées par `FfbTuner` (hôte), pas de panneau dans le client.
- **Pause** : `PauseArbiter` (raisons Editing, Replay, User, Countdown) décide ; `FrameView.PauseState` et `ResumeCountdown` (3 s) sont affichés par `MinimalHud.PresentPause`.
- **Commandes de cockpit** : touche transmise → hôte → `VehicleSettingsSession` (règles dans `CockpitAdjustments`) (choix par véhicule dans `VehicleUserSettings`) → `DriverInputs.Cockpit` → solveur, qui publie les valeurs appliquées (`absLevel`, `tcLevel`, `brakeBiasFrontPercent`, `engineMap`). `PitLimiter` suit le même chemin.
- **Essuie-glaces** : `WiperSystem` avance à chaque pas physique (`PhysicsSession.ConfigureWipers`) à partir du mode de `DriverInputs`, donc rejoué ; angles publiés dans `FrameView.Wipers`, appliqués par `VehicleWiper`. [Détail](../src/RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement)
- **Caméra capot** : `HoodMountDynamics` avance à chaque pas physique (`PhysicsSession`, après les essuie-glaces) et publie `VehiclePresentation.HoodMount` ; l'hôte en fait une moyenne par image (`HoodMountSampler`) pour `CameraRig`. Présentation seule, rien ne revient au solveur.
- **Mouvements de caisse** : `VehicleBodyMotion` dérive une fois par image vitesse et force spécifique de la caisse pour `DriverBodyDynamics` et la caméra intérieure ; intensité `VehicleUserSettings.ViewMotionPercent`. Ce réglage « mouvements de vue » règle aussi les secousses et la poursuite des caméras de conduite (`CameraMotion`, `CameraRig`).
- **Déformation des pneus** : `TireDeformationSet` (si `HasTireDeformations`) → `TyresPublisher` (hôte, `TireDeformationVisualizer`) → `FrameView.Tyres.Shapes` → `VehicleTireDeformation` → `TireDeformation.gdshader` ; la même forme alimente le HUD (`TireHudProfile`). [Modèle de pneus](tire-model.md#déformation-visuelle)
- **Effets du modèle** : `VehicleView` appelle chaque `IVehicleVisualExtension` ([contrat](../src/clients/RacingGame.Client.Godot/Vehicle/IVehicleVisualExtension.cs)) par image (`Present`), à chaque essai (`Reset`) et à la construction des roues (`AttachWheel`). Ajouter un effet : implémenter l'interface, une fabrique statique qui rend `null` si le modèle ne convient pas, `Register` dans `VehicleView._Ready`.
- **Émissions des pneus** : `TireEmissionModel` → `VehicleRenderSnapshot.TireEmissions` (si `HasTireEmissions`) → `VehicleFrame.FromSnapshot` → `FrameView.Tyres.Emissions` (publié par `TyresPublisher`, dernier échantillon, sans interpolation). Compteurs de masse cumulés depuis le `Reset` : le client émet la différence entre deux images et repart de zéro si un compteur décroît ou si l'essai change. La différence est convertie en nombres de particules par roue dans l'hôte (`EffectsPublisher`, `EmissionParticleBudget`, testé en headless : reste, plafond de 48 par image et par émetteur, remise de référence) et publiée avec les autres particules (`ParticleSpawns`, voir « Frontière client »). Côté client : `VehicleTireEmissions` (`IVehicleVisualExtension`) crée par roue des émetteurs de fumée, vapeur (voile léger et bref), gerbe, poussière et projections et émet ce qui est publié ; sans requête de surface ni seuil de glissement, la seule donnée par surface est la couleur. [Modèle de pneus](tire-model.md#publication)
- **Eau de la piste** : `TrackWaterState` (pas du solveur) → `WaterSnapshot` (R8, toutes les 0,25 s) → `HostBuffers` (texture d'eau) → `RubberOverlay` (shader). `WeatherLook` applique `FrameView.Weather.Look` (soleil, ciel, brouillard, uniforme global `rg_offroad_wetness`, calculés par l'hôte). Lecture seule côté client. [Détail](../src/clients/RacingGame.Client.Godot/Track/README.md#piste-mouillée)
- **Dégâts** : `FrameView.Damage` (`DamageView`, publié par l'hôte) → `VehicleDamageVisualizer` (formes `dmg_<zone>`, pièces détachées) ; signal `damageWarning` ; force de l'événement audio `Impact` issue de l'énergie ; mode `HostDamageMode` (réglages hôte). [Détail](degats.md#rendu-audio-tableau-de-bord-réglage)
- **Caméra libre** : touches et souris décidées par `InputRouter` (hôte) ; état de `ChaseCamera` (`ChaseCamera.Free.cs`) ; logique pure dans `FreeCameraRig` (`RacingGame.Controls`, testée en headless).
- **Présentation publiée par l'hôte (plan 68, `FrameView` version 11)** : `IFramePublisher` s'exécute sur le thread principal, une fois par image, avec `FrameContext` (plan 72 : un seul point d'appel dans `Tick`, une boucle ordonnée). Publieurs : `TyresPublisher`, `OpponentPublisher`, `SprayPublisher`, `WeatherPublisher`, `SurfacePublisher` (surface du véhicule, film d'eau), `HudPublisher` (HUD, libellés du rejeu), `DashboardPublisher` (écrans de bord), `WeatherFxPublisher` (météo de présentation), `EffectsPublisher` (émissions, gerbes, herbe écrasée, ornières), `CameraDirector` (poursuite, postes TV, embarquée, capot, arrière, caméras de rejeu), `BirdPublisher` (oiseaux : niveau de détail par distance, écarte les oiseaux hors portée, `BirdCount`). Godot n'applique que `view.Surface`, `view.Hud`, `view.Dashboard`, `view.WeatherFx`, `view.Effects`, `view.Camera`.

## Points d'extension

- **Autre solveur** : implémenter `IVehicleSimulation` avec un constructeur qui reçoit `SimulationSetup`, puis `SessionCompositionRequest.SimulationFactory` (`RacingGame.Session`), transmise par `HostOptions.SimulationFactory` (interne à l'hôte, renseignée par une racine de composition ou un scénario headless) ; aucun client ne choisit le solveur. Déformation des pneus facultative (`HasTireDeformations` faux : pneus au repos). Pour ne changer que la loi d'effort : `ITireForceModel` via `SimulationSetup.TireForceModel`. [Contrat](../src/RacingGame.Physics/Contracts/IVehicleSimulation.cs) · [Pneus](tire-model.md#frontière-du-modèle-defforts-itireforcemodel)
- **Autre traitement FFB** : implémenter `IForceFeedbackProcessor`, l'enregistrer par `ForceFeedbackProcessorCatalog.Register` ou `HostOptions.ForceFeedbackProcessors` ; le choix (page Retour de force du launcher ou actions de réglage en roulant) est enregistré dans `ProfileFfb.Processor` (défaut « physique », identifiant inconnu résolu en Physical). Le matériel reste injecté par `IForceFeedbackHardware`.
- **Ajouter un message au lien** : un `record` `ILinkMessage` dans `src/RacingGame.Host/Link/LinkMessages.cs`, avec son type en tête et son entrée dans `LinkJsonContext`. Le traitement se range côté jeu dans `PumpLink` (`GameHost.Link.cs`) et côté launcher dans `UpdateLink` (`EngineSession.Link.cs`). Une ligne inconnue est ignorée ; un changement incompatible passe par `LinkProtocol.Version`. [Lien](../src/RacingGame.Host/README.md#lien-avec-le-launcher)
- **Ajouter une option** : un descripteur `OptionEntry` dans `OptionCatalog.<Groupe>.cs` (borne, défaut, visibilité, écriture dans `Host`) ; le launcher la lit par `OptionReader`, sans règle propre.
- **Autre moteur de jeu** : un client n'a qu'à afficher l'image et transmettre les entrées. Fournir `HostLaunch` (contrat : `HostEngine`, d'où vient le repère ; dossier de contenu ; dossier utilisateur ; fenêtre ; audio), puis `IHostFactory.Open`, `CreateSession`, `Tick` et `Dispose`. Lire `SessionInfo` une fois après la création, appliquer `FrameView` et `HostBuffers`, transmettre touches, focus et souris (`NotifyKeyPress`, `SetFocused`, `NotifyPointer`), recevoir les événements par `HostEvents`. Le client ne voit que `RacingGame.Host.Contract` : réglages, commandes, retour de force, pause et FMOD sont dans l'hôte (`HostAudio.Fmod`). Les extensions de périphérique (`IControlBackend`), de pilote virtuel (`IDriverCommandSource`, [contrat](../src/RacingGame.Session/IDriverCommandSource.cs)), de retour de force (`IForceFeedbackOutput`) et d'audio (contrats de `RacingGame.Audio`) se branchent dans l'hôte, jamais dans un client ; les règles de commande (boîte, limiteur, essuie-glace, reset) restent dans `DrivingCommandMapper.Map` de `RacingGame.Controls`, appelé par l'hôte. Un client non .NET passe par l'API C de `RacingGame.Host.Native` ([rg_host.h](../src/RacingGame.Host.Native/include/rg_host.h)). Guide de portage (Unreal, Unity, contrat de rendu des shaders) : [portage-moteur.md](portage-moteur.md).
- **Moteur lancé par le launcher** : une entrée `EngineLaunchSettings` (moteur, exécutable, arguments, dossier de contenu) par moteur dans les réglages du launcher. `EngineSession` remplace `{session}` par la requête écrite par l'hôte, `{content}` par le dossier de contenu, et `{link}` par le nom du tube, seulement si les arguments le contiennent (sinon pas de lien). Le défaut Unreal est `-session={session} -link={link}` ; l'éditeur se trouve par `EngineLaunch.FindUnrealEditor` (variable `RACINGGAME_UNREAL`, sinon la plus haute version UE_5.x ≥ 5.5 sous Epic Games).
- **Instantané d'état** : `ISimulationStateStore` (optionnel, `SaveState` et restauration au bit près, `StateSizeBytes` fixe) ; le solveur du joueur l'implémente.
- **Contacts externes** : `IExternalContactTarget` reçoit les impulsions résolues par la session entre voitures, hors de son propre pas.
- **Adversaires** : `OpponentRequest` (`SessionComposer`) porte la configuration, les specs, le départ et un pilote facultatif ; sans pilote, l'adversaire reste immobile.
- **Commandes** : `DriverInputs` porte l'angle du volant en radians, les pédales et le frein à main de 0 à 1 ; rapport `-1` arrière, `0` neutre, positif en avant. [Commandes](../src/RacingGame.Physics/Contracts/DriverInputs.cs)
- **Rejeu** : `SessionComposer` prend une source injectée (`DriverOverride`) ou un fichier `Replay`, prioritaire, qui fournit sa pose initiale ; sinon un `ConfiguredDriver`. En rejeu dans le client (`--replay` ou `SessionRequest`), aucun périphérique n'est lu, `RealtimePhysicsLoop.TimeScale` ralentit ou accélère sans toucher au pas fixe, et le retour de force n'est pas branché. Comparer deux cadences d'affichage : même état initial, piste et commandes indexées par pas, comparaison des publications brutes. [Replay](replay.md)

## Couplages à surveiller

- `SimulationRate.DefaultFrequencyHz` vaut 1 000 Hz ; le pas effectif est `PhysicsSession.Rate`.
- Le chargement de la spéciale et du véhicule dans `RacingGameRoot._Ready` quitte le jeu sur toute exception ; une scène à moitié construite est libérée avant la sortie.
- `GameHost` (`RacingGame.Host`) ordonne la composition ; `RacingGameRoot` crée l'hôte puis ordonne l'assemblage Godot. `src/clients/RacingGame.Client.Godot/Assembly/` porte le chargement du véhicule (`VehicleAssembler`), la recherche de la banque FMOD (`StudioBankLocator`) et l'environnement (`WorldEnvironmentBuilder`). La racine raccorde la caméra et l'écouteur.
- `VehiclePackageLoader` charge des scènes .tscn ; visuel de la piste, écrans du tableau de bord et HUD restent propres au client Godot (aucun menu : le launcher les remplace).
- Le launcher et le jeu partagent les fichiers de l'utilisateur : `GameHost.Create` prend le verrou, `Dispose` le libère ; `HostUserData.Update` suspend la sortie FFB du launcher quand le jeu tourne. `ControlsService.RefreshSamples` alloue encore à chaque image (écart connu).
- `AdvancesTrackState` (`SimulationSetup`, faux pour les adversaires) : seul le solveur du joueur fait avancer l'état partagé de la piste (eau).
- `MaxOpponents` : `FrameView.MaxOpponents` et `PhysicsSession.MaxOpponents` valent 31 et dimensionnent les tableaux préalloués ; les deux constantes doivent rester égales.
- Les shaders `TireDeformation`, `AcMultilayer` et `TerrainSurface` sont liés au rendu Godot.

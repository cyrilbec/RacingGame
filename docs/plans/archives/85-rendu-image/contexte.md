# Chantier « rendu-image » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande (2026-12-07)

« Améliorer fortement le rendu de l'Unreal Engine » : toutes les pistes proposées en session, découpées en deux plans à la demande de l'utilisateur. Ce plan : image et lumière (débruitage DLSS, reflets, étalonnage, optique, brouillard, air chaud, fumée volumétrique). Plan 86 (`rendu-contenu`) : relief Nanite, matériaux scannés, bords de piste, végétation, herbe. Les deux sont indépendants et s'exécutent en parallèle (`/auto-plan 85 86`, ou deux sessions `/launch-plan`).

## Fiche de cadrage

- **Symptôme** : le client Unreal utilise déjà Lumen en lancer de rayons matériel, les ombres virtuelles, Nanite, Substrate, TSR ou DLSS, mais l'image reste « jeu » : reflets bruités ou figés (cache de surface en Haut, reconstruction de rayons DLSS coupée, `RacingRenderQuality.cpp` ~74), aucun étalonnage par LUT, optique neutre (aberration et reflets d'objectif à 0, `RacingEnvironment.cpp` ~113-116), pas de profondeur de champ, rayons de soleil absents, fumée en sprites plats.
- **Réussi si** : (mesurable) chaque nouveau réglage est déclaré par `HostRenderSetting`, traité par chaque moteur auquel il s'applique (garde-fou « rendu : réglages traités par les deux clients » du plan 82), relu à l'identique par `rg_host_render_setting`, et ses variables console ou propriétés vérifiées par un test d'automatisation Unreal et un contrôle Godot ; coût GPU de chaque réglage mesuré en Haut et en Ultra (prompt 10). (Essai en jeu) Imola, préréglage Haut puis Ultra, Unreal puis Godot : reflets de la carrosserie et de la piste mouillée nets et stables, étalonnage « Diffusion », aberration et reflets d'objectif contre le soleil, rayons dans le brouillard, air chaud derrière l'échappement, profondeur de champ en ralenti ; chaque réglage changé dans la page « Graphismes » se voit après relance.
- **Priorité** : qualité d'image ; tout réglable en détail, cohérent avec le plan 82 ; Ultra sans plafond de coût ; Haut : chaque effet actif par défaut (consigne durable), son coût mesuré pour que l'utilisateur ajuste.
- **Hors périmètre** : contenu des circuits et végétation (plan 86) ; application en direct (tout au prochain lancement, comme le plan 82) ; pluie (déjà couverte : `RacingCarWaterFilm`, `RippleQuality`, `RacingRain`) ; Unity ; refonte du plan 81.

## Faits établis (2026-12-07, base `main` 754e0735)

- Unreal 5.8, DX12 SM6, Substrate, Lumen HWRT, VSM, Nanite, chemin de tracé activés (`Config/DefaultEngine.ini`). Plugins DLSS et Streamline facultatifs (`RacingGame.uproject`).
- Préréglages : `RacingRender::Rows[4]` (`RacingRenderQuality.cpp` ~40-45 ; colonnes ~20-38 : `RayMode`, `ReflectionBounces`, `FrontLayer`, etc.) ; `ApplyQuality` ~63-126 ; Haut = `SurfaceCache`, Ultra = `HitLightingForReflections`.
- Post-traitement : `RacingEnvironment.cpp` ~74-116 (exposition histogramme 10-15,5, bloom 0,35, exposition locale, `SceneFringeIntensity` 0, `LensFlareIntensity` 0) ; brouillard volumétrique ~64-72 (`FxVolumetricFog`) ; aucun LUT, aucune profondeur de champ.
- Particules : plan 81 en cours (7/11) : fumée, poussière et gerbes passent par `NS_RgParticles` (Niagara) ; avant lui, `RacingParticlePool` (instances).
- Échappement : nœud `Exhaust` du modèle (scène véhicule de l'hôte, scénario frontière ~76) ; Godot y pose les retours de flamme (`VehicleView.cs` ~236) ; `FrameView.Dynamics` : `BackfireActive`.
- Plan 82 (réglages fins, à faire) : `HostRenderSetting` (rangs 0-23), `RenderSettingTable`, `RacingRenderSettings.cpp` (switch Unreal), `RenderSettingsApply.cs` (switch Godot), garde-fou « deux clients », page « Graphismes ». Ce plan s'y raccorde sans rien renommer.
- Validation Unreal : `tools/unreal/build.ps1`, `test.ps1` (`-nullrhi`, tests `RacingGame.*`), `capture-track-render.ps1` (fenêtré, `gpu.txt` : `gpu_ms` moyen sur 60 images, `-Quality`, `-State`).

## Options (étape C)

| Option | Gain | Coût | Décision |
|---|---|---|---|
| Activer seulement le débruitage DLSS et l'éclairage des reflets en Haut | fort sur les reflets, 2 prompts | faible | incluse (prompts 01, 03) |
| Toutes les pistes, réglables en détail (demande) | fort et large | 11 prompts, 5 Sonnet | **retenue** |
| Préréglages seuls, sans réglages fins | — | — | écartée : l'utilisateur veut tout paramétrer, cohérent avec le plan 82 |

## Décisions de conception

- Rangs réservés pour l'exécution parallèle avec le plan 86 : ce plan `F` à `F+11`, plan 86 `F+12` à `F+17`, `F` = premier rang libre de `HostRenderSetting` sur `main` après le plan 82 (24 si rien d'autre). Valeurs explicites dans l'énumération ; les deux plans ne touchent que la fin de l'énumération (conflit textuel trivial à l'intégration).
- Sonde avant le socle : un réglage dont la technique n'est pas disponible (reconstruction de rayons, volumes hétérogènes, bloom par convolution) n'est pas déclaré ; son rang reste réservé (commentaire), pour que « un réglage affiché agit » (plan 82) reste vrai.
- Réglages communs (sans préfixe) : étalonnage, optique, profondeur de champ, brouillard volumétrique, rayons de soleil, air chaud, à la demande de l'utilisateur (« porter le portable »). Godot fait l'équivalent le plus proche (contrat Godot) ; reflets d'objectif et bloom par convolution restent propres à Unreal.
- LUT communes : une définition (`content/look/grading.json`) et un générateur Python ; même bande 256×16 PNG pour les deux moteurs (Unreal : `ColorGradingLUT` ; Godot : `Texture3D` 16 tranches).
- Pas de montée de `RG_API_VERSION` : aucune fonction ajoutée, seulement des constantes générées. Si un contrôle l'exige, +1 au prompt 02, noté dans les acquis.
- Mesure des coûts en prompt dédié (exclusif machine), pour régler Haut ensuite sur données.

## Pré-mortem (étape E)

- Débruitage DLSS inopérant avec Lumen (doc du plugin muette) → sonde au prompt 01, réglage non déclaré si négatif.
- Réglage écrasé par `ApplyQuality` (appelé deux fois) → application dans `ApplySettings` (fin de `ApplyQuality`), test d'automatisation qui relit les variables console après les deux appels.
- Étalonnage différent entre moteurs → même PNG, tonemapper documenté ; écart accepté (essai final).
- Profondeur de champ gênant la lecture du tableau de bord → choix 2 (vue intérieure) seulement en Haut et Ultra, mise au point à 30 m, ouverture 4.
- Fumée volumétrique trop coûteuse → réglage séparé, coût mesuré au prompt 10.
- Conflit avec le plan 86 dans les `switch` des clients → chaque prompt ajoute un `case` d'une ligne qui appelle son propre fichier ; synchro et intégration résolvent.

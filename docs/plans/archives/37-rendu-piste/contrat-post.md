# Contrat — effets de compositeur

Lu par les prompts 11, 13, 14 et 21.

## Cadre commun

- Godot 4.7 : `Compositor` posé sur la `Camera3D` de jeu (et sur aucune caméra de rétroviseur). Une classe C# `CompositorEffect` par effet dans `src/RacingGame.Client/Gameplay/Post/`, avec un shader de calcul GLSL (`*.glsl`) chargé par `RDShaderFile`.
- Ordre fixe dans `Compositor.CompositorEffects`, créé par `Gameplay/Post/PostChain.cs` (prompt 11) :
  1. `CloudShadowEffect` ;
  2. `HeatHazeEffect` ;
  3. `MotionBlurEffect`.
- Le prompt 21 ajoute l'ombre lointaine **dans** `CloudShadowEffect` (`contrat-ombres-lointaines.md`) : pas de nouvel effet. Vignette et grain (prompt 22) ne passent pas par le compositeur.
- Rappel : `EffectCallbackType = PostTransparent`. On lit et écrit la couleur (`RenderSceneBuffersRD.GetColorLayer(view)`) et on lit la profondeur (`GetDepthLayer`), par groupes de 8×8.
- Données de scène : `RenderSceneDataRD.GetCamProjection()`, `GetCamTransform()`, et les matrices de la vue précédente pour le flou si elles sont exposées. Sinon, on conserve celles de l'image précédente dans l'effet.
- Uniformes poussés par push constants (au plus 128 octets) ou par un tampon uniforme. Aucune allocation managée par image : tableaux et `Rid` créés une fois, libérés dans `_Notification(Predelete)`.
- Activation par `RenderQualitySettings.Has(...)` à l'installation. Un effet désactivé n'est pas ajouté à la chaîne.
- Mesure : `gpu_ms` de la planche en Haut avant et après l'effet. On vise au plus 0,4 ms par effet en 1080p.

## Reconstruction de la position

- `ndc = (uv·2 − 1, depth)`, en profondeur inversée Vulkan de Godot ;
- `view = invProj · (ndc, 1)`, puis `view /= w` ;
- `world = camTransform · view` ;
- ciel : `depth == 0`, sans effet.

## Flou de mouvement (prompt 13)

- Vitesse : callback `PostTransparent` (la couche est à la taille interne, avant l'upscaler). `GetVelocityLayer` (disponible avec FSR2) est en UV écran, précédent moins courant, mais **ne contient que le mouvement propre des objets mobiles** (voiture, particules) ; ailleurs elle vaut `(-1, -1)`. Pour ces pixels, la vitesse de la caméra est reconstruite dans `MotionBlur.glsl` : position monde par `inverse(projection × vue)` de l'image courante, reprojetée par `projection × vue` de l'image précédente (conservée dans l'effet ; `GetCamProjection` porte la gigue de FSR2 et la profondeur inversée, comme la profondeur). La couche de couleur n'accepte pas `TextureCopy` : un premier passage la copie dans une texture de l'effet (`RenderSceneBuffersRD.CreateTexture`). En Bas, sans FSR2, l'effet est absent.
- Pour chaque pixel :
  - `v` = vitesse en UV, × `0,5` (obturateur à 180°) × `clamp(dt_ref/dt, 0,5, 2)` avec `dt_ref = 1/120` ;
  - longueur limitée à 32 px.
- N échantillons (12 en Haut, 16 en Ultra) le long de `[−v/2, +v/2]` avec un décalage de bruit entrelacé (« interleaved gradient noise »).
- Les échantillons dont la profondeur est plus proche que le centre de plus de 5 % ne contribuent pas, pour protéger la carrosserie et l'habitacle.
- Pixel avec `|v| < 0,5 px` : copié tel quel.

## Mirage (prompt 14)

- Chaleur : `heat = clamp((AirTemperatureC − 18) / 17, 0, 1) × clamp(SunEnergy / 1,4, 0, 1) × (1 − OffRoadWetness) × (1 − Rain01)`, lue dans `FrameView.Weather` et poussée par `RacingGameRoot`.
- Pour chaque pixel dont la position monde est à plus de 40 m de la caméra et à moins de 1,5 m au-dessus de la route :
  - approximation : `world.y` comparée à la hauteur de la caméra moins 1,1 m ;
  - masque `1 − smoothstep(0,03, 0,08, |viewdir.y|)`.
- Décalage UV vertical = `heat × 6 px × bruit(world.xz × 0,35 + temps × (0,8 ; 1,7))`, puis relecture de la couleur.
- Zone haute du mirage, entre l'horizon et 2,5 % au-dessous : mélange de 60 % avec la couleur du ciel lue 4 px plus haut (reflet du ciel).
- Réalisé (prompt 14) : `HeatHaze.glsl` en deux passes (copie de la couleur, puis mirage), sans commande quand `heat = 0` (mouillé) ; constantes du contrat (40 m, 1,5 m, caméra − 1,1 m, masque 0,03 à 0,08), avec des raccords doux : distance 40 à 60 m, hauteur de 1,0 à 1,5 m (et symétrique sous la route), reflet du ciel de pente de vue 0 à −0,03 (2,5 % de la hauteur d'image environ). Aucun décalage vers un pixel plus proche de plus de 10 % (bord de carrosserie). Forçage : `SetHeatHazeForVerification(float)`, valeur négative = chaleur calculée. Surcoût mesuré en Haut : +0,21 ms (Imola sec, vue `depart`), nul au mouillé.
- Renforcement (retour utilisateur, effet à peine visible sur les planches) : amplitude 1,5 → 6 px (le bruit, gain 1,8 puis bornage à ±1, atteint réellement l'amplitude), part de ciel 25 → 60 %, lecture du ciel 2 → 4 px plus haut, zone du reflet 1 → 2,5 % (pente 0,012 → 0,03) ; distance, hauteur et masque inchangés. Haut sec Imola 6,93 ms (≤ 7,0), mouillé inchangé (chaleur 0, aucune commande).

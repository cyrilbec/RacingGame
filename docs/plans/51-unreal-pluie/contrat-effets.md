# Contrat — gouttes, gerbes, brume, émissions, pare-brise, balais

Valeurs de référence : fichiers Godot cités, à reporter à l'identique (constantes, rampes de couleur, durées). Un écart voulu s'écrit dans les Acquis.

## Gouttes (`ARacingRain`)

Boîte de 40 m centrée sur la caméra, qui la suit. Gouttes sans état : `Origin` tiré dans la boîte au-dessus de la caméra, `Velocity` = (vent + (0, 0, −900)) cm/s, `Life` 0,12 à 3,5 s (`RainParticles.cs`). Émission par seconde = `max · clamp(rain_rate_mm_per_hour / 50, 0, 1) / durée de vie moyenne`. Matériau `M_RgRain` : traînée étirée le long de la vitesse, longueur = |v|/40 s, largeur 1,5 mm, translucide éclairé, opacité 0,15 (réglable sur planche). Les gouttes n'entrent pas dans l'habitacle : masquées sous le toit en vue intérieure (test de hauteur par rapport au toit de la voiture, comme Godot s'il le fait ; sinon coupure par `SceneDepth`).

## Gerbes (`ARacingSpray`)

Pour chaque voiture `c` < 32 (joueur 0) et chaque roue, débits `bow_kg_per_s`, `jet_kg_per_s`. Particules émises par image = débit · dt / masse par particule (`SprayView.cs`). Arc : vitesse initiale tangente à la roue vers l'arrière et le haut ; jet : vers l'arrière, à plat ; directions, cônes, traînées et durées de vie de `SprayView.cs`. Origine = point de contact de la roue (pose de la roue du joueur, ou position et lacet de l'adversaire). Matériau `M_RgSpray` : translucide éclairé, atténuation en profondeur 30 cm, opacité qui décroît avec l'âge.

## Brume (`ARacingSpray`, second bassin)

Les 512 bouffées de `spray_puffs` sont des positions publiées à chaque image (pas d'émission) : instances mises à jour à chaque image (position, rayon), opacité `1 − exp(−optical_depth)`, matériau `M_RgSprayMist` (sphère imposteur, bruit animé, atténuation en profondeur 1 m).

## Émissions des pneus (`ARacingTireEmissions`)

Par roue, masses cumulées `rubber_smoke_kg`, `steam_kg`, `soil_dust_kg`, `soil_debris_kg` : particules = différence de masse depuis l'image précédente / masse par particule (`VehicleTireEmissions.cs` l.20) ; vitesse `ejection_velocity`. Fumée grise claire qui grossit (×4 sur sa vie), vapeur blanche courte, poussière ocre. Valeurs de `VehicleTireEmissions.cs`.

## Balais (`ARacingWipers`, ou composant de `ARacingCarPawn`)

Nœuds `rg_vehicle_visual_info.wipers[i].node`, pivot `pivot_marker`. Rotation autour de l'axe du pivot de `yaw_rad[i]`, levée `lift_rad[i]` (`VehicleWiper.cs`, `ApplyView`). `wiper_count` = 0 : rien.

## Pare-brise (`FRacingWindscreen`)

Portage de `WindscreenDropRaster.cs`, `WindscreenWater.cs`, `WindscreenRain.cs` et des shaders `WindscreenGlass`, `WindscreenDrops` : cible de rendu des gouttes dans l'espace UV du nœud `windshield`, alimentée par `rain_rate_mm_per_hour` et `windscreen_spray_kg_per_m2_per_s`, effacée sous le secteur balayé par chaque lame (angle courant et rayon `radius_m`). Matériau du pare-brise = `M_RgCarGlass` (plan 50) + réfraction des gouttes (normale et opacité lues dans la cible). Visible en vue intérieure et extérieure.

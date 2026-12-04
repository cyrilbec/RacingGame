# Chantier « unreal-habitacle » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Suite du plan 46 (« Suite », point 5), écrit le 2026-12-04 avec les plans 49 à 55, sans nouveau cadrage (rendu d'abord, texte seul, Porsche 992 Cup).

## Fiche de cadrage

- **Symptôme** : en vue intérieure Unreal, les rétroviseurs sont gris, les écrans de bord éteints (texture du modèle), le harnais et le filet figés.
- **Réussi si** : planche `cockpit` : rétroviseurs central et latéraux qui reflètent la piste derrière, écran de bord GT3 lisible (régime, rapport, vitesse, chrono), chrono de spéciale allumé. Essai en jeu : Imola en vue intérieure, freinages et virages (harnais et filet qui bougent), écran qui suit le régime.
- **Priorité** : rendu d'abord.
- **Hors périmètre** : HUD à l'écran (plan 54), essuie-glaces et pare-brise (plan 51), sonde d'éclairage de l'habitacle de Godot (`CabinLightingInfo`) : Lumen éclaire l'habitacle sans sonde.

## Faits établis (2026-12-04)

- Godot : rétroviseurs `Vehicle/VehicleMirrors.cs` (SubViewport par miroir, rôles Center/Door/Screen, modes Reflection ou Screen, calque 1<<1 exclu) ; écrans `VehicleView.Dashboard.cs`, `VehicleDashboardDisplay.cs`, `VehicleDashboardLights.cs`, `DashboardScreen.cs`, `Gt3DashboardScreen.cs`, `AmgDashboardScreen.cs`, `GenericDashboardScreen.cs`, `LapTimerDashboardScreen.cs` ; harnais `VehicleHarness.cs`, filet `VehicleWindowNet.cs` (mouvement du pilote, `VehicleView.cs` l.80, l.172-173) ; caméra `VehicleView.Cockpit.cs`.
- API C : `rg_dashboard_view` (29 valeurs, masque de disponibilité), `rg_camera_view` (pose, `view_index`, siège). Nœuds, écrans (`DashboardDisplayInfo` : nœud, taille en pixels, origine et taille UV, transposition, mise en page, pages) et rétroviseur central (caméra ou miroir, visée) : API version 4 (plan 50).

## Décision sur la question ouverte du plan 46

Écrans de bord : **redessinés dans Unreal** (`UCanvasRenderTarget2D`, portage des écrans Godot) à partir de `rg_dashboard_view`. L'hôte ne dessine rien : une texture publiée par l'hôte imposerait un moteur de rendu 2D côté hôte et une copie par image.

## Pré-mortem

- Rétroviseurs trop coûteux (trois captures de scène) → résolution et cadence par préréglage (Bas : central seul, une image sur deux).
- Image du miroir inversée ou mal cadrée → contrôle à l'œil sur planche, réglage de la visée.
- Écran illisible (UV, transposition) → motif de diagnostic (damier numéroté) au premier essai.

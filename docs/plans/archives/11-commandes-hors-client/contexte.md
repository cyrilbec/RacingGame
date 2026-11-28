# Chantier « commandes hors client » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-28)

- `ArchitectureScenarios` ne charge pas `RacingGame.Client` : la règle « `Client` ne contient aucune règle de simulation (… aides) » n'est pas vérifiée.
- `Client/Controls/CockpitCameraSettings.cs` (291 lignes) n'utilise pas Godot. Il porte les pas d'ABS, d'antipatinage, de cartographie de pédale, l'arrondi de la répartition de freinage, la rotation des cartographies moteur, le réglage du siège, ainsi que le stockage par véhicule et la sauvegarde différée (0,5 s). Il n'est testé qu'en jeu (`tools/verify_dashboard_display.gd`, via `ControlsHost.AdjustCockpitNamed`).
- `Client/Controls/ControlsHost.Driving.cs`, `PublishDriving` (l. 47-173) : conversion pure des échantillons et des appuis en `NormalizedDrivingControls` + `GearRequest` (volant clavier, boîte en H, limiteur, cycle d'essuie-glace, regards). Les effets (reset, caméras, télémétrie, réglages) sont appelés au fil des appuis ; la sélection de cockpit est lue après la boucle, donc après les réglages de l'image.
- Sur un appui Reset : limiteur coupé, reset, `Invalidate`, commande neutre, retour immédiat. Les rapports, la bascule du HUD d'entrées et la commande de l'image sont abandonnés ; les effets déjà appelés restent.
- `DevicePress` est défini dans `Controls.DirectInput/DirectInputWheelService.cs:11`, alors que `ControlsHost` en produit aussi pour le clavier.
- `Controls` ne référence que `ForceFeedback` ; `Physics` et `Session` ne lui arrivent qu'en transitif. Les autres projets listent leurs dépendances directes (`Audio` : Physics, Session).
- Conversions de repère écrites à la main : `ChaseCamera.Free.cs:46` (Godot → ISO), `VehicleWiper.cs:72` (base) et `:90` (`ModelToBody`). `RacingGameRoot.ToIsoNumerics` ne fait qu'appeler `CoordinateConverter.ToIsoPosition`.
- `verify.ps1 -HeadlessOnly` ne compile que le projet headless.

## Décisions

- 2026-11-28 : déplacer sans changer les calculs ; les effets de commande deviennent une liste ordonnée d'actions exécutée par `ControlsHost`, avant la lecture de `Cockpit.Selection`, pour garder l'ordre actuel dans une image.
- 2026-11-28 : `CockpitCameraSettings` renommé `VehicleSettingsSession` (il porte aussi siège, FOV et rétroviseurs) ; la propriété `ControlsHost.Cockpit` garde son nom pour limiter les changements.
- 2026-11-28 : allocations par image du thread principal (LINQ de `PublishDriving`) hors périmètre ; à traiter après mesure des échéances manquées de la boucle.

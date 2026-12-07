# Contrat — apparences des particules (valeurs initiales)

Lu par les prompts 04, 05, 06, 07, 09. Table de l'hôte `RacingGame.Host/Presentation/ParticleLooks.cs` (`static ReadOnlySpan<ParticleLookView> All`, indexée par `ParticleKind`), rendue par `IGameSession.ParticleLooks`. Valeurs = rendu Godot actuel (`VehicleTireEmissions.cs` l.116-124, 315-365 ; `.Grass.cs` l.22-36, 70-94 ; `SprayView.cs` l.51-52, 88-120). Unités SI ; Unreal multiplie longueurs et vitesses par 100.

| Kind | Shape | Coll. | Lit | Fade | Vie s | Alea | Grav. | Amort. | Base m | Échelle | Taille (0 ; t ; 1) | Opac. | Spin °/s | Nuance | Rebond / frott. | Couleur | Cap. |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Smoke | 0 | 0 | 0 | 0 | 1,8 | 0,3 | +0,7 | 0,8-1,6 | 1 | 0,5-0,9 | 0,4 ; 0,35 → 1,6 ; 3,2 | 0,8 | 20 | 1-1 | 0 / 0 | 1, 1, 1 | 220 |
| Steam | 0 | 0 | 0 | 0 | 1,0 | 0,3 | +1,2 | 1,2-2 | 1 | 0,4-0,7 | 0,4 ; 0,35 → 1,3 ; 2,2 | 0,3 | 30 | 1-1 | 0 / 0 | 0,95, 0,97, 1 | 120 |
| Dust | 0 | 0 | 1 | 0 | 4,0 | 0,3 | +0,15 | 1,2-2,4 | 1 | 0,35-0,8 | 0,25 ; 0,35 → 1,5 ; 3,6 | 0,28 | 15 | 1-1 | 0 / 0 | 1, 1, 1 | 400 |
| Grain | 1 | 1 | 1 | 2 | 1,8 | 0,3 | −9,81 | 0,5-4 | 1 | 0,5-1,8 | 1 ; 0,35 → 1 ; 1 | 1 | 0 | 0,7-1,2 | 0 / 0 | 1, 1, 1 | 12000 |
| Sheet | 1 | 1 | 1 | 0 | 0,8 | 0,3 | −9,81 | 1-3 | 1 | 0,6-1,5 | 0,5 ; 0,35 → 1 ; 1,5 | 0,85 | 0 | 0,8-1,1 | 0 / 0 | 1, 1, 1 | 1500 |
| Clod | 2 | 2 | 1 | 2 | 3,0 | 0 | −9,81 | 0-0 | 0,007 | 1-1 | 1 ; 0,85 → 1 ; 0 | 1 | 0 | 0,75-1,15 | 0,12 / 0,9 | 1, 1, 1 | 1500 |
| Turf | 2 | 2 | 1 | 2 | 3,0 | 0,2 | −9,81 | 0,1-0,8 | 0,022 | 1-1 | 1 ; 0,85 → 1 ; 0 | 1 | 0 | 0,7-1,15 | 0,42 / 0,6 | 1, 1, 1 | 400 |
| Shred | 1 | 1 | 1 | 2 | 2,4 | 0,3 | −9,81 | 7,2-9 | 0,07 | 0,6-1,5 | 1 ; 0,85 → 1 ; 0 | 1 | 0 | 0,75-1,25 | 0 / 0 | 1, 1, 1 | 3000 |
| SprayBow | 0 | 0 | 0 | 1 | 0,6 | 0,3 | −9,8 | 0-0 | 1 | 0,35-0,7 | 0,6 ; 0,4 → 1,3 ; 1,9 | 0,45 | 0 | 1-1 | 0 / 0 | 0,92, 0,96, 1 | 3000 |
| SprayJet | 0 | 0 | 0 | 1 | 0,5 | 0,3 | −9,8 | 0-0 | 1 | 0,2-0,45 | 0,6 ; 0,4 → 1,3 ; 1,9 | 0,35 | 0 | 1-1 | 0 / 0 | 0,92, 0,96, 1 | 4000 |
| Impact | 0 | 0 | 1 | 0 | 1,4 | 0 | +0,1 | 0,5-1 | 1 | 0,12-0,3 | 0,4 ; 0,35 → 1 ; 2 | 0,06 | 0 | 1-1 | 0 / 0 | 1, 1, 1 | 600 |

- « Taille (0 ; t ; 1) » : `SizeStart ; SizeMidT → SizeMid ; SizeEnd`. « Échelle » : `ScaleMin-ScaleMax`. Clod et Turf : l'échelle est `ParticleSpawnView.Scale`. Spin : angle initial aléatoire sur ±180° pour les bouffées (Shape 0).
- Cap. des gerbes : pour toutes les voitures (un émetteur par genre, pas par roue) ; les autres : par roue.
- Particularités du client, hors table : textures de bouffée, shaders de grain (`SoilGrain.gdshader`, `GrassDebris.gdshader`), teinte des sols (`SoilPalette`), fondu de proximité, collision par champ de hauteur (Godot) ou profondeur de scène (Niagara), sous-émission `Impact` au contact d'un `Grain`.

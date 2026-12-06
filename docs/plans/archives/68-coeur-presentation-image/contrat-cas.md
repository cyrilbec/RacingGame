# Contrat — règles à transcrire et cas de référence

Lu par les prompts 02 à 08. Valeurs relevées dans le client Godot le 6 décembre 2026 (`src/clients/RacingGame.Client.Godot/`) ; le code cité fait foi en cas d'écart, à signaler.

| Domaine | Source (lignes ~) | Règle |
|---|---|---|
| Note | Les noms non suivis de backticks (IntegrateBugs, IntegrateRubberSpecks, UpdateDiscs, FormatGear, SteeringText, SetTireData) sont ceux du client d'origine (commit f6d9e94c), retirés par les prompts 03 à 05 : les publieurs les ont repris sous d'autres noms (SurfacePublisher.Integrate, HudPublisher.PublishSteering, PublishTires) | Source historique, pas de code à chercher |
| Surface | `Vehicle/VehicleSurfaceState.cs` 55-68 `Present`, 84-123 `Integrate`, 128-139 IntegrateBugs/IntegrateRubberSpecks, `Scratch` | Entrées : `Dynamics.SpeedMps`, `Tyres.Presence` bits 3 et 7, `Tyres.Emissions[i].Surface`, `Weather.Rain01`, `Damage.CrushMeters[10]`. Gains : gerbe 1/300 000 + hors piste/400 + mouillé/40 000 ; avant 1/150 000 ; toit hors piste/2 000 − pluie/600 ; poussière 1/100 000 ; insectes /150 000 et gomme /300 000 au-dessus de 15 m/s ; rayure pleine à 0,05 m d'écrasement ; accélération lissée τ = 0,08 s |
| Disques | même fichier 148-164 UpdateDiscs, `Glow` | `SmoothStep(450, 900, T)` ; couleur 450-750 °C rouge foncé → orange, 750-950 orange → jaune-blanc ; énergie 6·g² |
| Film d'eau | `Vehicle/WaterFilm.cs` 9-12, 43-60 | `RainGain` 0,25, `FlowGain` 0,6, `MergeGain` 0,15, pas borné à 1/30 s |
| HUD | `Gameplay/MinimalHud.cs` 290-310 `Present`, 368-375 FormatGear, `FormatTime` | « 000 km/h » (m/s × 3,6) ; « RPM 0000 » ; temps `mm:ss.ss` (minutes = ⌊s/60⌋) |
| Volant | même fichier 244-258 SteeringText | « VOLANT » en degrés entiers, « ROUES » au dixième, culture fr-FR, fraction de barre bornée à ±1 (affichée ±100) |
| Essence | même fichier 279-288 `PresentFuel` | L = kg / max(densité ; 0,1) ; orange (1 ; 0,55 ; 0,15) si `LowFuel` > 0,5 |
| Pneus | même fichier 265-276 `TireTemperatureColor`, 396-430 SetTireData | bleu (0,24 ; 0,53 ; 0,93), vert (0,30 ; 0,90 ; 0,46), rouge (0,96 ; 0,25 ; 0,18) ; transition max(0,7·(max − min) ; 12) ; fenêtre avant X/Y, arrière Z/W |
| Météo du HUD | même fichier 220-228 ; `RacingGameRoot.Presentation.cs` 38-43 | « PLUIE xx % » borné 0-100 ; flèches ↗ ↘ → ; Sec, Humide, Mouillé, Détrempé |
| Rejeu | `Gameplay/ReplayController.cs` 51-146 (libellés 75-94) | statut, avertissement, aide, fin ; vitesses de lecture |
| Écrans | `Vehicle/DashboardScreen.cs` 73-83 `StepPage`, 156-175 `FormatTime` (m:ss.000), `FormatMinutes` (« — » au-delà de 36 000 s) ; `LapTimerDashboardScreen.cs` 24-28 (écart « +0.00;-0.00;0.00 ») ; `Gt3DashboardScreen.cs` 74-271 ; `AmgDashboardScreen.cs` 80-82, 121-123, 159-162 ; `GenericDashboardScreen.cs` 90-91, 140-148, 167-168, 232 | écart vert si ≤ 0, rouge sinon ; L = kg / densité ; L/min |
| Nuages | `Gameplay/CloudField.cs` 16-25, 56-79 | période 12 000 m, vent mini 3 m/s, vitesse max(3 ; 1,5 · vent moyen), azimut 45° par défaut, lissage de la couverture 10 s, NaN = inchangée |
| Mirage | `RacingGameRoot.Presentation.cs` 66-82 `HeatHaze01` | clamp((T − 18)/17) × clamp(SunEnergy/1,4) × (1 − clamp(OffRoadWetness)) × (1 − clamp(Rain01)) |
| Pluie | `Gameplay/RainParticles.cs` 14-16, 133-155 | 20 000 gouttes à 100 %, chute 9 m/s, durée clamp(30/v ; 0,12 ; 3,5) s, traînée clamp(v/40 ; 0,3 ; 2,2) m ; vitesse caméra : `RacingGameRoot.Presentation.cs` 48-61 |
| Émissions | `Vehicle/VehicleTireEmissions.cs` 27-36 `StyleOf`, 48-49, 168-174, 214-296 | masse par particule : fumée 0,00015, vapeur 0,002, poussière 0,002 kg ; styles sable (0,0012 ; 0,03 ; 0,12 ; 1 ; 0,035), gravier (0,006 ; 0,08 ; 0,03 ; 2,4 ; 0,02), terre (0,0015 ; 0,04 ; 0,08 ; 1,3 ; 0,03), herbe (0,008 ; 0,035 ; 0,025 ; 1 ; 0 ; 0,0012) ; budget : `EmissionParticleBudget.Take` |
| Herbe, ornières | `Track/GrassDamageField.cs` 13-19, 50-114 ; `Track/SoilRutField.cs` 59 `Recentre`, 86 `Stamp` ; appels `VehicleTireEmissions.cs` 205-246 ; `VehicleTireEmissions.Grass.cs` | 512 texels, 0,08 m par texel, tuile 64, bords 0,04 et 0,05 |
| Gerbes | `Gameplay/SprayView.cs` 14-15, 142, 150-219 | jet 0,3 kg, proue 0,5 kg, portée 80 m, brume 100 → 150 m, 64 bouffées au plus par image |
| Capot, arrière | `Vehicle/VehicleView.cs` 300-334 | hauteur 2,75 × rayon de roue ; capot : −(décalage de l'essieu avant) + 0,12 × empattement, −0,10 m ; arrière : +0,05 m, −0,15 m |
| Rejeu (Unreal) | `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingReplayCameras.cpp` 27-146, 176-205 ; `.h` 24-30 | alternance TV 8 s, poursuite 6 s, embarquée 6 s ; poursuite : 6 m derrière, 1,8 m de haut, visée 2 m devant, cap lissé 0,3 s, champ 60° ; TV : un poste tous les 250 m, 18 m côté extérieur, 5 m de haut, voiture à 15 % de la hauteur d'image |

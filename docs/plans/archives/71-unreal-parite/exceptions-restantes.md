# Exceptions restantes (décision de l'utilisateur)

Campagne 68-77, après la résorption des exceptions de `FrontiereClientScenarios.cs`.

- `ReadElsewhere` : vide. Les 4 entrées de tête (`Version`, `AttemptId`, `Tick`, `SimulatedSeconds`), `Camera.Free*` et `Replay.Active` étaient déjà lus par Godot (entrées périmées retirées) ; les autres sont lues par le panneau « relevé de la vue » du HUD de télémétrie de Godot (`FfbTelemetryHud.PresentReadout`) et par la commande Unreal `rg.ViewReadout` ; `Effects.Styles.Drag`, `Speed`, `Spread` sont retirés de la vue (toujours 0, aucun lecteur ni scénario).
- `ZeroAllowed` : 50 entrées, toutes de la même nature : l'hôte publie le champ, mais la session factice de 10 s du scénario « champs consommés » ne provoque pas l'état. Aucune ne relève du contrat ; une seule résolution possible : un scénario qui provoque l'état (ou allonger la session). Non fait ici : la règle de la tâche interdit de lancer la moindre exécution pour le vérifier, et toute modification du script du client factice sans exécution est un pari sur le verdict.
- Vigilance : les champs ajoutés (`OpponentExtras[i].ZoneWeight01`, `BrokenWheelMask`, `SplitterDetached`, `WingDetached`, `Scatter.MarbleCount`, `DebrisCount`) peuvent aussi rester à 0 dans cette session (adversaire sans choc, gomme sans billes en 10 s) : si `VerifyFields` les signale « jamais écrits » à la première exécution, c'est le même cas et la même décision.

| Entrée (`ZeroAllowed`) | Raison | Ce qui la lèverait |
|---|---|---|
| `Surface.DiscGlow.*` (4), `Tyres.Emissions.RubberSmokeKg`, `Effects.Spawns.Smoke`, `Steam`, `Dust`, `WeatherFx.HeatHaze01` | disques sous 450 °C, glissement sec, surface très chaude, roues hors bitume, ciel sans chaleur : états physiques non provoqués | roulage long à sec ou sortie de piste scriptée |
| `Surface.WaterFilm.AccelXMps2`, `Wipers.LiftRad`, `Dynamics.BackfireActive`, `Tyres.AeroCount`, `Tyres.AeroOpenings`, `DashScreen.Wheels.FlatSpot` | signal absent de la session (lacet, ressort, régime, aéro, blocage de roue) ; aucune voiture du dépôt n'a d'aérodynamique active | voiture ou script qui provoque le signal |
| `Hud.Replay*` (4), `Camera.ReplayShot`, `Replay.*` (9) | la session n'est pas un rejeu | session de rejeu |
| `DashScreen.DeltaSeconds`, `DeltaPresent`, `Stage.DeltaSeconds`, `BestSeconds`, `CheckpointsPassed` | demandent un tour ou le premier contrôle (plus de 10 s) | session plus longue ou piste courte |
| `Damage.EngineDamage01`, `RackOffsetRad`, `WingDetached`, `EngineSeized` | choc du script insuffisant | choc violent scripté |
| `Health.Faulted`, `FaultTick`, `GearDiagnostic` | défaut, pause, rapport refusé non provoqués (couverts par des scénarios dédiés) | idem |
| `Camera.SeatForwardMeters`, `SeatUpMeters`, `LookingBack`, `Inputs.*` (5), `SprayPuffs.Car`, `WindscreenSprayKgPerM2PerS` | réglage de siège, regard arrière, périphériques court-circuités par le pilote scripté, gerbe nulle au sec | réglages du profil, périphérique simulé, pluie forte |

À noter : `contrat d'hôte : aucune exception sans plan` (`ContratHoteScenarios.VerifyNoException`) exige qu'une raison commence par `[plan NN-nom]` ; aucune entrée restante ne le fait, le scénario reste donc en échec tant que ces 50 entrées existent. Décision attendue : traiter les 50 par un scénario de provocation, ou accepter une raison étiquetée par un plan existant (ce que cette tâche s'interdit : ce serait remplir l'exception).

Mise à jour : `PauseState` et `ResumeCountdown` sont provoqués par la session factice (Échap aux images 100 et 120 par `NotifyKeyPress`, session portée à 820 images, reset à 700) : entrées retirées, non vérifié par exécution. Les 50 autres exigent des états (rejeu, périphériques simulés non branchés au script, choc violent, défaut, aérodynamique active, réglages de siège) dont la provocation n'a pas pu être écrite sans exécution pour la vérifier ; aucun champ n'est du code mort (tous lus par Godot), donc aucun retrait de la vue.

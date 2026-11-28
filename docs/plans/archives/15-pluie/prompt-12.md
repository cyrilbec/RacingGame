# Prompt 12 — Feu de pluie et affichage

Modèle : Haiku, thinking low

Contrats à lire : [contrat-meteo.md](contrat-meteo.md), [contrat-eau.md](contrat-eau.md).

**But.** Allumer le feu de pluie arrière ; afficher la météo, l'état de la piste et les pneus.

**Fichiers.** `src/RacingGame.Controls/ControlCatalog.cs` et `DrivingCommandMapper.cs` (action `RainLightToggle`), `src/RacingGame.Physics/Dashboard/DashboardSignals.cs` (signal `rainLight`), `vehicle.schema.json` (`visual.rainLight` : `node`, `mode` `steady`|`blink`, `frequencyHz`), vue du véhicule, HUD (grep `HUD`). Scénarios ajoutés à `CommandMappingScenarios.cs` et `DashboardScenarios.cs`.

**Travail.**
1. Action au clavier et au volant, sans liaison par défaut au volant ; message « Feu de pluie allumé/éteint ». État dans la commande de conduite, enregistré dans le rejeu comme les autres bascules.
2. Nœud facultatif `visual.rainLight.node` : émission allumée ou clignotante ; nœud absent → rien, sans erreur.
3. HUD : intensité et tendance (↗, →, ↘ sur 2 min de temps météo), état sous la voiture (Sec `w` < 0,1 ; Humide < 0,6 ; Mouillé `h` < 1 mm ; Détrempé au-delà), composé monté.

**Scénarios.** Bascule de l'action et message ; signal `rainLight` disponible et suivant l'état ; seuils de l'état de piste.

**Vérification Godot.** Étendre `tools/verify_dashboard_display.gd` ou le script HUD existant : signal visible, nœud absent toléré.

**Sortie.** scénarios ciblés verts (`RG_ONLY`) puis le script ciblé. Doc : `src/RacingGame.Client/controls.md`, `src/RacingGame.Client/vehicles/README.md` (`visual.rainLight`).

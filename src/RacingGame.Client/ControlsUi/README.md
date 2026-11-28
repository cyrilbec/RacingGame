# Écran Options → Commandes

`ControlsScreen` construit le même écran pour le menu de sélection et la spéciale. Les onglets couvrent les affectations, l’inventaire des périphériques, le retour de force et un aperçu à l’arrêt. L’écran travaille sur une copie du profil et passe par `ControlsHost` pour ouvrir et fermer la session d’édition, appliquer le profil et lancer un essai FFB.

- `ControlsScreen.Bindings.cs` présente le catalogue et avance dans l’assistant selon le mode de transmission et les rapports du véhicule sélectionné.
- `ControlsScreen.Capture.cs` pilote les étapes de repos, de reconnaissance et de mesure. Les jauges brutes affichent les valeurs remontées par le backend. La détection d’activité, la validation et la normalisation sont assurées par `RacingGame.Controls`.
- `ControlsScreen.Devices.cs` affiche l’inventaire et propose de confirmer par un mouvement le périphérique de remplacement. L’association modifie le brouillon et peut être suivie d’une recalibration de chaque axe.
- `ControlsScreen.Feedback.cs` édite la cible, le gain et les paramètres techniques du FFB. `ControlsHost` et le runtime FFB pilotent le matériel et bornent l’essai.
- `ControlsScreen.Preview.cs` présente les entrées normalisées et la position de la boîte en H. Pendant une spéciale, le rapport engagé provient de la dernière publication de simulation.
- `ControlsScreen.Widgets.cs` regroupe les fabriques de contrôles communes aux onglets (colonnes, lignes, textes, boutons, styles).

Le scénario [verify_controls_ui.gd](../../../tools/verify_controls_ui.gd) ouvre le menu réel en mode headless et utilise des événements clavier Godot. Il vérifie l’annulation du brouillon et de la capture, l’affectation, l’aperçu séquentiel, l’application et l’accès depuis une spéciale. Les deux phases `write` et `read` utilisent le même dossier de données isolé sous `artifacts/controls-ui-test/`. La seconde relance le jeu et vérifie le profil sauvegardé.

Le scénario [verify_controls_simulator.gd](../../../tools/verify_controls_simulator.gd) utilise le même écran avec une base de direction, un pédalier, des palettes, un frein à main et une boîte en H simulés. Il mesure des axes asymétriques et inversés, vérifie une valeur intermédiaire du frein à main et exerce les crans maintenus, l’essai FFB simulé et la confirmation après reconnexion en spéciale. Les deux scénarios prennent le départ à Imola avec la Porsche. Sa boîte à crabots engage le cran demandé sans embrayage ; le refus « débrayez ou accordez le régime » des boîtes synchronisées est vérifié en headless par `GearChangeScenarios.DelayedEngagement`. Sans aéro active, la Porsche doit laisser masqué le témoin `ActiveAero` du HUD.

Pour lancer le scénario multi-appareils, compilez le client en Debug et importez le projet dans Godot .NET. Utilisez un dossier de données dédié à l’essai.

```powershell
$godot = 'C:/chemin/vers/Godot_v4.7.2-stable_mono_win64_console.exe'
$project = (Resolve-Path src/RacingGame.Client).Path
$script = (Resolve-Path tools/verify_controls_simulator.gd).Path
$scratch = New-Item -ItemType Directory -Force -Path ("artifacts/controls-simulator-test/" + [guid]::NewGuid())
$oldAppData = $env:APPDATA
$oldLocalData = $env:LOCALAPPDATA
try {
    $env:APPDATA = $scratch.FullName
    $env:LOCALAPPDATA = Join-Path $env:APPDATA 'Local'
    New-Item -ItemType Directory -Force -Path $env:LOCALAPPDATA | Out-Null
    $userdata = Join-Path $env:APPDATA 'Godot/app_userdata/RacingGame'
    & $godot --headless --max-fps 60 --path $project --script $script -- --controls-simulator $userdata
    if ($LASTEXITCODE -ne 0) { throw 'Échec du scénario de commandes simulées' }
}
finally {
    $env:APPDATA = $oldAppData
    $env:LOCALAPPDATA = $oldLocalData
}
```

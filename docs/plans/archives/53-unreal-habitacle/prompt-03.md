# Prompt 03 — Écrans de bord

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-habitacle.md](contrat-habitacle.md) (« Écrans »).

- Objectif et périmètre : `URacingDashboard`, portage de la mise en page GT3 et du chrono de spéciale, diagnostic `-rgdashdebug=1`. Les autres mises en page (AMG, générique) seulement si le temps le permet, sinon notées dans les Acquis. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/DashboardScreen.cs`, `Gt3DashboardScreen.cs`, `LapTimerDashboardScreen.cs`, `VehicleView.Dashboard.cs` (références), `RacingCarPawn.cpp`, `rg_frame_view.h` (`rg_dashboard_view` l.~144-151).
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p03 -Views car -State sec` (diagnostic puis normal).
- Critère de sortie : damier aligné et non transposé à tort sur `cockpit` ; en mode normal, régime, rapport et vitesse lisibles.

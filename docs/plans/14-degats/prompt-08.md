# Prompt 08 — Rendu, audio, tableau de bord, réglage

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-etat.md](contrat-etat.md), [contrat-modele-3d.md](contrat-modele-3d.md).

- **Objectif** : le joueur voit, entend et lit les dégâts, et choisit le mode.
- **Fichiers de départ** : `Client/Vehicle/IVehicleVisualExtension.cs`, `Client/Vehicle/VehicleView.cs` (`_extensions`, `_Ready` ~l.170), `Session/PhysicsSession.cs` (événement `Impact` ~l.223 : seuil 22 N·s, force = impulsion / 120), `Physics/Dashboard/DashboardSignals.cs`, `Controls/VehicleSettings.cs` (`VehicleUserSettings`), `Client/ControlsUi/ControlsScreen.cs`.
- **Rendu**
  - `IVehicleVisualExtension` `VehicleDamageVisualizer` (fabrique `null` si le modèle n'a ni forme `dmg_*` ni pièce `dmg_*`), enregistrée dans `VehicleView._Ready`.
  - Poids des formes = `CrushMeters / maxCrushMeters`, masquage des pièces détachées ; `Reset` remet à zéro.
  - Aucune règle de simulation dans le client : il lit `VehiclePresentation.Damage`.
- **Audio**
  - La force de l'événement `Impact` (`PhysicsSession`) vient de l'énergie de l'événement (`LastEventEnergyJ`, normalisée et documentée) quand `Damage` est publié ; sinon le seuil actuel est conservé.
  - Pas de nouveau son FMOD sans banque fournie : le signaler.
- **Tableau de bord** : signal `damageWarning` (pièce détachée, roue cassée, fuite, `EngineDamage01 > 0,2`) dans `DashboardSignals`. Branchement sur une LED Porsche seulement si un nœud libre existe ; sinon le signaler.
- **Réglage**
  - `VehicleUserSettings.DamageMode` (défaut `Full`) → `SimulationSetup.Damage` au lancement.
  - Choix dans le menu existant des réglages du véhicule. Le rejeu impose le mode de son en-tête.
- **Scénarios d'itération** : `RG_ONLY=Dégâts|audio|tableau de bord`.
- **Scénarios** : headless pour `damageWarning`, la force audio et le réglage lu et écrit ; Godot pour l'extension, si le scénario client existe.
- **Doc** : sections « Rendu, audio, réglage » de `docs/degats.md` ; `docs/ARCHITECTURE.md`, chemins de présentation (une ligne « Dégâts »).
- **Essais en jeu à lister** : choc frontal, coin, tonneau, rejeu d'un choc.

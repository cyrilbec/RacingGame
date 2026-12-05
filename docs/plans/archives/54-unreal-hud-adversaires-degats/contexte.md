# Chantier « unreal-hud-adversaires-degats » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Suite du plan 46 (« Suite », point 6), écrit le 2026-12-04 avec les plans 49 à 55, sans nouveau cadrage (rendu d'abord, texte seul).

## Fiche de cadrage

- **Symptôme** : le HUD Unreal n'affiche que la vitesse et des messages (`RacingHud.cpp` l.43-45) ; les adversaires d'une session ne sont pas affichés ; la carrosserie ne se déforme pas au choc et les pièces détachées restent en place.
- **Réussi si** : HUD au niveau de Godot (vitesse, régime, rapport, carburant, météo, chrono et progression, températures et usure des pneus) ; session avec adversaires : voitures visibles, roues qui tournent et braquent ; choc à Imola : déformation par zone, aileron ou lame détachés cachés. Essais en jeu : course contre adversaires, choc contre un mur.
- **Priorité** : rendu d'abord.
- **Hors périmètre** : télémétrie FFB à l'écran (`FfbTelemetryHud.cs`), débris physiques des pièces détachées, gerbes des adversaires (plan 51 les traite déjà par `spray_cars`).

## Faits établis (2026-12-04)

- HUD Godot : `Gameplay/MinimalHud.cs` (vitesse, régime, rapport, statut, carburant, météo, ligne de spéciale, pneus en température et usure, volant), `MinimalHud.Fault.cs`.
- Adversaires : `rg_session_info.opponent_count` et `opponents` (`rg_vehicle_info`) ; `rg_frame_view.opponents.items[31]` (`body`, quatre roues : rotation, braquage, suspension) ; Godot `OpponentVehicleView.cs`, créés dans `RacingGameRoot.cs` l.113-116, présentés l.417-425.
- Dégâts : `rg_damage_view` (`crush_meters[10]`, `zone_weight01[10]`, `splitter_detached`, `wing_detached`, etc.) ; noms des zones : API version 4 (`damage_zone_names`, plan 50) ; Godot `Vehicle/VehicleDamageVisualizer.cs` (blend shapes `dmg_<zone>` pondérées par `zone_weight01`, pièces `dmg_splitter`, `dmg_wing` cachées, l.37-38).
- Unreal : voiture importée en maillages statiques, un par nœud (README du client). Les blend shapes du glTF ne survivent pas en maillage statique.

## Options pour les dégâts

| Option | Verdict |
|---|---|
| **Nœuds porteurs de blend shapes importés en maillages squelettiques (cibles de morphing), le reste inchangé** | Retenue : parité exacte avec Godot, cibles pondérées à l'exécution |
| Déformation par WPO à partir des zones | Écartée : forme inventée, pas celle des blend shapes du modèle |
| Tout importer en squelettique | Écartée : coût et risque sur l'import actuel, qui marche |

## Pré-mortem

- Interchange n'importe pas les cibles de morphing d'un nœud isolé → prompt 04 en expérience, repli : import du glTF entier en squelettique pour ces seuls nœuds, ou `Bloqué`.
- Pivot ou repère du nœud squelettique différent → contrôle de l'alignement par le test d'alignement existant (`RacingGame` alignement, plan 46).
- Adversaires sans modèle importé → `import-content.ps1 -Vehicle` par identifiant d'adversaire, message de statut s'il manque.

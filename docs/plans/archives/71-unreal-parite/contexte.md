# Chantier « unreal-parite » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026), solution D retenue. Lot « parité Unreal », après les plans 69 (description de scène, API 15) et 70 (Unreal sur les vues de l'hôte).

## Fiche de cadrage

- Symptôme : 11 fonctions de Godot sont absentes d'Unreal et 7 n'y sont que partielles (matrice de l'étude). Absentes : télémétrie FFB et son graphe, vue des suspensions, libellés du rejeu, écrans `amg` et `generic`, porte-clés, déformation des pneus, ornières et bas-côtés, herbe écrasée, bord de piste et débris, rubans ; surface et dégâts des adversaires (absents des deux clients). Partielles : mouvement de tête, réglage « mouvements de vue » (fixé à 100 %), réglages des rétroviseurs, abri de pluie sous les passages couverts, herbe (constantes, réglées au plan 69).
- Réussi si : chaque ligne de la matrice passe à « fait » sous Unreal, ou est classée « sans objet » avec sa raison ; les scénarios du prompt 01 passent ; en jeu sous Unreal (Porsche 992 Cup et Mercedes-AMG GT3, Imola et Sebring, sec et pluie), chaque fonction est visible comme sous Godot.
- Priorité : parité visible, puis coût GPU (un interrupteur par effet coûteux, actif par défaut), puis la durée.
- Hors périmètre : `FarHeightBaker` (pré-calcul propre à Godot, sans objet sous Unreal : Nanite et géométrie complète), FMOD Studio (question de périmètre sans réponse), rendu hors ligne sous Godot.

## Faits établis (inventaire E5 du 6 décembre 2026)

- Déjà exposés en C : `rg_ffb_view`, `rg_suspension_hub_view`, `rg_dashboard_values29`, `rg_tire_shapes4`, `rg_body_motion_view`, `rg_replay_view`, textures de route (`rg_host_copy_road_texture`, canaux billes et débris).
- Non exposés : échantillons de télémétrie FFB (`HostBuffers.FfbTelemetry`), réglage `ViewMotionPercent` (`HostSettings` ~72, ~295), réglages utilisateur des rétroviseurs, torse et tête du pilote (calculés dans `VehicleDriverMotion.cs` 45-47), surface et dégâts des adversaires (`OpponentPublisher` ne publie que caisse et roues).
- Côté hôte : `KeychainPendulumDynamics` (Host/Presentation ~87) et `DriverBodyDynamics` (~35) existent ; le porte-clés de Godot n'en garde que la pose et l'écrasement.
- Shaders Godot à porter : `Vehicle/TireDeformation.gdshader`, `Track/SoilGround.gdshader`, `Track/GrassGround.gdshader`, `Track/Verge.gdshaderinc`, `Track/RoadRibbons.gdshader`.

## Décisions

- Versions : `FrameView` 12, `RG_API_VERSION` 16 (14 : plan 68, 15 : plan 69).
- Toute nouvelle donnée est calculée par l'hôte et lue par les deux clients ; Godot perd son calcul local (torse et tête, abri de pluie) dans le même prompt.
- Dégâts des adversaires : publiés seulement si la session en calcule déjà (prompt 01 le constate) ; sinon la ligne passe « sans objet » avec la raison, et un chantier physique séparé est proposé.
- Complément de contrat natif (prompts 11 à 13, ajouté le 6 décembre 2026) : le prompt 05 était `Bloqué (contrat)` (aucun export `rg_host_set_tire_geometry`, donc `tyres.shapes[i].enabled` à 0 sous Unreal ; rayon de jante et `LengthMeters` du porte-clés non publiés ; peluche non importée) et le prompt 03 avait relevé `rg_ffb_sample` sans horodatage, tentative, saturation, statut, pas sautés ni couple mesuré. Un seul complément additif : API 17, FrameView 13 (v17 prise par ce plan, plan 76 en v18). Découpe : hôte et API C (Sonnet), liaison Unreal et HUD FFB (Sonnet), import de la peluche (Haiku).
- Effets coûteux ajoutés à Unreal (déformation des pneus, ornières et herbe écrasée, débris, bord de piste) : interrupteur `HostRenderEffect` du même nom que sous Godot quand il existe, sinon nouvel interrupteur, actif par défaut.

## Points ouverts

- Question de périmètre du 6 décembre 2026 sans réponse : FMOD Studio sous Unreal, shaders communs, rendu hors ligne sous Godot.

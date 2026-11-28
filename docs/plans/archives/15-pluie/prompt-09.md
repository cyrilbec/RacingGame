# Prompt 09 — Rendu de la pluie et du pare-brise

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pare-brise.md](contrat-pare-brise.md), [contrat-meteo.md](contrat-meteo.md).

**But.** Voir tomber la pluie et l'eau sur le pare-brise, effacée par les balais en vue intérieure.

**Fichiers.** Nouveaux : `src/RacingGame.Client/Gameplay/RainParticles.cs` (ou dossier voisin selon l'existant), `Vehicle/WindscreenRain.cs`, `WindscreenRain.gdshader`, `tools/verify_rain_render.gd` (inscrit dans `tools/verify.ps1`). Modifiés : `Vehicle/VehicleWiper.cs` (angles des balais transmis à `WindscreenWater`), `VehicleView.Cockpit.cs`.

**Travail.**
1. Pluie : particules GPU en traînées dans une boîte de 30 m autour de la caméra, nombre proportionnel à l'intensité (plafond réglable, 20 000 par défaut), inclinées par la vitesse relative de l'air dans le repère caméra. Aucune goutte visible dans l'habitacle (collision ou rejet dans le volume de la caisse).
2. Pare-brise : `WindscreenWater` avancé à l'heure de présentation ; shader sur le maillage de la vitre (nœud trouvé comme les marqueurs d'essuie-glace) : gouttes procédurales réfractant l'écran, couverture lue par secteur de balai (tableau d'uniformes) et hors zone, écoulement selon `FlowDirectionGlass`, film léger après un passage.
3. Vue extérieure : pas de gouttes sur l'objectif dans ce prompt.
4. Gerbes : celles du plan 13 suffisent ; vérifier qu'elles apparaissent avec l'eau de la piste et le signaler sinon.

**Vérification.** `verify_rain_render.gd` : vue intérieure sous I 60, balais arrêtés puis en vitesse rapide ; captures dans `artifacts/pluie/` ; couverture lue par le shader cohérente avec `WindscreenWater` (valeur d'uniforme). Signaler le coût GPU mesuré (temps d'image avec et sans pluie).

**Sortie.** Script Godot ciblé, scénarios ciblés verts (`RG_ONLY`). Doc : README client (« Pluie et pare-brise »), essais en jeu à lister (lisibilité de la piste à travers la vitre, synchronisation balai et effacement).

**Hors périmètre.** Audio.

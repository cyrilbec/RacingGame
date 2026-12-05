# Chantier « oiseaux-ambiance » — contexte

Conception du plan (rédigé le 2026-12-06). Jamais lu par un prompt.

## Fiche de cadrage

- **Symptôme** : l'environnement manque de vie.
- **Besoin** : des oiseaux crédibles (peur des voitures, se posent, repartent) à coût faible.
- **Réussi si** : scénarios `oiseaux :` verts ; 0 allocation ; hôte sous 0,2 ms CPU moyen par image (banc) ; option « Aucun » à coût nul ; essai en jeu sur Sebring : à chaque tour, des groupes visibles au bord de piste s'envolent devant la voiture puis reviennent, rapaces au loin.
- **Réponses de l'utilisateur** : solution B ; Sebring d'abord, généralisation après son essai ; Godot et Unreal ; modèles Blender par script ; densité « vivant mais crédible » (15 à 20 groupes, 200 à 300 oiseaux) ; performance d'abord ; réaction aux IA ; réglage au launcher ; même scène au rejeu ; **oiseaux totalement désactivables** ; plan parallélisé au maximum.
- **Hors périmètre** : son (aucune banque FMOD générable par script), choc oiseau/voiture, autre faune, public, déplacement d'autres traitements vers un thread.

## Faits établis

- Frontière : donnée par image dans `FrameView`, tableau variable dans `HostBuffers` ; `FrameView.CurrentVersion` = 9, `RG_API_VERSION` = 12 ; « frontière : champs consommés » échoue sur un champ non écrit ou non lu.
- Vent absent de l'hôte ; le plan 63 (non fusionné) le publie et incrémente aussi les versions.
- Sebring : `terrain.bin`, `route.json` (repère physique), `vegetation.json` (repère Godot), `trackside.json`, `obstacles.json`.
- Banques FMOD : FMOD Studio à la main seulement.
- Aucune instrumentation globale du temps du thread principal.

## Options

- A, décor en shader : coût nul, ni peur ni pose. Écartée.
- **B, groupes à états, trajectoires analytiques : retenue.**
- C, nuée individuelle (boids, C. Reynolds, SIGGRAPH 1987) : coûteuse, réglage long, thread dédié probable. Écartée.

## Choix de conception

- La session ne fait que prélever les voitures à 20 Hz de temps simulé (file SPSC) : mêmes entrées au rejeu, donc même scène, sans logique d'oiseaux dans le thread de simulation.
- Comportement sur le thread principal dans l'hôte (T1) ; pas de thread dédié : 20 groupes × 32 voitures par pas. La logique ne dépend que d'entrées en valeur, donc déplaçable.
- Pose = fonction pure (état du groupe, indice, temps) : pas d'intégration ni d'interpolation.
- Ailes et tête déformées d'après la géométrie (`rig.json`), sans attribut de sommet : rien à perdre à l'import Unreal.
- Détection par temps avant passage (analyse au plus proche approchement), plus un rayon proche.
- Pluie et densité fixées au début de l'essai : aucune apparition en cours de route.
- Même scène au rejeu à réglage d'oiseaux et circuit identiques.

## Pré-mortem

| « Décevant parce que… » | Parade |
|---|---|
| envol trop tôt ou trop tard pour être vu | scénario : envol entre 65 et 85 m à 55 m/s ; retouches au prompt 13 |
| on ne croise pas d'oiseaux | recette : groupes à 8–30 m de l'axe, côtés visibles ; liste par station au prompt 05 |
| oiseaux invisibles à 200 km/h | tailles réelles, espèces blanches (ibis, aigrette) à Sebring |
| peloton d'IA : oiseaux toujours en l'air | accoutumance, retour 25–45 s |
| synchronisme visible | délai, phase et trajectoire propres à chaque oiseau |
| flottants ou enterrés | contrôle de l'outil : écart au contact < 2 cm |
| le jeu rame | « Aucun » à coût nul, LOD, aucune ombre au-delà de 40 m, mesures au prompt 11 |
| axes faux sous Unreal | contrôle d'axes à l'import, prompt 08 |
| conflit avec le plan 63 | versions incrémentées depuis la valeur trouvée ; vent branché au prompt 19 |

## Suite possible

Son, choc oiseau/voiture, thread « ambiance » (seulement si les mesures du prompt 11 le justifient).

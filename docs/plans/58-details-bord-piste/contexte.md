# Chantier « details-bord-piste » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-05)

- Symptôme : vibreurs et objets de bord de piste peu détaillés (Sebring d'abord) : vibreurs en rampes lisses aux dents peintes, objets en maillages fusionnés, sans relief ni niveaux de détail.
- Réussi si : sur le lot, (a) une roue sur les dents à 80 km/h voit sa charge osciller à v/λ (74 Hz), visible aussi dans le moment de pivot du volant ; (b) surcoût GPU ≤ +1 ms sur les vues du lot en préréglage Haut ; (c) essai en jeu (Porsche 992 GT3 R, Sebring, lot) : vibration nette au volant et au son quand on mord le vibreur, voiture stable ; objets nettement plus détaillés que ceux du mod.
- Priorité : ressenti « franc mais roulable » ; GPU +1 ms au plus ; autonomie complète, un seul essai en jeu à la fin.
- Hors périmètre : affichage Unreal des objets, herbe et matériaux de sol (plan 52), autres virages et circuits, cailloux et boulettes de gomme, mobilier (panneaux de freinage, plots, postes de commissaires, lampadaires). Généralisation : plan suivant, après l'essai.
- Virage : au choix de Claude. Lot : stations 980 à 1 220 m.

## Faits établis (2026-12-05, mesures sur content/stages/sebring)

- GLB : 5,77 M triangles, 814 maillages tous distincts. Piles de pneus 1,57 M (27 %). Glissières 87 k, béton 145 k, poteaux de grillage 116 k.
- Vibreurs : environ 1 800 m², environ 20 k triangles, arêtes 0,5 à 0,75 m. Matériau `SEBRING_KERBS_1` (texture KERBSB&W). Bande à dents peintes (v mod 1 entre 0,12 et 0,26) : environ 173 m² ; pas peint environ 8 cm (0,0173 u × 4,48 m/u).
- Stations 1000 à 1200 : 159 m² de vibreurs dont 51 m² à dents, environ 93 k triangles de pneus, 6,5 k de glissière, 7 k de grillage.
- Physique 1000 Hz, retour de force 360 Hz. `TrySampleTireContact` : 5 points, hauteur maximale. Empreinte GT3 R : demi-longueur 0,10 m, demi-largeur 0,12 m ; pneu 275 000 N/m et 1 300 Ns/m, masse non suspendue 37 kg.
- Vibreurs : rugosité codée à 0,5 (`FlatBvhTrackQuery.Roughness`), sinus monde de longueur d'onde environ 0,71 m sur la charge.
- `terrain.bin` : trois flottants réservés par sommet, écrits à zéro.
- Un seul GLB visuel par circuit. `materials_look.json` `hiddenNodes` masque des nœuds entiers ; les nœuds de Sebring sont génériques (« SEBRING ») : inutilisable pour un lot.
- `capture-track-render.ps1 -Stage sebring -State sec` : code 1, aucune image, aucune ligne d'erreur, deux fois sur deux. Cause inconnue.
- Unreal ne lit que le GLB `visual` ; il passe par l'hôte pour la physique.

## Options pour la physique

- A. Dents en triangles dans `terrain.bin` : écartée. Cinq points et un maximum : repliement, fréquence fausse.
- B. Profil analytique moyenné sur l'empreinte : retenue (décision utilisateur « B »).
- C. Enveloppement par cames (Schmeitz, thèse TU Delft 2004 ; SWIFT, Pacejka, Tyre and Vehicle Dynamics ch. 10) : écartée pour ce plan (tout le comportement du circuit change), reste possible.

## Décisions

- Pas des dents 0,30 m (recommandation retenue avec « B ») : à 8 cm, la moyenne sur 20 cm d'empreinte ne laisse qu'environ 12 % de l'amplitude et la fréquence dépasse le FFB. Hauteur de départ 8 mm. Les deux sont des hypothèses réglables dans la configuration du lot : les cotes des vrais vibreurs de Sebring sont inconnues.
- Les dents vivent dans un fichier `kerbs.json` du circuit, lu par la physique et par le générateur visuel, plutôt que dans les flottants réservés de `terrain.bin` : pas d'ambiguïté sur les sommets soudés, fichier lisible, indépendant du format de contact.
- Profil en cosinus surélevé : sa moyenne sur le rectangle de l'empreinte est exacte et sans allocation.
- Visuel : le GLB de base est modifié (triangles remplacés retirés, nouveaux vibreurs ajoutés avec les mêmes matériaux) avant la cuisson UV de route. Les shaders de route et de gomme s'appliquent sans changer le client, et Unreal aura les vibreurs à son prochain import. La peinture à dents est abandonnée : UV renvoyés sur une bande unie de la même texture.
- Objets : bibliothèque `content/trackside/` générée par Blender 5.3 sans interface, instances décrites par `trackside.json` (repère Godot, comme `vegetation.json`).
- Pas de suite headless complète ni de verify-quick, même au dernier prompt (consigne utilisateur du 2026-12-05).
- Coordination : le plan 52 touche les shaders de sol et `materials*.json` ; le plan 57 ajoute des vues à `capture_track_views.json` (fusion à surveiller).

## Pré-mortem

- Dents non senties : scénarios charge et moment de pivot (prompt 03), hauteur réglable.
- Visuel et physique décalés : un seul profil, valeurs de référence communes (02, 05) ; écart des maillages visuel et contact mesuré (04).
- Plus de 1 ms GPU : mesure par vue du lot avant (01) et après (10).
- Objets moins beaux que le mod : planches avant/après jugées sur images (10).
- Réimport qui perd le travail : étape de recette (09).
- Structure des maillages d'origine différente de l'hypothèse : inventaire avant placement (07), blocage explicite.

## Après le merge

- Le magasin de ressources garde le GLB d'origine : dans le dépôt principal, `./tools/content/build-trackside.ps1 -Stage sebring -Store` (un worktree ne peut pas remplacer un GLB rangé).

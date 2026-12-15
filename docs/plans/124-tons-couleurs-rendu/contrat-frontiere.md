# Contrat — réparation des trois contrôles de frontière

Lu par le prompt 01. État de départ : les trois contrôles échouent sur `main` depuis le 2026-12-13.

## 1. « frontière : formules en double »

Cause : les littéraux `1.93`, `0.362` et `0.932` de l'onde du drapeau sont écrits dans `TracksideFlag.cs` (Godot) et dans la fonction `build_flag` de `rg_effects_materials.py` (Unreal).

- Publier deux constantes dans `PresentationConstants`, à côté des `FlagWave…` : `FlagWaveGustSpeed = 1.93` (rad/s, pulsation de la seconde rafale) et `FlagWaveLiftPhaseRad = 1.2` (rad, déphasage du relèvement), avec leurs miroirs `RG_FLAG_WAVE_GUST_SPEED` et `RG_FLAG_WAVE_LIFT_PHASE_RAD`. Suivre de bout en bout une constante existante (`FlagWaveCalmShare`, par grep) : mêmes fichiers, même forme.
- Dans les deux clients, lire ces constantes : `1.93` devient la première ; `0.362 * s1 + 0.932 * c1` devient `cos(φ) * s1 + sin(φ) * c1`, `φ` étant la seconde. Retirer les commentaires qui citent les littéraux.
- `cos(1,2) = 0,36236` et `sin(1,2) = 0,93204` remplacent 0,362 et 0,932 : écart sans effet visible, à ne pas compenser.
- Aucune ligne ajoutée à `doublons-formules.txt`.

## 2. « client Unreal sans règle »

- `RacingTracksideMotion.cpp` lit `Imported/Stages/<id>/trackside_visuals.json`, manifeste écrit par l'import d'Unreal, sans figurer dans `JsonReaders`. Vérifier par lecture qu'il ne lit rien d'autre et que ce manifeste ne porte ni règle ni donnée de jeu ; l'ajouter alors à `JsonReaders` avec la raison « manifeste trackside_visuals.json écrit par l'import d'Unreal (rangs d'instances importées), aucune donnée de jeu ». S'il lit autre chose : `Bloqué (échec : …)`.
- `rg_trackside_visuals.py` : un commentaire nomme `trackside.json` et `dressing.json`, fichiers de contenu interdits aux scripts du client. Le reformuler sans citer ces noms.

## 3. « constantes de présentation »

- Le contrôle attend 31 constantes et en trouve 38 : décompte non mis à jour. Après la réparation 1, porter le nombre attendu de `FrontiereConstantesScenarios.Verify` au nombre réel (40 si rien d'autre n'a changé).
- Le contrôle exige ensuite que chaque constante soit lue par les deux clients. Une constante qu'un client ne lit pas se corrige en la faisant lire par ce client, jamais par une dérogation. Plus de trois constantes dans ce cas : `Bloqué (échec : liste)`.

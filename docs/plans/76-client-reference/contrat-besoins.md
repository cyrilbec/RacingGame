# Contrat — besoins d'un moteur (`besoins.json`)

Lu par les prompts 01, 03, 04, 05 et 06. Un prompt peut ajouter des besoins ou des sources, pas renommer ni retirer.

## Fichier `tools/reference_client/besoins.json`

```json
{ "version": 1,
  "besoins": [ { "id": "vehicule.caisse", "famille": "vehicule", "fonction": "poser la caisse",
      "source": "frame", "lectures": ["body.position", "body.rotation"],
      "controle": "fini", "partie": "sec", "plan": null, "manque": null } ],
  "ignores": [ { "chemin": "ffb.*", "raison": "[materiel] retour de force : hors périmètre" } ] }
```

- `id` : `famille.nom`, unique. `fonction` : une phrase, ce que fait le moteur avec la donnée.
- `source` : `frame` (champ de `rg_frame_view`, chemin pointé, tableaux par `[i]` ou `[*]`), `session_info`, `vehicle_visual` (`rg_vehicle_visual_info` du joueur ou `adversaire[i]`), `road_overlay`, `road_texture`, `skid_points`, `windscreen_water`, `road_frame`, `describe_stage` et `describe_vehicle` (chemin dans le JSON), `event` (type `RG_EVENT_*` reçu), `export` (l'appel réussit, code ≥ 0).
- `lectures` : chemins lus dans la source. Aucun chemin n'est un calcul : le client lit, il ne combine pas.
- `controle` : `fini` (aucun NaN ni infini), `non_nul` (différent de zéro au moins une image de la partie), `variable` (change au moins une fois), `borne:a:b`, `present` (pointeur non nul ou compte > 0), `texte` (non vide), `appel`. Verdict qualitatif, jamais une valeur exacte.
- `partie` : `sec` (Imola, véhicule `porsche_992_gt3_cup`, accélérateur tenu, 10 s simulées), `pluie` (même spéciale, conditions de pluie, trois adversaires, 10 s), `rejeu` (`offline_step` = 1, `replay_cameras` = 1, rejeu de la partie sèche).
- `plan` : `74` ou `75` si le besoin est couvert par un de ces plans, absent du verdict de comblement tant qu'il n'est pas intégré ; sinon `null`.
- `manque` : texte si l'inventaire sait qu'aucune donnée de l'API ne couvre le besoin (aucune lecture possible) ; sinon `null`.
- `ignores` : chemins (feuilles de vue, champs de session, exports) que le moteur de référence n'utilise pas, avec une raison préfixée `[materiel]` (entrées et FFB), `[audio]` (FMOD), `[diag]` (diagnostic) ou `[modele]` (donnée lue sur le modèle propre au moteur : ancrages, géométrie des balais, pare-brise).

## État d'un besoin dans le rapport

`ok` (toutes les lectures valables selon `controle`) ; `absent` (lecture possible, jamais valable pendant la partie) ; `manque` (déclaré sans lecture) ; `plan` (couvert par un plan non intégré). Seuls `absent` et `manque` échouent.

## Familles et fonctions à couvrir (liste minimale)

| Famille | Un moteur doit pouvoir |
|---|---|
| `vehicule` | poser la caisse et les quatre roues (position, rotation, rayon), déformer et teinter le pneu, afficher disques et étriers chauds, orienter volant, mains et pilote, éclairer feux et habitacle, animer balais |
| `degats` | afficher les zones de dégâts du joueur et des adversaires, panneaux détachés, fumée |
| `piste` | instancier la spéciale (route, sol, bords, végétation, nœuds cachés, drapeaux) depuis la description, poser la superposition de route (maillage, gomme, eau), les traces de pneus, le repère de route |
| `sol` | connaître la surface sous chaque roue (couleur, humidité, poussière, herbe, gravier) sans classer de matériau ni lire `materials_look.json` |
| `meteo` | éclairage, brouillard, pluie, vent, humidité de la piste, état de la vitre, aspect du ciel |
| `effets` | fumée, poussière, gerbes d'eau, étincelles, particules de roue, gouttes et film sur le pare-brise |
| `hud` | vitesse, régime, rapport, chrono, secteurs, pneus et freins, voyants, messages, bandeau de pause, compte à rebours |
| `tableau` | écrans de bord (valeurs, pages, limites) et chrono de bord |
| `camera` | caméra poursuite, capot, intérieure, arrière, rétroviseurs (réglages et visée), mouvements de vue, ancrages |
| `rejeu` | position, vitesse, caméras de rejeu, pilotage du rejeu |
| `adversaires` | poser et animer 31 véhicules au plus, leurs extras, leurs dégâts, leurs gerbes |
| `session` | véhicule, spéciale, adversaires, points de passage, qualité de rendu, mode d'affichage, effets actifs |
| `commandes` | touches, focus, souris, actions, événements (`RG_EVENT_*`), arrêt, pause, panne de simulation |
| `contenu` | décrire spéciale et véhicule sans fichier (`rg_content_describe_*`), résoudre la session (`rg_session_resolve`) |

Chaque famille reçoit au moins un besoin ; une fonction du tableau sans donnée devient un besoin `manque`. Hors périmètre : audio FMOD, entrées matériel, retour de force (exemptions `[audio]` et `[materiel]`).

## Sources des besoins du prompt 01

Champs de `rg_frame_view` et `rg_vehicle_visual_info` ; lectures de Godot et d'Unreal : champs lus dans `src/clients/RacingGame.Client.Godot/**/*.cs` et `src/clients/RacingGame.Client.Unreal/Source/**` ; lectures hors vue : `FileAccess`, `File.Read`, `ReadAllText`, `ReadLookObject`, `new Regex`, `materials_look.json`, `LoadFileToString`, `FPaths`, nœuds nommés en dur. Chaque lecture hors vue sans champ équivalent est un besoin `manque`.

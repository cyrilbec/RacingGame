# Contrat — frontière

Lu par les prompts 02, 13 à 17. Fichiers : `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, `frontiere-acces.txt` (même dossier), `src/RacingGame.Client/RacingGame.Client.csproj`.

## Règle

Le client (`RacingGame.Client`) ne dépend que de `RacingGame.Host`. Ce plan l'impose pour `Physics`, `Session`, `Frontend` (strict au prompt 16) ; `Controls`, `ForceFeedback`, `Audio` (écrans de commandes, FFB, FMOD, DirectInput) restent sous cliquet jusqu'au plan 23, qui ajoute `HostControls` et `RacingGame.Host.Platform`. Il reçoit ses données par trois surfaces, toutes dans l'espace de noms `RacingGame.Host` :

| Surface | Sens | Quand | Types |
|---|---|---|---|
| Image | hôte → client | chaque image | `FrameView` (plat), `HostBuffers` (blocs variables) |
| Chargement | hôte → client | une fois, après `Start` | `SessionInfo` (DTO, aucun type du solveur) |
| Entrées | client → hôte ; événements hôte → client | à la demande | `HostCommands`, `HostEvents`, `HostSettings` (`HostControls` : plan 23) |

- Toute donnée qui change au fil de la session passe par l'image. Un calcul de présentation dont un autre moteur aurait besoin (déformation du pneu, aspect du ciel, texture de gomme, état de la piste du HUD) est fait par l'hôte et publié ; le client applique.
- Les types publics de la surface n'exposent aucun type des projets `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio` : structs plates, DTO, énumérations déclarées dans `RacingGame.Host`. Quand une énumération existe déjà dans un de ces projets, l'hôte en déclare une jumelle de mêmes noms et valeurs, comparée par un scénario.
- Aucun accès caché : `GameHost` ne publie plus `Presented`, `Specs`, `Stage`, `Weather`, `Water`, `Conditions`, `Camera`, `Replay`, `Rubber`, `Anchors` ni leurs types ; ces membres passent `internal` quand leur dernier lecteur du client disparaît. `GameHost.Controls` reste public jusqu'au plan 23.

## Interdits dans `src/RacingGame.Client`

- Tout jeton `RacingGame.Physics`, `RacingGame.Session`, `RacingGame.Frontend`, `RacingGame.Controls`, `RacingGame.ForceFeedback`, `RacingGame.Audio` (`using`, nom qualifié, commentaires compris), hors `obj/`.
- Toute `ProjectReference` à `Physics`, `Session`, `Frontend` (à partir du prompt 16) ; au plan 23, toute autre que `RacingGame.Host` et `RacingGame.Host.Platform`.

## Cliquet

`frontiere-acces.txt` : une ligne par accès toléré, `<chemin relatif à src/RacingGame.Client>|<Projet>` (par exemple `Gameplay/MinimalHud.cs|Physics`), trié, sans doublon. Il part de l'état réel (prompt 02) et ne fait que décroître :
- une violation absente de la liste fait échouer le scénario (« nouvelle adhérence ») ;
- une ligne de la liste sans violation fait échouer le scénario (« retirer la ligne ») : le prompt qui migre un fichier retire sa ligne ;
- à la fin du prompt 16, les jetons `Physics`, `Session`, `Frontend` sont refusés même listés ; le fichier ne garde que des lignes `Controls`, `ForceFeedback`, `Audio`, vidées et supprimées par le plan 23.

## Scénarios (préfixe « frontière : »)

| Nom | Prompt | Vérifie |
|---|---|---|
| `accès directs` | 02 | jetons interdits du client contre `frontiere-acces.txt` |
| `références du client` | 02 | `ProjectReference` du client (liste actuelle, puis au prompt 16 `Host`, `Controls`, `Controls.DirectInput`, `ForceFeedback`, `Audio`, `Audio.Fmod`) |
| `équivalence <domaine>` | 04 à 14 | valeur publiée = valeurs de référence relevées sur le code actuel avant migration, figées en constantes dans le scénario ; pas de copie de l'ancien calcul (tolérance 1e-6 relative, égalité exacte pour les entiers et masques) |
| `surface de l'hôte` | 15 | réflexion : aucun type public de `RacingGame.Host` n'a de type de `Physics`, `Session`, `Frontend` dans une signature (exception « plan 23 » : `ControlsService`, `GameHost.Controls`) |
| `champs consommés` | 15 | chaque champ feuille de `FrameView` est écrit par l'hôte (≠ 0 dans la session du client factice) et lu par un fichier client (recherche du chemin depuis le bloc, `Body.Position`, pas du nom seul), sinon exception listée dans `contrat-frameview.md` |
| `client factice` | 15 | `ProbeClient` (headless, mêmes jetons interdits) construit le véhicule depuis `SessionInfo`, joue 10 s en pluie et dégâts, applique `FrameView` et `HostBuffers` |

Chaque scénario d'équivalence est écrit avant la migration du domaine : un relevé jetable (non commité) exécute l'ancien chemin sur des entrées fixées (voiture et circuit par défaut, instants et états scriptés) ; le scénario commité ne garde que les entrées et les valeurs relevées. Un seuil faux = `Bloqué (échec : …)`, jamais d'élargissement de tolérance.

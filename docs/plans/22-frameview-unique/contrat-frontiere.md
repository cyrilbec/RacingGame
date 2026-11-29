# Contrat — frontière

Lu par les prompts 02, 13 à 19. Fichiers : `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, `frontiere-acces.txt` (même dossier), `src/RacingGame.Client/RacingGame.Client.csproj`.

## Règle

Le client (`RacingGame.Client`) ne dépend que de `RacingGame.Host` et, à partir du prompt 17, de `RacingGame.Host.Platform` (FMOD, DirectInput). Il reçoit ses données par trois surfaces, toutes dans l'espace de noms `RacingGame.Host` :

| Surface | Sens | Quand | Types |
|---|---|---|---|
| Image | hôte → client | chaque image | `FrameView` (plat), `HostBuffers` (blocs variables) |
| Chargement | hôte → client | une fois, après `Start` | `SessionInfo` (DTO, aucun type du solveur) |
| Entrées | client → hôte ; événements hôte → client | à la demande | `HostCommands`, `HostEvents`, `HostControls` |

- Toute donnée qui change au fil de la session passe par l'image. Un calcul de présentation dont un autre moteur aurait besoin (déformation du pneu, aspect du ciel, texture de gomme, état de la piste du HUD) est fait par l'hôte et publié ; le client applique.
- Les types publics de la surface n'exposent aucun type des projets `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio` : structs plates, DTO, énumérations déclarées dans `RacingGame.Host`. Quand une énumération existe déjà dans un de ces projets, l'hôte en déclare une jumelle de mêmes noms et valeurs, comparée par un scénario.
- Aucun accès caché : `GameHost` ne publie plus `Presented`, `Specs`, `Stage`, `Weather`, `Water`, `Conditions`, `Camera`, `Controls`, `Replay`, `Rubber`, `Anchors` ni leurs types ; ces membres passent `internal` quand leur dernier lecteur du client disparaît.

## Interdits dans `src/RacingGame.Client`

- Tout jeton `RacingGame.Physics`, `RacingGame.Session`, `RacingGame.Frontend`, `RacingGame.Controls`, `RacingGame.ForceFeedback`, `RacingGame.Audio` (`using`, nom qualifié, commentaires compris), hors `obj/`.
- Toute `ProjectReference` autre que `RacingGame.Host` et `RacingGame.Host.Platform`.

## Cliquet

`frontiere-acces.txt` : une ligne par accès toléré, `<chemin relatif à src/RacingGame.Client>|<Projet>` (par exemple `Gameplay/MinimalHud.cs|Physics`), trié, sans doublon. Il part de l'état réel (prompt 02) et ne fait que décroître :
- une violation absente de la liste fait échouer le scénario (« nouvelle adhérence ») ;
- une ligne de la liste sans violation fait échouer le scénario (« retirer la ligne ») : le prompt qui migre un fichier retire sa ligne ;
- à la fin du prompt 18 le fichier est vide et supprimé ; le scénario devient strict.

## Scénarios (préfixe « frontière : »)

| Nom | Prompt | Vérifie |
|---|---|---|
| `accès directs` | 02 | jetons interdits du client contre `frontiere-acces.txt` |
| `références du client` | 02 | `ProjectReference` du client (liste du cliquet jusqu'au prompt 17, puis `Host` et `Host.Platform`) |
| `équivalence <domaine>` | 04 à 12, 14 à 16 | valeur publiée = ancien calcul transcrit dans le scénario (tolérance 1e-6 relative, égalité exacte pour les entiers et masques) |
| `surface de l'hôte` | 18 | réflexion : aucun type public de la surface n'a de type des projets interdits dans une signature |
| `champs consommés` | 18 | chaque champ feuille de `FrameView` est écrit par le client factice (≠ 0 dans une session pilotée) et lu par un fichier client (recherche du nom), sinon exception listée dans `contrat-frameview.md` |
| `client factice` | 18 | `ProbeClient` (headless, mêmes jetons interdits) construit le véhicule depuis `SessionInfo`, joue 10 s en pluie et dégâts, applique `FrameView` et `HostBuffers` |

Chaque scénario d'équivalence est écrit avant la migration du domaine, avec ses valeurs de référence relevées sur le code actuel. Un seuil faux = `Bloqué (échec : …)`, jamais d'élargissement de tolérance.

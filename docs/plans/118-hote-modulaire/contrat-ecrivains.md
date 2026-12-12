# Contrat — écrivain unique et désactivation

Lu par les prompts 04, 05 et 08.

## Blocs à écrivains multiples (prompt 04)

| Bloc | Écrivains actuels | Écrivain unique cible |
|---|---|---|
| `Camera` | `FrameViewBuilder.FillCamera`, `CameraDirector`, `GameHost.FillPhoto` | module `camera` (remplit, applique le directeur de rejeu, puis la photo) |
| `Tyres` | `FrameViewBuilder.FillTyres`, `TyresPublisher` | module `tyres` (repli sur `FillTyres` sans déformation) |
| `Wipers` | `FrameViewBuilder.FillWipers`, répétition dans `GameHost.Tick` | module `wipers` (répétition = entrée du module) |
| `DashScreen` | `DashboardPublisher`, répétition dans `GameHost.Tick` | module `dashboard` (répétition = entrée du module) |

Le module cible s'exécute à la position du **premier** lecteur du bloc dans l'ordre actuel ; si un module intermédiaire lit le bloc, l'écriture se place avant lui. La référence `hôte : vue rejouée identique` tranche.

## Scénario « frontière : écrivain unique » (prompt 04)

`src/RacingGame.Physics.Headless/EcrivainUniqueScenarios.cs`, `Verify()` :
1. Statique : les `Writes` de `HostFeatures.All` et de `HostFeatures.CoreWriters` sont deux à deux disjoints ; chaque nom existe parmi les champs de premier niveau de `FrameView`.
2. Dynamique : sur la séquence de référence, avant et après chaque `Publish`, les champs dont les octets changent sont inclus dans les `Writes` du module (instrumentation par un `GameHost` interne de test, `internal` visible de `Physics.Headless`).
3. Négatif : une table fictive avec deux écrivains du même champ fait échouer la vérification statique.

## Fonctionnalités facultatives (prompt 05)

| Module | Éteint quand | Valeur du bloc éteint |
|---|---|---|
| `opponents` (et `lamps` pour les adversaires) | `HostOptions.Opponents` vide | `OpponentCount = 0`, blocs à `default` |
| `weather-fx`, `spray`, eau | `Composed.Water` null | `default` (sans pluie) |
| gomme (copie et `Scatter`) | `Composed.Rubber` null | `RubberRevision` inchangé, `Scatter` `default` |
| `seasons` | effet `HostRenderEffect.Seasons` éteint | `default` |
| `scatter` | rayon 0 | `default` |
| `verge` | configuration null | `default` |
| audio | `HostOptions.Audio` None : `UpdateAudio` non appelé | — |
| dégâts | `HostDamageMode.Off` : `_damageMaxCrush` non calculé | 0 |
| `birds` | densité `None` ou données absentes (déjà) | `default` |
| traces de pneus | `HostOptions.SkidMarks` faux (nouveau, vrai par défaut) : `ConfigureSkidMarks` non appelé | `SkidPointCount = 0` |

## Scénario « fonctionnalités : désactivées » (prompt 05)

`src/RacingGame.Physics.Headless/FonctionnalitesDesactiveesScenarios.cs` : session du client factice avec tout éteint ; aucun module correspondant dans `_features` ; 0 octet par `Tick` sur 300 images ; empreinte du solveur égale à celle d'une session aux mêmes options physiques (adversaires, eau, gomme, dégâts éteints aussi) mais aux modules de présentation allumés (saisons, `scatter`, `verge`, audio, oiseaux, traces de pneus) : éteindre un module de présentation ne change pas le solveur ; vue relue par le client factice sans erreur, blocs éteints égaux à la colonne « valeur ».

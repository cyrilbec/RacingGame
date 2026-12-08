# Contrat — vue de course (frontière client)

Lu par les prompts 11, 14, 15. Un prompt peut ajouter, pas renommer.

## `FrameView` (version 18 → 19)

Champ ajouté à la fin : `public RaceView Race;` (procédure « Ajouter un champ à FrameView » de `src/RacingGame.Host/README.md`, en-tête régénéré).

```
public struct RaceView {
  public byte Phase;        // RacePhase : 0 aucune, 1 grille, 2 feux, 3 course, 4 damier, 5 terminée
  public byte LightsOn;     // 0..5
  public ushort Laps;       // tours de la course
  public byte CarCount;     // voitures classées
  public byte PlayerPosition; // 1 = premier ; 0 hors course
  public ushort PlayerLap;  // tour en cours du joueur (1..Laps), 0 avant le départ
  public float RaceSeconds;
  public RaceCarViews Cars; // InlineArray(32), Cars[0] = premier
}
public struct RaceCarView {
  public byte CarIndex;     // 0 joueur, i + 1 adversaire i
  public byte Status;       // 0 en course, 1 arrivée, 2 abandon
  public ushort LapsCompleted;
  public short LapsBehindLeader;
  public float LastLapSeconds, BestLapSeconds, TotalSeconds; // 0 si inconnu
  public float GapToLeaderSeconds; // −1 si non défini
}
```

Rempli par l'hôte depuis `PublishedStep.Race` (`RaceStatus`), à zéro hors course.

## `SessionInfo`

Ajout en fin de record : `RaceInfo Race` avec `bool IsRace`, `ushort Laps`, `IReadOnlyList<string> DriverNames` (index = `CarIndex` ; 0 = « Vous », adversaire `i` = « <nom court du véhicule> <i + 1> »). Miroir natif `RgRaceInfo` dans `SessionInfoBlock.cs` et `rg_host.h` (static_assert mis à jour).

## Présentation attendue (Godot et Unreal, même contenu)

- Feux : 5 disques en haut au centre pendant `Grille` et `Feux`, rouges allumés selon `LightsOn`, masqués 1 s après le vert.
- Tour et position : « P3 / 12 · Tour 2 / 5 » en haut à gauche pendant la course.
- Tableau des positions à gauche : position, nom, écart au premier (« +1,234 », « +1 T », « Abandon », « Arrivé »).
- Résultats à `Phase` 4 ou 5 dès que le joueur est arrivé : tableau plein écran (position, nom, temps total ou écart, meilleur tour, statut).
- Aucun calcul de règle dans le client : tri, écarts et statuts viennent de la vue.

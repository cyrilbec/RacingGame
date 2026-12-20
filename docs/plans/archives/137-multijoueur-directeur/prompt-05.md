# Prompt 05 — Statut de course dans la session et textes du HUD

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-affichage.md](contrat-affichage.md) (sections « Session » et « Textes du HUD »), [contrat-directeur.md](contrat-directeur.md) (section « Message de classement »).

- **Objectif** : la session copie le classement reçu dans `PublishedStep.Race` ; l'hôte en compose les textes du HUD (position, tour, écarts, pénalités, bandeau, feux, tour du classement) dans `RaceHudComposer`, sans encore les publier dans `FrameView` (prompt 06).
- **Fichiers de départ** :
  - `src/RacingGame.Session/Race/RemoteCarSet.cs` (`OnRaceEvent`, `OnTrackEffects`), `TrackEffectsApplier` (modèle du rendu de créneau) ;
  - `src/RacingGame.Session/PublishedStep.cs` (`SameAs`), `PhysicsSession` (écriture du `PublishedStep`) ;
  - `src/RacingGame.Host/Presentation/HudPublisher.cs` (tampons fixes, aides de formatage) ;
  - `src/RacingGame.Host/Options/OptionCatalog.Hud.cs` (bascules `hud.*`), `src/RacingGame.Launcher/OptionHelp.cs` ;
  - `SessionInfo` et `VehicleInfo` (nom d'affichage des véhicules).
- **Tests** :
  - `tests/RacingGame.Session.Tests/Multijoueur/RaceStatusTrackerTests.cs` : copie, rendu du créneau, champs « Last… », partie libre inactive ;
  - `tests/RacingGame.Host.Tests/RaceHudComposerTests.cs` : chaque texte et chaque priorité du bandeau, joueur au-delà de la 10ᵉ place, « +1 tour », virgule décimale ; 0 octet par composition.
- **Règles** : partie libre et références inchangées ; aucune allocation dans le pas ni dans `Tick`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only RaceStatus` et `-Only RaceHud` ;
  - `-Palier unit -Only Allocations` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.

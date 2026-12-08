# Contrat — course rapide (launcher, requête, options)

Lu par les prompts 04, 12, 13. Un prompt peut ajouter, pas renommer.

## Requête de session (`src/RacingGame.Host/Session/SessionRequest.cs`, version 1 → 2)

- `Opponents` devient `IReadOnlyList<OpponentRequestData>` ; `public sealed record OpponentRequestData(string VehicleId, float Strength)` (force ∈ [0,80 ; 1,00]).
- Ajouts : `float AiStrength` (défaut `StrengthLaw.DefaultStrength`, 0,90), `RaceRequestData? Race` avec `public sealed record RaceRequestData(int Laps, int PlayerGridSlot, ulong Seed)`.
- Lecture d'un fichier v1 : chaque identifiant devient `OpponentRequestData(id, AiStrength)` ; `Race` null.
- `HostOptions.Opponents` suit (`IReadOnlyList<OpponentRequestData>`) ; `HostOptions.Race` (`RaceRequestData?`) → `RaceSettings` à la composition.

## Option globale (`OptionCatalog.Session.cs`)

`session.aiStrength`, groupe `session`, libellé « Force de l'IA », `OptionKind.Integer`, 80..100, pas 1, unité « % », `OptionApply.NextStart`, `InRequest`, défaut 90. Valeur par défaut des adversaires de la pratique et de la course rapide, jamais un plafond. `session.opponentVehicle` ne propose que les véhicules ayant des données pour le circuit choisi (`AiTrackDataStatus.Ok` ou `SolverChanged`) ; aucun → `session.opponents` désactivé.

## Contrat du launcher (`src/RacingGame.Host.Contract.Launcher`)

- `VehicleOption` gagne `string Id` (nom du dossier du manifeste) ; `StageOption` gagne `bool IsLoop` et `IReadOnlyList<string> AiVehicleIds` (véhicules avec données valides).
- `public sealed record QuickRaceOpponent(string VehicleId, int StrengthPercent)`.
- `public sealed record QuickRaceSetup(string StageId, int Laps, string PlayerVehicleId, int PlayerGridSlot, IReadOnlyList<QuickRaceOpponent> Opponents)`.
- `public static class QuickRaceLimits { public const int MaxOpponents = 31, MinLaps = 1, MaxLaps = 50, DefaultLaps = 5, MinStrengthPercent = 80, MaxStrengthPercent = 100; }` (constantes seules, liste `src/contrat-utilitaires.txt` si l'analyseur l'exige). `MaxOpponents` est fixé par le banc au prompt 16.
- Lancement et mémoire : sur le modèle de `ILauncherSession.Launch` : `void LaunchQuickRace(QuickRaceSetup setup)` et `QuickRaceSetup? LastQuickRace { get; }` (relu de la dernière requête de course). L'hôte construit la `SessionRequest` (réglages courants de la page « Partie » pour carburant, masse, météo, gomme ; `Seed` tiré au lancement) ; `[NativeExport]` seulement si `RG1003` l'exige pour ce contrat.

## Page « Course rapide » (`src/RacingGame.Launcher/QuickRacePage.cs`)

Insérée dans `PageList` après « Partie ». Champs : circuit (boucles seules), tours, voiture du joueur, place sur la grille (1..N + 1), liste d'adversaires (voiture parmi `AiVehicleIds` du circuit, force 80..100 %, retirer). Boutons : « Ajouter » (voiture du joueur, force globale), « Remplir » (jusqu'à `MaxOpponents`), « Aléatoire » (voitures au hasard, force globale ± 5 bornée), « Tout à la force globale », « Lancer la course ». Refuse un lancement sans adversaire ou avec un véhicule sans données (message en clair). Désactivée pendant une partie en pause.

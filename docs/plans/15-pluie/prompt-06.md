# Prompt 06 — Menu, session et rejeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-meteo.md](contrat-meteo.md), [contrat-eau.md](contrat-eau.md), [contrat-pneus.md](contrat-pneus.md).

**But.** Le joueur choisit la météo, l'état initial de la piste et les pneus ; le rejeu restitue exactement la session.

**Fichiers.** Menu de choix du circuit dans `src/RacingGame.Client` (même menu que l'état de piste du plan 02, trouvé par grep sur `RubberLevel`), réglages persistants existants, `src/RacingGame.Session/StageSetup.cs`, `Replay/`, `docs/replay.md`. Nouveau : `src/RacingGame.Physics.Headless/WeatherReplayScenarios.cs`.

**Travail.**
1. Menu « Météo » : préréglage ; curseur d'intensité 1 à 100 pour `Constant` ; graine pour `Random` ; accélération ×1, ×5, ×20 ; état initial (Selon la météo, Sec, Humide, Mouillé, Détrempé) ; pneus (liste des composés du véhicule, défaut `slick`). Valeurs persistantes.
2. `StageSetup` : `Weather`, `InitialWater`, `TireCompound` ; l'état d'eau est créé seulement si la météo n'est pas sèche ou si l'état initial n'est pas `Dry`.
3. Rejeu : en-tête (clés, accélération, état initial, composé) ; un rejeu ancien se relit sec, sans erreur.

**Scénarios (`WeatherReplayScenarios.cs`).**
- Session de 2 min sous `PassingShower` ×20, enregistrée puis rejouée : empreinte du solveur et `TrackWaterState.ContentHash` identiques.
- Rejeu sans champs météo : lu sec ; avec composé inconnu du véhicule : erreur claire.

**Vérification Godot.** Étendre le script d'interface existant qui couvre ce menu (sinon `tools/verify_weather_menu.gd`, inscrit dans `tools/verify.ps1`) : chaque contrôle existe, la valeur persiste après relance de la scène.

**Sortie.** `./tools/verify-quick.ps1 -HeadlessOnly` puis le script Godot ciblé. Doc : `docs/replay.md`, `src/RacingGame.Client/controls.md` ou README client (menu).

**Hors périmètre.** Rendu, audio.

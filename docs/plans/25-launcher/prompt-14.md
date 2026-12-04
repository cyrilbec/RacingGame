# Prompt 14 — FMOD composé par l'hôte

Modèle : Sonnet, thinking low

- Objectif et périmètre : `RacingGame.Host` référence `RacingGame.Audio.Fmod` et compose le backend : `HostOptions.Audio` (`HostAudio { None = 0, Fmod = 1 }`, défaut `None`) ; `AudioBackendFactory` (~63) et `AudioBackendContextFactory` (~85) deviennent `internal` (essais headless). Godot (`RacingGameRoot.cs` ~84) passe `Audio = HostAudio.Fmod` ; `NativeHost.cs` (~46) passe `HostAudio.Fmod` si `o.Audio` et retire sa référence à `Audio.Fmod`.
  - `ArchitectureScenarios.Graph` (~15-32) : `Host` gagne `Audio.Fmod` ; `Host.Native` perd `Audio.Fmod` ; références du client Godot : `RacingGame.Audio` et `RacingGame.Audio.Fmod` retirées si plus aucun usage (`FrontiereScenarios.ExpectedReferences` ~13-17, ligne `RacingGameRoot.cs|Audio` de `frontiere-acces.txt`).
  - Table « Modules » et règle « Host ne référence pas Audio.Fmod » de `docs/ARCHITECTURE.md` (~20) mises à jour dans le même commit (règle « Dépendances »).
  - Résultat attendu : son moteur, vibreurs et essuie-glaces identiques ; headless toujours sans FMOD chargé.
- Fichiers de départ : `src/RacingGame.Host/HostOptions.cs`, `GameHost.Compose.cs`, `RacingGame.Host.csproj`, `src/RacingGame.Host.Native/NativeHost.cs`, `RacingGame.Host.Native.csproj`, `src/RacingGame.Client/RacingGameRoot.cs`, `RacingGame.Client.csproj`, `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs`, `FrontiereScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=architecture|frontière|natif|audio` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : scénarios verts ; son à vérifier à la porte d'essai du prompt 15 (le dire dans le compte rendu).

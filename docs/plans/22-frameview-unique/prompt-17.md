# Prompt 17 — Backends de plateforme hors du client

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : créer `RacingGame.Host.Platform` (Windows : FMOD et DirectInput) ; le client ne référence plus `Audio`, `Audio.Fmod`, `Controls`, `Controls.DirectInput`, `ForceFeedback`, `Physics`, `Session`, `Frontend`.
  - `RacingGame.Host.Platform` référence `Host`, `Audio.Fmod`, `Controls.DirectInput` ; il expose `HostPlatform.Backends(nint windowHandle)` rendant les fabriques que `HostOptions` attend (audio, commandes) sous la forme de types de `Host` ; le client passe ces fabriques à `HostOptions` sans en nommer les types.
  - Mettre à jour le tableau des modules de `docs/ARCHITECTURE.md` et le graphe attendu de `ArchitectureScenarios` (règle « Ajouter un projet ou une référence modifie la table et ce document dans le même changement »). Mêmes propriétés de projet que les autres (analyseurs AOT sauf pour la plateforme si la règle d'`IsAotCompatible` l'empêche : le justifier dans la table).
  - Déplacer les derniers usages client de FMOD et DirectInput : `StudioBankLocator` (recherche de la banque FMOD, `Assembly/StudioBankLocator.cs`), appels de `FmodCoreAudioBackend` dans `RacingGameRoot.cs`, accès aux périphériques dans `ControlsHost.cs`, `ForceFeedbackPanel.cs`. Le thread principal continue d'appeler la mise à jour de FMOD Studio au même endroit de la boucle (ordre des appels inchangé).
  - `frontiere-acces.txt` doit devenir vide ; « frontière : références du client » attend désormais exactement `Host` et `Host.Platform`.
- Fichiers de départ : `src/RacingGame.Client/RacingGame.Client.csproj`, `RacingGameRoot.cs` (fabriques ~82-105), `Controls/ControlsHost.cs`, `Assembly/StudioBankLocator.cs`, `src/RacingGame.Host/HostOptions.cs`, `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (méthode `Graph`).
- Scénarios d'itération : `RG_ONLY=architecture|frontière|host` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts (liste du cliquet vide), build client et Godot au démarrage sans erreur, son FMOD et volant détectés comme avant (essai en finalisation).

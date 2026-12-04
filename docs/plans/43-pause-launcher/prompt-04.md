# Prompt 04 — Pause liée dans l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : sections « Premier plan » et « Pause liée » du contrat, plus `--link` côté Godot. Appliquer la variante retenue au prompt 01 (« Acquis » de l'index) si elle diffère du contrat, et le dire dans le compte rendu.
  - `WindowFocus` (`Controls.DirectInput`) : trois fonctions du contrat ; `WindowsWheelPlatform.IsForeground` (~19) l'appelle au lieu de dupliquer.
  - `GameHost` : Échap et action `FfbSettings` avec un lien connecté → `PausedInLauncher` et `paused` ; `resume`, `restart`, `quit` lus dans `Tick` ; Échap dans le jeu en `PausedInLauncher` → reprise ; tube rompu → `Paused`. La raison `User` de `PauseArbiter` reste la seule cause : `PausedInLauncher` est une présentation de cette raison, pas une cinquième raison.
  - `FrameView.PauseState` porte la valeur 3 (en-tête natif régénéré par `--write-native-header`) ; `EngineLaunch.Build` à trois arguments remplace `{link}`.
  - Client Godot : `--link <nom>` lu à côté de `--session` et passé à `HostOptions.LinkName` ; bandeau du contrat en `PausedInLauncher` dans `MinimalHud`. Rien d'autre : aucune décision dans le client.
  - Résultat attendu : Godot seul (F5) se comporte comme après le plan 25 ; lancé avec `--link` sur un tube ouvert, Échap envoie `paused` et attend `resume`.
  - Comportements touchés : pause et reprise du plan 25, action `FfbSettings`, lecture du focus par le volant.
- Fichiers de départ : `src/RacingGame.Host/GameHost.cs` (Échap dans `NotifyKeyPress`, `HostAction.ResetAttempt` ~237), `GameHost.Tick.cs`, `PauseArbiter.cs`, `Options/FfbTuner.cs` (notice de `FfbSettings`), `Session/EngineLaunch.cs`, `FrameView.cs`, `src/RacingGame.Controls.DirectInput/WindowsWheelPlatform.cs` (~19), `src/RacingGame.Client/RacingGameRoot.cs` (lecture de `--session`), `Gameplay/MinimalHud.cs` (bandeau de pause).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=lien :|pause :|options : lancement|natif : en-tête|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : `pause`, `recommencer et quitter`, `rupture`, `autonome` verts ; « pause : » du plan 25 inchangés ; en-tête à jour ; un seul appelant de `SetPaused`.

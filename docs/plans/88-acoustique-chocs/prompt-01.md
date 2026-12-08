# Prompt 01 — Réglages audio utilisateur

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reglages-audio.md](contrat-reglages-audio.md).

- Objectif : `AudioSettings` lu depuis `audio.json`, exposé par `HostSettings.Audio` et transmis à `AudioRuntime.Settings`. Les interrupteurs ne font encore rien (prompts 06 et 11).
- Fichiers de départ : `src/RacingGame.Frontend/Settings/WeatherSettings.cs` (modèle à suivre : chargement, défauts, sauvegarde), `SettingsFile.cs`, `FrontendJsonContext.cs` (~l.8-10, ajouter le type) ; `src/RacingGame.Host/HostSettings.cs` (~l.52, propriété `Weather` à imiter) ; `src/RacingGame.Host/GameHost.Compose.cs` (~l.80, `new AudioRuntime`) et `GameHost.Tick.cs` (~l.295) ; `src/RacingGame.Audio/AudioRuntime.cs`. Le sous-agent ne cherche rien d'autre.
- Rien dans `RacingGame.Host.Contract` ni dans les clients.
- Scénarios : nouveau `Run("réglages audio : défauts, bornes, fichier absent ou invalide, aller-retour", …)` dans `src/RacingGame.Physics.Headless/Program.cs` près de la ligne ~498, classe `AudioSettingsScenarios.cs` : défauts tous vrais et 0 dB ; `impactVolumeDb` 40 → 6, −100 → −24, NaN → 0 ; fichier absent ou JSON cassé → `Default` ; champ inconnu ignoré ; sauvegarde puis relecture identiques ; `ImpactGain` à 0 dB = 1, à −6 dB = 0,5012 ± 1e-4.
- Itération : `RG_ONLY=réglages audio|conditionnement audio`.
- Critère de sortie : scénarios verts, build sans avertissement nouveau.

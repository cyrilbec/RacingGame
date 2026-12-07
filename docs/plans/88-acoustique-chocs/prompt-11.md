# Prompt 11 — Réverbération FMOD sur tout le mix — essai en jeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reverb.md](contrat-reverb.md), [contrat-reglages-audio.md](contrat-reglages-audio.md), [contrat-essais-oreille.md](contrat-essais-oreille.md).

- Objectif : DSP `SFXREVERB` sur le master, piloté à chaque `Update` par la position de l'écouteur et la vue (section « Lissage et application »), coupé par `ReverbEnabled`.
- Fichiers de départ : `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` (limiteur ~l.137-146 : insertion à l'index 1, ou HEAD sans Studio ; libération dans `Dispose`) ; `src/RacingGame.Audio.Fmod/Bindings/fmod.cs` (`DSP_TYPE.SFXREVERB`, `DSP_SFXREVERB`) ; `src/RacingGame.Audio/AudioContracts.cs` (`IAudioBackend.SetReverb(in ReverbParams, bool enabled)` ; `NullAudioBackend`, `RecordingAudioBackend`) ; `src/RacingGame.Audio/AudioRuntime.cs` (`Update`, `AcousticField`, `ReverbSmoother`).
- Unités FMOD : `DECAYTIME`, `EARLYDELAY`, `LATEDELAY` en ms ; `HIGHCUT` en Hz ; `WETLEVEL`, `DRYLEVEL` en dB ; pourcentages tels quels.
- Scénarios : `Run("réverbération appliquée : écouteur, vue, interrupteur, tentative", …)` avec `RecordingAudioBackend` et un champ synthétique (zone canyon, zone ouverte) : écouteur dans le canyon pendant 3 s → `WetDb` enregistré −16 ± 0,3 ; vue intérieure → −22 ± 0,3 ; passage au champ ouvert → décroît sans saut (écart entre deux `Update` à 60 Hz < 3 dB tant que `WetDb > −60`) ; `ReverbEnabled = false` → `enabled` faux ; nouvelle tentative → cible atteinte au premier `Update`. Le contrôle FMOD réel est l'essai en jeu.
- Ne pas modifier les scénarios des prompts 08 à 10 ni leurs seuils.
- Itération : `RG_ONLY=réverbération|champ acoustique|branchement des chocs|FMOD Studio`.
- Critère de sortie : scénarios verts ; compte rendu avec les sections « Réverbération » et « Interrupteurs et volume » de `contrat-essais-oreille.md`.

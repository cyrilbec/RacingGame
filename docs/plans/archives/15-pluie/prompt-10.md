# Prompt 10 — Audio de la pluie

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-meteo.md](contrat-meteo.md), [contrat-pare-brise.md](contrat-pare-brise.md).

**But.** Entendre la pluie (toit en vue intérieure, ambiance à l'extérieur), le chuintement des pneus sur l'eau, et des balais silencieux sur vitre mouillée.

**Fichiers.** Nouveaux : `src/RacingGame.Audio/RainAudioSynth.cs`, `src/RacingGame.Physics.Headless/RainAudioScenarios.cs`. Modifiés : `AudioRuntime.cs`, `AudioContracts.cs`, `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` (voix synthétisée, comme `WiperAudioSynth`), l'appelant qui alimente l'audio (grep `WiperAudio`).

**Travail.**
1. Pluie : bruit rose filtré dont le niveau et la brillance suivent l'intensité ; en vue intérieure, impacts sur le toit (impulsions aléatoires à graine fixe, cadence ∝ pluie reçue · vitesse) et extérieur atténué.
2. Pneus : souffle large bande par roue ∝ `WaterSprayKgPerS` (plan 13), positionné à la roue ; crissement des pneus atténué selon la part mouillée de l'empreinte.
3. Essuie-glaces : aucune modification du synthé ; le broutement disparaît de lui-même avec le frottement mouillé (prompt 08). Le vérifier.
4. Paramètres nommés dans le manifeste audio avec défauts, comme les autres (`rain_intensity`, `tire_spray`).

**Scénarios (`RainAudioScenarios.cs`).**
- Sec : sortie nulle. Niveau RMS croissant avec l'intensité (10, 50, 100) ; mêmes graines → même rendu ; `Reset` → même rendu.
- Pneus : niveau nul sans gerbe, croissant avec la gerbe.
- Essuie-glaces sur vitre mouillée : nombre d'événements de broutement nul ; sur vitre sèche, inchangé.
- 0 octet alloué par bloc audio.

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : `src/RacingGame.Audio/README.md` (section « Pluie »). Essais en jeu : niveau relatif pluie/moteur, toit en vue intérieure.

**Hors périmètre.** Banques FMOD Studio.

# Prompt 12 — Revue temps réel et banc

Modèle : Sonnet, thinking high

- Objectif : relire `git diff main...HEAD` pour le thread physique (`RacingGame.Session`) et le callback DSP (`RacingGame.Audio`, `RacingGame.Audio.Fmod`) ; corriger ce qui viole la règle, sinon le signaler.
- Points à vérifier : aucune allocation, boxing, LINQ, lambda capturante, `string` formatée, exception ou verrou dans `ChassisImpactDetector.Process`, `WheelImpactDetector.Process`, le rendu d'`ImpactSynth` et de `ScrapeSynth`, `AcousticField.Sample` et `MaterialAt` ; files SPSC (un seul écrivain, un seul lecteur, `Volatile` aux bons endroits) ; poignées `GCHandle` libérées ; FMOD appelé seulement hors callback ; unités (s, ms, N, N·s, dB) et signes (repère ISO, vitesse de compression) conformes aux contrats ; `RacingGame.Physics` inchangé (`git diff main...HEAD --stat -- src/RacingGame.Physics` vide).
- Scénarios intouchables : ne pas modifier les scénarios du plan ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Banc obligatoire (`RacingGame.Session` modifié) : commande de `AGENTS.md` avec `--bench`, contrôles du pas et du temps réel, un à la fois, machine au repos. `AVERT` de cadence : le signaler, ne pas élargir de tolérance.
- Itération : `RG_ONLY` donné par `./tools/rg-only-from-diff.ps1`.
- Critère de sortie : revue faite, corrections commitées, banc sans `FAIL` ; Acquis : constats et chiffres du banc.

# Contrat — échantillons de choc de carrosserie

Couche « froissement » des chocs de carrosserie (cause `Body`), en plus de la couche modale. Fichiers fournis par l'utilisateur, licence CC0 ou équivalente sans attribution obligatoire.

## Dossier et manifeste

`content/audio/impacts/` (nouveau dossier de contenu commun, lu par l'hôte) :

```json
{ "version": 1,
  "sets": [ { "material": "concrete", "tier": "light", "files": ["concrete_light_1.wav", "concrete_light_2.wav"] } ],
  "body": [ { "tier": "medium", "files": ["body_medium_1.wav"] } ] }
```

- `material` : `concrete`, `armco`, `tyres`, `fence`, `ground` (`building` et `grandstand` utilisent `concrete`, `none` aussi). `tier` : `light` (Strength < 0,35), `medium` ([0,35 ; 0,7[), `heavy` (≥ 0,7) ; un palier absent prend le plus proche disponible.
- `body` : froissement de la caisse (carbone, composite), joué en plus pour `medium` et `heavy` seulement.
- Fichiers : WAV PCM 16/24 bits ou OGG, mono, 44,1 ou 48 kHz, ≤ 2 s, crête −1 dBFS, sans silence de tête (> 5 ms). `content/audio/impacts/README.md` : source (URL) et licence de chaque fichier.
- Liste visée (28 fichiers) : concrete, armco × light, medium, heavy × 2 ; tyres × light, heavy × 2 ; fence × medium × 2 ; ground × light, heavy × 2 ; body × medium, heavy × 2.

## Lecture

- Chargement au démarrage de l'audio : `FMOD.System.createSound(chemin, MODE.CREATESAMPLE)` ; manifeste absent → couche absente, un seul message de journal ; fichier absent ou illisible → ignoré, un message par fichier.
- Lecture sur le thread principal (dans `FmodCoreAudioBackend.Play` d'un Impact `Body`), jamais dans le callback : `playSound` dans un groupe enfant du master « RacingGame Impacts », volume `Gain · Strength^0,8`, hauteur ±4 % tirée du `Seed`. Variante : tourniquet qui ne rejoue jamais la même variante deux fois de suite pour un même jeu.
- Au plus 6 échantillons simultanés : au-delà, le nouveau remplace le plus ancien.
- Quand un échantillon est joué, la couche modale de ce choc est jouée à × 0,5.
- Sélection pure et testable : `ImpactSampleBank.Select(ImpactMaterial, float strength, uint seed) → (int setIndex, int fileIndex)` sans FMOD.

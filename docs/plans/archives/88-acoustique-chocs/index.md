# Chantier « acoustique et chocs » — index

Orchestrateur : Haiku, thinking low

Objectif : chocs de roue, chocs de carrosserie (zone, matière, violence) et frottement audibles ; réverbération progressive selon le lieu (murs, tribunes, ponts), précalculée par circuit, sur tout le mix.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 88-acoustique-chocs (archivé : docs/plans/archives/88-acoustique-chocs)

## Règles communes

- Tout reste côté hôte et audio : rien dans `RacingGame.Host.Contract` ni dans les clients ; `RacingGame.Physics` inchangé (identique au bit).
- Thread physique et callback DSP : ni allocation, ni verrou, ni I/O ; FMOD appelé hors callback seulement.
- Seuils en N, N·s et secondes (jamais en pas) : chaque détecteur est testé à 400 et 1 000 Hz.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt (tests Python au prompt 08), suite complète et `verify-quick.ps1` au prompt 13, banc au prompt 12.

## Contrats figés

- [contrat-reglages-audio.md](contrat-reglages-audio.md) : `AudioSettings`, `audio.json`, rôle des interrupteurs.
- [contrat-evenements.md](contrat-evenements.md) : `ImpactDetail`, `WheelImpact`, `ChassisScrapeState`, ajouts côté Audio.
- [contrat-detecteur-carrosserie.md](contrat-detecteur-carrosserie.md) : automate, zone, point, frottement, cas de référence.
- [contrat-detecteur-roues.md](contrat-detecteur-roues.md) : butée, retombée, vibreur, réfractaire, cas de référence.
- [contrat-synthese-chocs.md](contrat-synthese-chocs.md) : `ImpactSynth`, `ScrapeSynth`, profils, branchement.
- [contrat-echantillons.md](contrat-echantillons.md) : manifeste et lecture des échantillons de froissement.
- [contrat-champ-acoustique.md](contrat-champ-acoustique.md) : format `acoustics.json`/`.bin`, précalcul 2,5D, `AcousticField`.
- [contrat-reverb.md](contrat-reverb.md) : `ReverbModel`, cas de référence, lissage, `SFXREVERB`.
- [contrat-essais-oreille.md](contrat-essais-oreille.md) : ce que l'utilisateur juge, où et avec quelle voiture.

## Acquis

- Prompt 13 : finalisation sans `verify-quick` ni suite complète (demande de l'utilisateur). Découpages `PhysicsSession`, `FmodCoreAudioBackend`, `Guid.NewGuid` retiré : « architecture » vert. README Audio à jour. Commits e79d60d0 et 3dbc39cb. Plan non archivé (checklist : `verify-quick` à passer d'abord). Essais en oreille et échantillons de froissement à faire.
- Prompt 12 : revue temps réel faite ; `ChassisImpactDetector.EmitsAt` limite `ReadPlayerFrame` au pas d'émission (corrige un défaut de zone). Banc sans FAIL : physique 999,5 pas/s, FFB 357 à 359/s, retard max 1,06 ms, 0 octet alloué. AVERT « retard des axes rapides » (p99 3,19 puis 4,91 ms), à confirmer au repos. Commit 2ae0c9aa.
- Prompt 11 : `IAudioBackend.SetReverb` ; `FmodMasterReverb` (SFXREVERB sur le master, bypass si coupé ou sec à < -60 dB) ; cible lissée à chaque Update, saut à la cible à la nouvelle tentative. `RG_ONLY` réverbération 6/6 vert. DSP FMOD réel non vérifié en headless. Commit de la branche. Écoute à faire.
- Prompt 11 : `FmodCoreAudioBackend.cs` passe à 514 lignes (508 avant) ; contrôle « architecture » toujours en échec (causes préexistantes, non corrigées).
- Prompt 10 : `AcousticField` (`Load`, `Sample`, `MaterialAt`), `ReverbModel.Target`, `ReverbSmoother` (`Reset`, `Step`, `Current`), `ReverbParams.Dry`, `ReverbTuning.Load` dans `RacingGame.Audio`. Hôte : `AudioRuntime.AcousticField` et `ReverbTuning` renseignés par `GameHost.NewAudioRuntime`, `MaterialLookup` = le champ. Imola : 100 points finis, 0 allocation. DSP FMOD et `SetReverb` restent au prompt 11. Commit 173a942a.
- Prompt 07 : `FmodImpactSamples` (6 voix, pitch ±4 %, modal ×0,5 quand un échantillon joue), `ImpactSampleBank`, `content/audio/impacts/` ; 0 fichier d'échantillon présent, README à remplir (26 fichiers, le contrat en annonçait 28). `RG_ONLY` 2/2 vert. Commit 8ae016f7. Essai audio restant.
- Prompt 07 : scénario « architecture » en échec (non vérifié par `git stash`) : `PhysicsSession.cs` à 510 lignes, `AudioSettingsScenarios` appelle `Guid.NewGuid` ; `FmodCoreAudioBackend.cs` à 508 lignes. Causes probables : prompts 01 et 02 ; à corriger.
- Prompt 06 : `IImpactMaterialLookup` (nul → Concrete), `AudioRuntime` filtre chocs et frottement par réglage, `SetScrape` à chaque Update (gain 0 si carrosserie désactivée). Backend FMOD rend chocs et frottement hors Studio. Matière Concrete tant que le prompt 10 n'est pas fait. 10 contrôles verts ; le nouveau scénario n'a été relu qu'au verdict final. Commit 0da9db31. À écouter en jeu (Imola, Sebring, Road Atlanta, Long Beach).
- Prompt 05 : `ScrapeSynth` (biquad RBJ, enveloppe 0,02 s / 0,08 s, grain, résonateur Armco 870 Hz). Écart : fenêtre de silence à 1,0 s au lieu de 0,5 s (12 τ), seuil 1e-4 et F = 4 000 N inchangés ; à 0,5 s le résidu (1,3e-4) dépassait le seuil. Commit e7f56d70.
- Prompt 04 : `ImpactSynth(int outputRateHz)` (`TryEnqueue`, `BeginBlock`, `Render`, `NextSample`, `Reset`, `Interior01`, `ActiveVoices`) ; sortie mono copiée sur les deux canaux ; `ImpactMaterial` dans `AudioContracts.cs`. Écart : bruit multiplié par `NoiseLevel = 0,08` (sans lui, l'ordre des matières échoue) ; les niveaux du tableau restent relatifs. « synthèse des chocs » vert. Commit 3784d970.
- Prompt 03 : `WheelImpactDetector` (`src/RacingGame.Session`) branché par `SessionComposer`, seulement si la télémétrie est présente ; `SuspensionSpeedMps` déjà positif en compression. Pas de contrôle de bout en bout sur vibreur (scénarios `Curb` sans `PhysicsSession`). Commit 2982aeaa.
- Prompt 02 : impulsion lue telle quelle en repère monde ; ΣJ exclut le pas d'émission. Frottement : règles de zone et de point au côté `c = −n`. Zone par énergie de dégâts seulement pour les Impacts.
- Prompt 02 : pas de contrôle de bout en bout (aucun scénario existant ne fait toucher un mur via `PhysicsSession`) ; `Damage` lu seulement quand l'impulsion du pas est non nulle. Commit 96648939.
- Prompt 01 : `AudioSettings` placé dans `RacingGame.Audio` (namespace `RacingGame.Audio`, pas `Frontend.Settings`, RG0001) ; lu par `HostSettings.Audio` et transmis à `AudioRuntime.Settings`. Écart au choix retenu : rien ajouté à `Host.Contract` (pas d'exposition client avant un prompt de menu). Commit f6db70aa.
- Prompt 08 : CLI `python tools/content/acoustics/bake_acoustics.py <dossier> [--glb nom] [--cell 2.0] [--output dossier]` ; lit la clé `visual` de `stage.json`, écrit `acoustics.json` et `acoustics.bin`. `bake(...)` pure ; contrôle d'alignement → `AlignmentError`, code 1.
- Prompt 08 : repère du `.glb` Godot (x droite, y haut), `iso = (-z, -x, y)`, lecture par memmap, blocs de 200 000 triangles. Instances `trackside.json`/`dressing.json` en repère Godot.
- Prompt 08 à vérifier au prompt 09 : dimensions d'objets (armco 2 m, pneu 0,45 m, piquet 0,1 m) ; `DRESSING` limité à grandstand/tribune/building/hotel ; murs AC invisibles (~20 m) comptés comme obstacles ; colline > 3 m compte comme couverture.
- Prompt 09 : cinq `acoustics.json`/`.bin` produits (< 0,3 Mo), étape « acoustique » ajoutée à `import-ac-track.ps1` après le bloc `bord`. Commit f6826955.
- Prompt 09 : tronçons couverts — daytona 0, imola 1, long_beach 13, road_atlanta 3 (pont couvert présent), sebring 6 ; axe en open < 0,5 : daytona 67 %, imola 86 %, long_beach 100 %, road_atlanta 95 %, sebring 82 %.
- Prompt 09 : sebring émet des RuntimeWarning « invalid value in add » (`bake_acoustics.py` l. 205-206, triangles dégénérés probables), sans échec ; à examiner.

## Prompts

- [Prompt 01 — Réglages audio utilisateur](prompt-01.md) — Fait
- [Prompt 08 — Outil de précalcul du champ acoustique](prompt-08.md) — Fait — Python seul, parallélisable avec 01 à 07
- [Prompt 02 — Détecteur de chocs de carrosserie et de frottement](prompt-02.md) — Fait
- [Prompt 03 — Détecteur de chocs de roue](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Synthèse des chocs (ImpactSynth)](prompt-04.md) — Fait — dépend de 02
- [Prompt 05 — Synthèse du frottement (ScrapeSynth)](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Branchement des chocs et du frottement — essai en jeu](prompt-06.md) — Fait — dépend de 01, 03, 05
- [Prompt 07 — Échantillons de choc de carrosserie](prompt-07.md) — Fait — dépend de 06
- [Prompt 09 — Précalcul des cinq circuits et ajout à l'import](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Lecture du champ acoustique, modèle de réverbération, matière des chocs](prompt-10.md) — Fait — dépend de 06, 09
- [Prompt 11 — Réverbération FMOD sur tout le mix — essai en jeu](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Revue temps réel et banc](prompt-12.md) — Fait — dépend de 11
- [Prompt 13 — Finalisation](prompt-13.md) — Fait — dépend de 12

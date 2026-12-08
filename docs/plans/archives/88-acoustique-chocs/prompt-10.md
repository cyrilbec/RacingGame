# Prompt 10 — Lecture du champ acoustique, modèle de réverbération, matière des chocs

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-champ-acoustique.md](contrat-champ-acoustique.md), [contrat-reverb.md](contrat-reverb.md).

- Objectif : `AcousticField` (section « Lecture »), `ReverbModel`, `ReverbTuning`, `ReverbSmoother` (sections « Formules » et « Lissage »), et la matière réelle des chocs (`AudioRuntime.MaterialLookup = field`). Pas encore de DSP FMOD (prompt 11).
- Fichiers de départ : `src/RacingGame.Host/GameHost.cs` (~l.165, `StageCatalog.ReadPackage` : dossier du circuit à transmettre) et `GameHost.Compose.cs` (~l.80, `AudioRuntime`) ; `src/RacingGame.Audio/AudioRuntime.cs` ; `content/stages/imola_2024/acoustics.json` et `.bin` (prompt 09) pour un contrôle réel.
- Créer `content/audio/acoustics-tuning.json` avec les valeurs par défaut de `ReverbTuning`, lu au démarrage de l'audio.
- Lecture : `ZLibStream`, une allocation au chargement seulement ; `Sample` et `MaterialAt` sans allocation.
- Scénarios : `Run("champ acoustique : lecture, interpolation, matière, absences", …)` (`AcousticFieldScenarios.cs`) sur un petit fichier écrit par le scénario : valeur exacte au centre d'une cellule, milieu de deux cellules = moyenne, hors grille → ouvert, `MaterialAt` voisinage 3×3 puis 5×5, version 2 ou taille fausse → null avec message, fichier absent → null ; Imola réel : chargé, `Sample` fini sur 100 points de l'axe, 0 octet alloué. `Run("réverbération : modèle, lissage, réglages", …)` (`ReverbScenarios.cs`) : les 5 cas du tableau du contrat ; lissage à τ = 0,5 s : 63 % ± 2 % du chemin après 0,5 s ; `Reset` saute à la cible ; fichier de réglage absent → défauts, valeur hors bornes → défaut et message.
- Itération : `RG_ONLY=champ acoustique|réverbération|branchement des chocs`.
- Critère de sortie : scénarios verts.

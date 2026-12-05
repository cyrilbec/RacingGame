# Prompt 09 — Preuve de déterminisme et corrections

Modèle : Sonnet, thinking high (cause d'un écart à chercher : état partagé, ordre, culture, jeu d'instructions)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-outils.md](contrat-outils.md), [contrat-lanceur.md](contrat-lanceur.md), [contrat-temps-virtuel.md](contrat-temps-virtuel.md).

- Objectif : `./tools/headless-proof.ps1` (toutes les passes) rend zéro écart hors `isa` ; les écarts `isa` restants sont expliqués.
- Méthode : lancer la preuve complète (longue : en arrière-plan, délai suffisant), puis pour chaque écart reproduire le contrôle seul (`RG_ONLY`, mêmes variables que la passe), comparer les sorties (`RG_JOBS=0` pour voir les lignes) et corriger la cause : valeur propre à la machine affichée (ligne `~`), état partagé (dossier, fichier, variable d'environnement), ordre d'itération d'un dictionnaire ou d'un système de fichiers (tri ordinal), culture (formatage ou analyse sans `InvariantCulture`), aléa non semé, attente réelle oubliée. Production : seulement la correction d'un non-déterminisme prouvé par un contrôle qui échoue avant (`AGENTS.md`, « Correctif »).
- Écarts `isa` (`DOTNET_EnableAVX2=0` …) : identifier le code (pistes : `Vector<float>` de `src/RacingGame.Physics/Track/TrackWaterState.cs` l. ~259-330, sommes `largestV`/`evaporatedV` et largeur de vecteur ; `TrackRubberState.cs` l. ~135-195) ; expliquer, ne pas changer les empreintes du solveur (`fingerprints/solver.json`) ; une correction n'est permise que si elle laisse ces empreintes identiques.
- Risque entre processeurs : rédiger la section « Déterminisme et preuve » du README headless (`src/RacingGame.Physics.Headless/README.md`) : ce qui est prouvé (passes et résultats), ce qui ne l'est pas (fonctions transcendantes de `MathF`/`Math` fournies par la bibliothèque C du système et sa sélection FMA selon le processeur, largeur de `Vector<T>`, JIT à niveaux), la commande « seconde machine » de `contrat-outils.md`.
- Critère de sortie : dernière preuve complète à zéro écart hors `isa`, résumé des passes (durées, écarts) dans le compte rendu.

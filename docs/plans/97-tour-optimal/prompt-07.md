# Prompt 07 — Pilote à anticipation

Modèle : Sonnet, thinking high (commande à la limite, signes et unités)

Contrats à lire : [contrat-pilote-ff.md](contrat-pilote-ff.md), [contrat-trajectoire.md](contrat-trajectoire.md).

- Objectif : mode trajectoire d'`AiDriver` (anticipation de braquage et longitudinale, aperçu de 0,1 s), construit depuis un `OptimalTrajectory` (`OptimalLapResult.CreateDriver`) ou depuis `trajectory.json` brut (anticipations initiales : `delta·SR`, `(fd + fb)/max`). Sans trajectoire : inchangé au bit près.
- Fichiers de départ : `src/RacingGame.AI/AiDriver.cs` (constructeur ~33, `GetCommand` ~98, lecture interpolée ~291 ; rester sous 500 lignes : nouveau `src/RacingGame.AI/TrajectoryFeedforward.cs`), `src/RacingGame.AI/OptimalLapSearch.cs` (`CreateDriver`). Lecteur de `trajectory.json` : `src/RacingGame.Physics.Headless/MltpExport.cs` (côté outil seulement).
- Scénarios (`TourOptimalScenarios.cs`, ajout) : « tour optimal : suivi brut (gt3 r, imola) » : à partir du `trajectory.json` d'exemple (copié en ressource de test réduite, ou régénéré par le prompt 05 dans `artifacts/`; s'il manque : `AVERT`), un tour sans apprentissage reste valide à 90 % de `v_ref` ; écart latéral RMS < 0,5 m.
- Ne pas modifier les seuils des scénarios du prompt 06.
- Scénarios d'itération : `RG_ONLY=tour optimal : suivi|IA|chrono optimal`.
- Critère de sortie : scénario vert ; scénarios IA existants inchangés ; 0 allocation dans `GetCommand`.

# Prompt 01 — Référence de la vue et mesures

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reference.md](contrat-reference.md).

- Objectif et périmètre : scénario « hôte : vue rejouée identique » et fichier de référence capturé sur le code **inchangé** de `src/RacingGame.Host` ; masque constitué par deux passages ; mesures du contrat. Aucune modification de `src/RacingGame.Host`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereClientSessions.cs` (`Drive`, `Options`, `SteppedHost`, `RunBase`), `FrontiereClientScenarios.cs` (`ProbeScript.Rain`), `OiseauxHoteScenarios.cs` (`HostRun`, `HostBirdDensity.Normal`), `ControlsHostScenarios.cs` (mesure d'allocation), `src/RacingGame.Host.Contract/FrameView.cs` (champs de premier niveau), `src/RacingGame.Physics.Headless/Program.cs` (enregistrement).
- Le scénario se lance deux fois de suite sans écart hors masque ; un masque de plus de 5 champs = s'arrêter et rapporter la liste (`Bloqué (échec : masque trop large)`).
- Scénarios d'itération : `RG_ONLY=hôte : vue rejouée identique|frontière : champs consommés`.
- Critère de sortie : référence commitée ; Acquis : champs masqués et raison, `Tick` moyen et p99 (µs), allocations par `Tick`, octets par appel de `RefreshSamples`.

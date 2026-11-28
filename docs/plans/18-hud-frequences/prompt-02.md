# Prompt 02 — Instrumentation des threads

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif : poser un `Tick()` par itération à chaque ligne du contrat, sauf physique et lots qui réutilisent `RealtimeLoopMetrics`. Exposer le registre via `ControlsHost`, comme `LoopMetrics` (l.71).
- Fichiers de départ : `ForceFeedbackRuntime.cs` (`Tick`, ~l.191), `DirectInputWheelService.cs` (`Run`), `AudioRuntime.cs` (`Update`), `FmodCoreAudioBackend.cs` (callback DSP), `RacingGameRoot.cs` (`_Process`).
- Le plan 10 modifie `ForceFeedbackRuntime` et `ControlsHost` : relire leur état courant, ne pas changer leurs signatures. Le tick du callback DSP n'alloue ni ne verrouille.
- Scénario « Fréquences : instrumentation » : boucle réelle à 1 000 Hz, sortie FFB simulée, 1 s → FFB envoyé 1 000 Hz ± 3 % ; télémétrie FFB identique au bit près avec et sans lecteur du registre.
- Scénarios d'itération : `RG_ONLY=Fréquences|temps réel` ; fin de prompt : headless complet.
- Critère de sortie : calcul moyen de `FfbRealtimeCadenceBenchmark` inchangé à ± 2 %.

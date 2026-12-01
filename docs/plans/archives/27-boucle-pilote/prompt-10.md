# Prompt 10 — Zéro allocation sur les threads réels

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-allocations.md](contrat-allocations.md).

- **Objectif et périmètre** : section « Corrections » du contrat :
  - `DeviceSampleBank` ;
  - corrections à la source des allocations relevées dans « Acquis » du prompt 09 ;
  - mode de latence du GC.
- **Fichiers de départ** :
  - `src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs` : `Publication` l.38-39, `ReadDevices` ~l.84, `Poll` l.394-398, `PublishSample` l.401-407 ;
  - `src/RacingGame.Controls/ControlDevices.cs` : `DeviceSample` l.40 ; consommateurs de `Values` : `CommandGates.cs` l.52 et l.95, `SimulatedControlBackend.cs` l.37-38 ;
  - `src/RacingGame.Controls/ForceFeedbackRuntime.cs` : `Tick` ~l.143-214 ;
  - `src/RacingGame.Host/GameHost.Compose.cs` : `Start` ~l.114 ; `GameHost.cs` : `Dispose` l.222-243.
- **Contraintes :**
  - Ne pas modifier les scénarios « temps réel : … » du prompt 09 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
  - Comportement FFB identique : scénarios FFB et runtime intouchables.
- **Scénarios d'itération** : `RG_ONLY=temps réel :|contrôles : banque|runtime DirectInput|traitement|CommandMapping|Controls` ; fin de prompt : headless complet.
- **Critère de sortie** : les trois scénarios du prompt 09 et la banque sont verts.

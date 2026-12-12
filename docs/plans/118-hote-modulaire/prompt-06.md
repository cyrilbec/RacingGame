# Prompt 06 — RefreshSamples sans allocation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reference.md](contrat-reference.md).

- Objectif et périmètre : `ControlsService.RefreshSamples` ne crée plus de dictionnaire, liste ni tableau par appel tant que la liste des périphériques ne change pas (réserves préallouées réutilisées, comme `DeviceSampleBank`) ; le scénario « 0 octet par Tick » de `ControlsHostScenarios` couvre désormais `RefreshSamples` (périphériques simulés présents) ; l'écart connu disparaît de `docs/ARCHITECTURE.md`.
- Fichiers de départ : `src/RacingGame.Host/ControlsService.cs` (`RefreshSamples`), `src/RacingGame.Controls/DeviceSampleBank.cs` (`Read`, `Device`), `src/RacingGame.Physics.Headless/ControlsHostScenarios.cs` (mesure d'allocation), `docs/ARCHITECTURE.md` (grep `RefreshSamples`).
- Contraintes : mêmes relevés de commandes (scénarios de contrôles inchangés) ; référence intouchable.
- Scénarios d'itération : `RG_ONLY=ControlsHost|Controls|Options|hôte : vue rejouée identique`.
- Critère de sortie : 0 octet par appel mesuré ; scénarios verts ; Acquis : octets avant et après.

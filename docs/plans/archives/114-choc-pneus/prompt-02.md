# Prompt 02 — Hystérésis des barrières de pneus

Modèle : Sonnet, thinking high (égalité au bit du chemin actuel, passivité, zéro allocation)

Contrats à lire : [contrat-hysteresis.md](contrat-hysteresis.md).

- Objectif et périmètre : ajouter le champ de profil `unloadEnergyFraction` et le modèle d'hystérésis du contrat ; sans le champ, comportement et format d'état identiques au bit. Pas de changement de données (`content/`), ni du générateur.
- Ordre imposé : 1) écrire `TireBarrierHysteresisScenarios.cs` (trois scénarios du contrat) ; 2) relever l'empreinte de `TireBarrierHysteresisLegacy` sur le code actuel et l'inscrire en constante ; 3) modifier le code ; 4) faire passer les trois scénarios.
- Fichiers de départ : `src/RacingGame.Physics/Track/TireBarrierDefinition.cs` (constructeur 25-47, `ForceNewtons` 49-56, `EnergyJoules` 59-70, `AverageForceNewtons` 72-74) ; `src/RacingGame.Session/PhysicsSession.TireBarriers.cs` (`ConfigureTireBarriers` 19-28, `AdvanceTireBarriers` 30-72, `TireBarrierState` 123-135) ; `src/RacingGame.Session/TireBarrierManifest.cs` (lecture du profil ~46, construction ~88-104) ; enregistrement des scénarios comme `TireBarrierScenarios.cs`.
- Ne pas modifier `TireBarrierScenarios.cs`, `ChocPneusScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=TireBarrier|ChocPneus` (`ChocPneus` peut encore échouer : données non recalibrées).
- Critère de sortie : `TireBarrierHysteresisCases`, `TireBarrierHysteresisPassive`, `TireBarrierHysteresisLegacy` et `TireBarrierScenarios` verts ; aucune allocation dans le pas ; Acquis : signature de `HysteresisAverageForceNewtons`, nom du champ JSON, taille d'état.

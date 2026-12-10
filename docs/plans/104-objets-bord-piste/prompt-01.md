# Prompt 01 — État des lieux et expérience

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-experience.md](contrat-experience.md).

- Objectif : produire une expérience reproductible qui départage les choix de contact souple et de simulation partagée selon le contrat ; identifier le coût et les risques avant d'écrire le plan de réalisation.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Chassis.cs` (AdvanceChassis, ResolveChassisContacts), `src/RacingGame.Physics/Track/StageCollisionQuery.cs` (Sample, sweep), `src/RacingGame.Session/CarContactSolver.cs` (Resolve), `src/RacingGame.Session/PhysicsSession.cs`, `src/RacingGame.Session/StagePackage.cs`, `src/RacingGame.Host.Contract/SceneInfo.cs`, `src/clients/RacingGame.Client.Godot/Track/TracksideField.cs`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingTrackside.cpp`.
- Commencer par un inventaire automatique en lecture seule de tous les circuits et par les mesures de référence. Ajouter des scénarios headless significatifs avant le prototype ; vérifier qu'ils détectent l'absence du nouveau comportement.
- Limiter l'expérience à un circuit pilote et à des données synthétiques ; ne pas modifier les seuils ni les scénarios existants. Isoler ou retirer le prototype ; conserver les mesures et la méthode dans un document du plan.
- Scénarios d'itération : ceux ajoutés pour l'expérience et les fragments proposés par `tools/rg-only-from-diff.ps1`. Banc obligatoire selon AGENTS.md ; indiquer si la machine ne permet pas une mesure au repos.
- Critère de sortie : inventaire complet, résultats des scénarios et bancs du contrat, limites et question de conception explicites. Si une mesure indispensable est impossible, déclarer Bloqué avec sa cause.
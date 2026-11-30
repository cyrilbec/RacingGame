# Prompt 16 — Client factice et verrou strict

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md), [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : rendre la règle stricte pour `Physics`, `Session`, `Frontend` et prouver qu'un client qui n'utilise que `RacingGame.Host` suffit à afficher une session. `Controls`, `ForceFeedback`, `Audio` restent sous cliquet jusqu'au plan 23.
  - « frontière : accès directs » : tout jeton `RacingGame.Physics`, `RacingGame.Session`, `RacingGame.Frontend` dans le client échoue, même listé ; `frontiere-acces.txt` ne garde que ses lignes `Controls`, `ForceFeedback`, `Audio`.
  - Retirer de `RacingGame.Client.csproj` les `ProjectReference` à `Physics`, `Session`, `Frontend` ; « frontière : références du client » attend exactement `Host`, `Controls`, `Controls.DirectInput`, `ForceFeedback`, `Audio`, `Audio.Fmod`.
  - « frontière : surface de l'hôte » (réflexion, signatures publiques : champ, propriété, paramètre, retour, base, interface) : exception unique `ControlsService` et `GameHost.Controls`, raison « plan 23 » ; corriger le reste (`internal` ou DTO jumeau).
  - `ProbeClient` (`src/RacingGame.Physics.Headless/ProbeClient.cs`, une vingtaine de lignes par domaine, espace de noms `RacingGame.Host` seul, source contrôlée avec tous les jetons du contrat) : véhicule depuis `SessionInfo`, 10 s en pluie avec dégâts, lit `FrameView`, `HostBuffers`, événements, `HostSettings`.
  - « frontière : champs consommés » : selon le contrat ; recherche du chemin depuis le bloc (`Body.Position`, `Wheels.Hub`), jamais du nom seul. Champ jamais écrit ou jamais lu : le retirer ou compléter l'hôte ; pas d'exception sans raison écrite au contrat.
  - « frontière : client factice » : session de 10 s (pluie progressive, collision, reset), `ProbeClient` appliqué chaque image, 0 octet par `Tick` et par lecture.
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, `GameHostScenarios.cs` (modèle de session pilotée, `DirectoryContentStore`, `NullAudioBackend`), `src/RacingGame.Host/FrameView*.cs`, `src/RacingGame.Client/RacingGame.Client.csproj`.
- Le retrait des références modifie, dans le même changement, le graphe attendu du client (`ArchitectureScenarios`, méthode `Graph`) et le tableau des modules de `docs/ARCHITECTURE.md` ; rien d'autre dans `ArchitectureScenarios`.
- Scénarios intouchables : ne pas modifier `FrameViewScenarios`, `SolverFingerprintScenarios` ni leurs seuils ; un échec = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=frontière|architecture` ; fin de prompt : headless complet, build client.
- Critère de sortie : les cinq scénarios « frontière : … » passent, client sans référence à `Physics`, `Session`, `Frontend`, empreinte inchangée.

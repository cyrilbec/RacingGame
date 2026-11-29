# Prompt 18 — Client factice et verrou strict

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md), [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : transformer le cliquet en règle stricte et prouver qu'un client qui n'utilise que `RacingGame.Host` suffit.
  - Supprimer `frontiere-acces.txt` ; « frontière : accès directs » n'accepte plus aucune violation.
  - « frontière : surface de l'hôte » : par réflexion sur l'assembly `RacingGame.Host`, aucun type public n'a, dans une signature publique (champ, propriété, paramètre, retour, base, interface), de type défini dans `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`. Corriger ce que le scénario relève (passer `internal` ou créer le DTO jumeau).
  - `ProbeClient` (`src/RacingGame.Physics.Headless/ProbeClient.cs`) : une vingtaine de lignes par domaine, n'utilise que l'espace de noms `RacingGame.Host` (le scénario lit son code source avec les mêmes jetons interdits que le client) ; il construit le véhicule depuis `SessionInfo`, joue 10 s en pluie et avec dégâts, lit `FrameView`, `HostBuffers`, événements, état de `HostControls`.
  - « frontière : champs consommés » : chaque champ feuille de `FrameView` (réflexion récursive) est ≠ 0 au moins une fois dans la session du `ProbeClient` (sauf champs listés « exceptions » dans le contrat) et son nom est lu par un fichier de `src/RacingGame.Client` (recherche du nom de champ, hors `FrameView*.cs` côté hôte). Un champ jamais écrit ou jamais lu : le retirer ou compléter l'hôte ; ne pas ajouter d'exception sans raison écrite au contrat.
  - « frontière : client factice » : pilote une session de 10 s (pluie progressive, collision pour les dégâts, reset), applique `ProbeClient` chaque image, vérifie 0 octet alloué par `Tick` et par lecture.
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, `GameHostScenarios.cs` (modèle de session pilotée, `DirectoryContentStore`, `NullAudioBackend`), `src/RacingGame.Host/FrameView*.cs`.
- Scénarios intouchables : ne pas modifier `ArchitectureScenarios`, `FrameViewScenarios`, `SolverFingerprintScenarios` ni leurs seuils ; un échec = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=frontière` ; fin de prompt : headless complet.
- Critère de sortie : les cinq scénarios « frontière : … » passent, `frontiere-acces.txt` supprimé, empreinte inchangée.

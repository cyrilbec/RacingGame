# Prompt 04 — Documentation, contrat d'adaptateur, étude versionnée

Modèle : Haiku, thinking low

- Objectif :
  - `docs/ARCHITECTURE.md`, « Frontière client » : règle « une règle de présentation n'est codée qu'une fois, dans le cœur ; les clients et l'import appliquent » avec ses deux contrôles (« client Unreal sans règle », « champs consommés (Unreal) ») ; « Chemins de présentation » : les publieurs sous `IFramePublisher` ; tableau des modules : `Frontend` porte les descriptions de scène.
  - `docs/portage-moteur.md` : section « Contrat d'adaptateur » : liste des vues à appliquer (nom, données, fréquence), descriptions à instancier (piste, véhicule), textures de `HostBuffers`, shaders à porter, interrupteurs d'effets ; liste de contrôle pour un troisième moteur ; version d'API à jour.
  - `src/RacingGame.Host/README.md` : tableau d'historique des versions d'API C et de `FrameView` (v13 → v16 avec leurs plans : 68, 69, 71), en remplacement des mentions périmées.
  - `tools/check_plans.py` (~271) : ignorer aussi `etudes` ; puis versionner `docs/plans/etudes/clients-affichage-seuls.html` (copie depuis l'arbre principal, `C:\Projets\RacingGame\docs\plans\etudes\`).
- Vérification : `python -I tools/check_plans.py` sans erreur ; `RG_ONLY=architecture`.
- Critère de sortie : documents à jour, contrôle des plans vert, étude suivie par git.

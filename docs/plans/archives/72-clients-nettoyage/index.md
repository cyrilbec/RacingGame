# Chantier « clients-nettoyage » — index

Orchestrateur : Haiku, thinking low

Objectif : contrôles qui empêchent une règle de revenir dans Unreal ou l'import, parité mesurée par champ, publieurs unifiés sous `IFramePublisher`, contrat d'adaptateur documenté pour un troisième moteur.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 72-clients-nettoyage

## Règles communes

- Démarre après l'intégration des plans 68 à 71 dans la branche de campagne (rebase au prompt 01).
- Aucune fonctionnalité ni champ nouveau ; un comportement qui change est un échec.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; banc, suite complète et `verify-quick.ps1 -Client all` au prompt 05.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71.
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; le plan 70 n'en change pas.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 72 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION`, `FrameView.CurrentVersion`) se vérifie sur elle.
- Une seule instance d'Unreal à la fois dans toute la campagne : les prompts Unreal des plans 69, 70 et 71 ne tournent jamais en parallèle entre eux.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.
## Contrats figés

- [contrat-controles.md](contrat-controles.md) : jetons interdits côté Unreal et Python, contrôle des champs lus par Unreal.

## Acquis

- Prompt 01 : « frontière : client Unreal sans règle » (`FrontiereUnrealScenarios.cs`) ; 61 occurrences de jetons dans Unreal et 10 lignes de noms de fichiers dans `tools/unreal` avant le plan 69 (`bd751a8d^`). Dettes résorbées par la vue : hachage et constantes de placement de l'herbe (`grass.hash` et constantes de la description, `ARacingGrass::SetPlacement`), libellés FFB (`rg_session_info.ffb_status_labels`, 216 octets), `materials.json`, `road_materials.json` et `species.json` (`multilayerMaterials`, `roadMaterials`, `speciesFoliage` de la description) ; peluche déjà lue dans la description (`rg_scene.keychain`) ; `soil.match` : rôle `soilLook` de la description.

- Prompt 02 : « frontière : champs consommés (Unreal) » (311 champs feuilles, chemin entier ou variable du type du niveau, commentaires retirés) ; 41 champs non lus au premier relevé (hors rendu : régime, ciel, caméra libre, gains du film d'eau, billes…), tous lus par `rg.ViewReadout` ; `UnrealNotRead` vide (la limite de 15 entrées n'est donc pas en jeu). Godot : l'alias d'une variable ne vaut que dans les fichiers de sa classe partielle (« champs consommés » durci, aucune assertion retirée).

- Prompt 03 : `TyresPublisher`, `WeatherPublisher` (`Sources` : chronologie, eau, route, compose, vent), `SprayPublisher` et `OpponentPublisher` (Fill puis PublishExtras) sous `IFramePublisher` ; un seul point d'appel dans `Tick` (boucle sur `_framePublishers`, refaite à la composition) ; `FrameContext` porte le véhicule interpolé (`Player`), `AdvancedSeconds` et `StepSeconds`. Les adversaires publient leurs extras juste après la météo (avant surface et effets, qui ne les lisent pas) ; ordre des écritures par champ inchangé. Non exécuté : « frontière : équivalence » et banc (mode rapide).

- Prompt 04 : `ARCHITECTURE.md` (règle, deux contrôles, publieurs, descriptions), section « Contrat d'adaptateur » de `portage-moteur.md` (API 18, FrameView 14), tableau d'historique des versions du README de l'hôte (14 à 18), `contrat-client.md` complété ; `check_plans.py` ignorait déjà `etudes` et l'étude `clients-affichage-seuls.html` est déjà suivie par git sur la branche de campagne. `check_docs.py` : mêmes 2 erreurs qu'avant (préexistantes : titre « Complément Unreal (plan 71) », `keychain.json` du README d'Unreal).

- Prompt 05 (mode rapide, plan non archivé) : cinq builds Release sans erreur, `py_compile`, `check_plans.py` sans erreur. Non vérifié : aucun scénario (dont les deux contrôles Unreal, « équivalence » des publieurs, `contrat d'hôte : aucune exception sans plan` qui reste en échec tant que les 50 `ZeroAllowed` existent), ni suite, ni banc (hôte modifié : banc obligatoire), ni `verify-quick`, ni Godot, ni Unreal (C++ non compilé : `RacingGrass`, `RacingHud`, `RacingViewReadout`), ni `import_content.py` dans l'éditeur ; `prepare.ps1` non lancé. Table `UnrealNotRead` : vide. Reste : `vehicle_glb` (`import_content.py`) lit encore le fichier de scène du modèle pour trouver le GLB.

## Prompts

- [Prompt 01 — Scénario « client Unreal sans règle »](prompt-01.md) — Fait
- [Prompt 02 — Champs consommés par Unreal](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Publieurs existants sous IFramePublisher](prompt-03.md) — Fait — dépend de 01
- [Prompt 04 — Documentation, contrat d'adaptateur, étude versionnée](prompt-04.md) — Fait — dépend de 02, 03
- [Prompt 05 — Finalisation](prompt-05.md) — Fait — dépend de 04

# Chantier « client-reference » — index

Orchestrateur : Haiku, thinking low

Objectif : prouver qu'un troisième moteur se branche sans toucher à l'hôte : un client de référence minimal (Python, `ctypes`, en-têtes `rg_*.h` seuls) joue Imola 10 s, une partie sous la pluie et un rejeu par l'API C seule, sans fichier du jeu, sans règle, sans matériau classé ; chaque manque devient un champ additif de l'hôte.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 76-client-reference

## Règles communes

- Démarre après l'intégration des plans 71 et 73 (idéalement 74 et 75) dans la branche de campagne, avant le plan 72 (rebase au prompt 01). Python 3 et MSVC sont nécessaires (DLL NativeAOT).
- Le client de référence n'appelle que des exports `rg_*` et ne lit que les en-têtes ; une donnée manquante s'ajoute à l'hôte, jamais au client, en champ additif. Export nouveau : `Bloqué (décision : export …)`, question ouverte du compte rendu, jamais créé ici.
- Une seule version d'API et de `FrameView` est prise par ce plan, au premier comblement qui change une disposition ; inscrite dans « Acquis ». Aucun test Godot ni Unreal ; audio FMOD, volant et retour de force hors périmètre.
- Les scénarios du prompt 03 ne sont pas affaiblis ; ils restent rouges jusqu'aux prompts 05 (API seule) et 08 (besoins).
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète, banc de l'hôte (si modifié) et `verify-quick.ps1 -HeadlessOnly` au prompt 09 seulement.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 73 après 71 ; 74 et 75 après 73 ; 76 après 71 et 73 (idéalement 74 et 75) ; 72 en dernier (il contrôle aussi le client de référence).
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; les plans 70, 72 et 73 n'en changent pas. Le plan 76 n'en réserve pas d'avance : s'il ajoute un champ, il prend la suivante libre (v17 attendue, à vérifier sur la branche) une seule fois.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 76 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION`, `FrameView.CurrentVersion`) se vérifie sur elle.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Contrats figés

- [contrat-besoins.md](contrat-besoins.md) : format de `besoins.json`, familles à couvrir, états d'un besoin.
- [contrat-regles.md](contrat-regles.md) : règles du client de référence, quatre scénarios, règles de comblement d'un manque.
- [contrat-manques.md](contrat-manques.md) : liste mesurée des manques, lots (écrite au prompt 06).
- [contrat-preuves.md](contrat-preuves.md) : preuves par critère et « Essai final ».

## Acquis

- Prompt 01 : 74 besoins (14 familles), ignores [materiel]/[diag] ; manques déclarés : relief lointain (far_height.bin), bibliothèque de végétation (assets.json, species.json) ; besoins plan 74 : aspect des matériaux, ciel ; plan 75 : dégâts des adversaires ; docs/contrat-client.md écrit.
- Prompt 02 : rg_binding.py (96 structures, 33 exports, 91 tailles et offsets égaux aux static_assert, vérifié en analyse seule) ; run.ps1 (production DLL si périmée, durée non mesurée : pas de production lancée) ; scénario liaison C écrit, non lancé.
- Prompt 03 : scénarios couverture des vues, API seule, besoins couverts écrits (non lancés) ; couverture : 0 chemin non classé sur 75 besoins (vérifié par introspection, sans DLL) ; décision : la partie jouée va jusqu'à 31 s simulées quand le rejeu est demandé (l'hôte n'enregistre un essai qu'à partir de 30 s).
- Prompt 04 : lectures génériques (chemins pointés, tableaux, textes, verdicts qualitatifs) pour frame, session_info, vehicle_visual et exports de réglage ; partie non lancée (aucun test), nombre de besoins absents inconnu.
- Prompt 05 : rg_tampons.py : route et textures, traces, repère, eau de vitre, descriptions JSON, événements, commandes (focus, touche, souris, action de page) ; exports de modèle exemptés [modele] (set_anchors, set_body_bounds, set_wiper_geometry, set_windscreen, set_tire_geometry : valeurs mesurées sur le modèle du moteur, aucune dans la description) ; besoin ajouté commandes.page-tableau ; non lancé.
- Prompt 06 : parties pluie (3 adversaires, id résolu par rg_session_resolve) et rejeu (pas fixe 1/60, offline_step et replay_cameras) écrites, non lancées ; manques : 1 (rejeu.fichier, lot 07 : champ session_info last_replay_path), 0 question ouverte, 5 propres au moteur ou plan (74 : aspect, ciel ; 75 : dégâts adversaires ; relief lointain et bibliothèque de végétation reclassés [modele], besoins retirés) ; la partie sec va à 31 s quand le rejeu est joué.
- Prompt 07 : version d'API prise : 18 (v17 : plan 71) ; FrameView.CurrentVersion inchangé (13) ; champ ajouté en fin de rg_session_info : last_replay_path (rg_session_info 200 -> 208 octets), écrit par GameHost.Compose, lu par le client de référence (rejeu.fichier passe de manque à lu) ; scénarios existants touchés : seulement les constantes de version (17 -> 18) dans NativeHostScenarios ; aucune entrée [contrat] (la table de FrontiereClientScenarios ne porte que les feuilles de FrameView) ; non lancé. Essai en jeu : Unreal se reconstruit sur le nouvel en-tête ; Godot inchangé.
- Prompt 08 : lot 08 vide (aucune ligne dans contrat-manques.md) : fait sans changement ; version d'API 18 déjà prise au prompt 07.
- Prompt 09 : mode rapide : build Release du harnais et du projet natif, build Debug du client Godot (0 erreur), check_docs et check_plans sans erreur ; aucune suite, aucun banc (l'hôte a changé : rg_session_info.last_replay_path, à bancer), aucun scénario lancé ; plan non archivé (preuves non exécutées).

## Prompts

- [Prompt 01 — Inventaire des besoins et contrat client](prompt-01.md) — Fait
- [Prompt 02 — Liaison C : ctypes depuis les en-têtes](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Scénarios « client de référence » (en échec) et squelette](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Client : lectures de l'image et de la session](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Client : route, traces, pare-brise, contenu, événements, commandes](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Client : parties pluie et rejeu, inventaire des manques](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Comblement, lot 1](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 08 — Comblement, lot 2](prompt-08.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 09 — Finalisation](prompt-09.md) — Fait — dépend de 08

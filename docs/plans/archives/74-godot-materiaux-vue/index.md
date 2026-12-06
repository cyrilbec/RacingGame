# Chantier « godot-materiaux-vue » — index

Orchestrateur : Haiku, thinking low

Objectif : Godot et Unreal lisent les mêmes rôles et valeurs de matériaux par la description de scène de l'hôte ; Godot ne relit plus `materials_look.json` hors liste justifiée, Unreal applique les mêmes rôles, écart de classification nul sur Imola, Sebring et Road Atlanta.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 74-godot-materiaux-vue

## Règles communes

- Démarre après l'intégration du plan 71 dans la branche de campagne (rebase au prompt 01) ; dépend du plan 69 (intégré) ; aucune version d'API (v14, v15, v16 réservées) : champs ajoutés au JSON de description version 1, un export natif nouveau serait une question ouverte, jamais une version réservée.
- L'hôte classe, Godot et Unreal appliquent : une donnée manquante est un `Bloqué (contrat : …)`, jamais une règle recopiée dans un client. Valeurs et classement identiques à ceux de Godot avant le plan.
- Les scénarios du prompt 02 restent rouges jusqu'à leur lot (B, B2, D : prompts 03 à 06 ; A : 07 et 08 ; C : 09 et 10) ; aucun scénario ni liste en dur n'est modifié, seules les tables `RenduGodotPur` (prompt 02) et `UnrealNotRead` (prompts 09 et 10) peuvent l'être.
- Aucun test Godot ni Unreal : build du client Godot et `python -I -m py_compile` ; les essais en jeu vont dans « Essai final » de [contrat-preuves.md](contrat-preuves.md).
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète et `verify-quick.ps1 -HeadlessOnly` au prompt 11 seulement. Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71 ; 73 après 71 et 72 ; 74 après 71 (parallélisable avec 72 et 73 : fichiers distincts, hors `Program.cs` et les scripts `tools/unreal/*.py` que 72 contrôle sans les réécrire).
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; les plans 70, 72, 73 et 74 n'en changent pas.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 74 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION` 16) se vérifie sur elle.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.

## Contrats figés

- [contrat-regles.md](contrat-regles.md) : classes P, V, R, D, O, grille de décision, spécification des scénarios A, B, B2, C et D.
- [contrat-inventaire.md](contrat-inventaire.md) : clés de `materials_look.json` lues par Godot, classe, lot et équivalent Unreal (mesuré au prompt 01).
- [contrat-description.md](contrat-description.md) : types Frontend et Host, clés JSON `roles` et `values`, règles de classement et bornes.
- [contrat-preuves.md](contrat-preuves.md) : preuves par critère et « Essai final ».

## Acquis

- Prompt 01 : inventaire mesuré : P 11 (lots 03 et 04), V 12 (lots 05 et 06), R 1 (`vegetation.haut`), D 3, O 2 ; nœuds nommés avec `.` : le client teste le nom du GLB ou sa forme assainie.
- Prompt 02 : scénarios A, B, B2, C, D écrits sans être lancés (listes et valeurs en dur relevées par script jetable ; FrontiereMateriauxScenarios.cs, FrontiereMateriauxAttendus.cs, NativeHostScenarios.Roles.cs)
- Prompt 03 : StageRoles (lot 03) publié : Frontend, copie Host, JSON ; non lancé
- Prompt 04 : rôles du lot 04 publiés, GlbInfo.MeshNodeNames ; non lancé
- Prompt 05 : StageValues (lot 05) publié ; non lancé
- Prompt 06 : StageValues (lot 06) publié, positions et inclinaisons en ISO ; non lancé
- Prompt 07 : Godot applique les rôles de la description (ensembles de noms ; nœuds testés aussi sous leur forme assainie) ; build du client vert, pas d'essai en jeu
- Prompt 08 : Godot applique les valeurs de la description ; seule lecture restante de materials_look.json : vegetation.haut (RenduGodotPur) ; build vert, pas d'essai en jeu
- Prompt 09 : Unreal : rôles soilLook, road et hiddenNodes appliqués (rg_ground_import.classify, import_content.build_map) ; les autres consignés et déclarés [moteur] (UnrealNotRead) ; py_compile vert, Unreal non lancé
- Prompt 10 : Unreal : values.multilayer appliqué (surcharges_multicouche) ; autres valeurs consignées et déclarées [moteur] ; py_compile vert, Unreal non lancé
- Prompt 11 : finalisation en mode rapide : docs mises à jour, builds Headless et client Godot verts, check_plans sans erreur ; suite headless, verify-quick, Godot et Unreal NON lancés ; plan non archivé (essai en jeu attendu)

## Prompts

- [Prompt 01 — Inventaire mesuré des clés lues par Godot](prompt-01.md) — Fait
- [Prompt 02 — Scénarios « rôles et valeurs » (en échec)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Publier les rôles par matériau (lot 03)](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Publier les rôles de mur, de traînée, d'ouvrage et de nœud (lot 04)](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Publier les valeurs de sol, d'herbe, de mur et de qualité (lot 05)](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Publier les valeurs de route, de dalle, d'eau, de lumière et de végétation (lot 06)](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Godot lit les rôles de la description (lots 03 et 04)](prompt-07.md) — Fait — dépend de 04 — vague 1, parallélisable avec 09 — essai en jeu
- [Prompt 08 — Godot lit les valeurs de la description (lots 05 et 06)](prompt-08.md) — Fait — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Unreal lit les rôles de la description (lots 03 et 04)](prompt-09.md) — Fait — dépend de 04 — vague 1, parallélisable avec 07 — essai en jeu
- [Prompt 10 — Unreal lit les valeurs de la description (lots 05 et 06)](prompt-10.md) — Fait — dépend de 06, 09 — essai en jeu
- [Prompt 11 — Finalisation](prompt-11.md) — Fait — dépend de 08, 10

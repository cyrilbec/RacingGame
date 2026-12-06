# Chantier « godot-vue-commune » — index

Orchestrateur : Haiku, thinking low

Objectif : Godot et Unreal lisent la même vue (`FrameView`, `SessionInfo`, commandes de `RacingGame.Host`) ; toutes les exceptions transitoires de « frontière : champs consommés » disparaissent, un scénario échoue si l'une subsiste.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 73-godot-vue-commune

## Règles communes

- Démarre après l'intégration du plan 71 dans la branche de campagne (rebase au prompt 01) ; aucune version d'API nouvelle, aucun champ ajouté ni retiré : une donnée manquante est un `Bloqué (contrat : …)`, jamais un calcul dans Godot.
- Godot applique ce que la vue publie et ne calcule pas ; les valeurs affichées restent identiques (les scénarios « équivalence » de l'hôte les garantissent). Aucun test Godot : build du client seulement (`dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q`) ; les essais en jeu vont dans « Essai final » du [contrat-preuves.md](contrat-preuves.md).
- Les scénarios A, B et C du prompt 02 restent rouges jusqu'au dernier lot ; chaque lot vérifie que ses champs ont disparu de leur liste. Aucun scénario ni seuil existant n'est modifié ; seules les entrées de tables du lot sont retirées de `FrontiereClientScenarios.cs`.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète et `verify-quick.ps1 -HeadlessOnly` au prompt 08 seulement.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 73 après 71 ; 74, 75 et 76 après 71 et 73 ; 77 après 71, 73, 74, 75 et 76 ; 72 en dernier, après 71, 73, 74, 75, 76 et 77 (il contrôle les règles en double dans Unreal et Python).
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; les plans 70, 72 et 73 n'en changent pas.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 73 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION` 16) se vérifie sur elle.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.

## Contrats figés

- [contrat-regles.md](contrat-regles.md) : classes d'exception, grille de décision, spécification des scénarios A, B et C.
- [contrat-inventaire.md](contrat-inventaire.md) : liste mesurée des exceptions et des lectures hors vue, lot de chaque entrée (écrit au prompt 01).
- [contrat-preuves.md](contrat-preuves.md) : preuves par critère et « Essai final ».

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Inventaire mesuré des exceptions](prompt-01.md) — À faire
- [Prompt 02 — Scénarios « aucune exception transitoire » (en échec)](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Rétroviseurs et mouvements de vue](prompt-03.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 04 — Porte-clés](prompt-04.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 05 — Extras des adversaires](prompt-05.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 06 — Lot résiduel 1](prompt-06.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 07 — Lot résiduel 2](prompt-07.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 03, 04, 05, 06, 07

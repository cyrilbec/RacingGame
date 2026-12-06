# Chantier « degats-vue-commune » — index

Orchestrateur : Haiku, thinking low

Objectif : les deux clients lisent le bloc `Damage` de `FrameView` (aucun champ publié et lu par personne) ; les dégâts des adversaires sont constatés et gardés ; tout retrait ou changement de disposition reste une décision de l'utilisateur.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 75-degats-vue-commune

## Règles communes

- Démarre après l'intégration des plans 71 et 73 dans la branche de campagne (rebase au prompt 01) ; aucune version d'API (v14, v15, v16 réservées), aucun champ ni export ajouté ou retiré, `src/RacingGame.Host`, `Physics`, `Session` intouchés : un besoin d'hôte est un `Bloqué (contrat : …)`.
- Les clients affichent la valeur de la vue, sans règle ni seuil ; une fonction nouvelle de rendu ou une touche nouvelle est un `Bloqué (décision : <champ>)`. Aucun test Godot : build du client seulement (commande du [contrat-preuves.md](contrat-preuves.md)) ; les essais en jeu vont dans « Essai final ».
- Le scénario D reste rouge jusqu'au prompt 04 ; aucun scénario ni seuil existant n'est modifié, seules les entrées `Damage.*` de `FrontiereClientScenarios.cs` sont retirées (prompt 04).
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète et `verify-quick.ps1 -HeadlessOnly` au prompt 06 seulement. Une seule instance d'Unreal à la fois.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Décisions utilisateur (jamais exécutées par le plan)

- U1 : retirer de la vue un champ de `Damage` que le prompt 01 classe en U (version d'API non réservée, `DamageView` 100 octets figée par « host : frameview », empreintes à régénérer). Liste fixée au prompt 01.
- U2 : calculer les dégâts des adversaires dans la session et les publier (`ZoneWeights`, `DetachedMask` dans `OpponentExtraView`) : coût du pas, banc obligatoire, empreinte du solveur, version d'API et export nouveaux. Non engagé ; constat documenté au prompt 05.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle, 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71 ; 73 après 71 et 72 ; 75 après 71 et 73.
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; les plans 70, 72, 73 et 75 n'en changent pas. Un export nouveau est une question ouverte, jamais ajouté ici.
- « Branche de campagne » : la branche d'intégration où les plans de la campagne s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION` 16) se vérifie sur elle.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.

## Contrats figés

- [contrat-regles.md](contrat-regles.md) : issues L, M et U d'un champ, ordre d'arbitrage, scénarios D et E.
- [contrat-inventaire.md](contrat-inventaire.md) : mesure des champs `Damage`, arbitrage, surfaces d'affichage, adversaires, décisions (écrit au prompt 01).
- [contrat-preuves.md](contrat-preuves.md) : preuves par critère et « Essai final ».

## Acquis

- Prompt 01 : inventaire mesuré : sept champs en issue L (relevé en deux lignes dans le panneau de télémétrie des deux clients), aucun en U ; U1 (retrait de champ) et U2 (dégâts adversaires) non engagés. Plan 73 absent de la base : tables rendues internal au prompt 02.
- Prompt 02 : scénarios D (dégâts lus par les deux clients) et E (dégâts des adversaires) écrits et enregistrés, non lancés (mode rapide) ; Leaf, Leaves, IsRead, ReadElsewhere en internal ; pas de UnrealNotRead (plan 72 absent) : lecture Unreal par snake_case sur Source hors Tests.
- Prompt 03 : Godot affiche les sept champs Damage dans le panneau de télémétrie FFB (deux libellés, recomposés seulement à changement) ; build Godot vert ; essai en jeu : choc frontal puis de roue, relevé des sept valeurs.
- Prompt 04 : Unreal lit les sept champs damage dans DrawFfbPanel (même texte que Godot, non compilé) ; entrées Damage.* de ReadElsewhere et constante DamageReason retirées (UnrealNotRead absent : plan 72 non intégré) ; essai en jeu : mêmes valeurs qu'en Godot après le même choc.
- Prompt 05 : section « Adversaires » de docs/degats.md (dégâts non calculés par la session, décision U2) et un point dans « Frontière client » d'ARCHITECTURE.md.
- Prompt 06 : finalisation en mode rapide : builds Godot et Headless sans erreur, check_plans OK, hôte/physique/session inchangés ; suites, verify-quick, Unreal et archivage non faits (à faire après essai).

## Prompts

- [Prompt 01 — Inventaire mesuré et arbitrage des champs Damage](prompt-01.md) — Fait
- [Prompt 02 — Scénarios « dégâts lus par les deux clients » (en échec)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Godot affiche le bloc Damage](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Unreal lit le bloc Damage, exceptions retirées](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Dégâts des adversaires : constat documenté](prompt-05.md) — Fait — dépend de 02
- [Prompt 06 — Finalisation](prompt-06.md) — Fait — dépend de 04, 05

# Chantier « pilote à la limite dans le jeu » — index

Orchestrateur : Haiku, thinking low

Objectif : les IA du jeu et du serveur dédié roulent avec le pilote à la limite sur les 16 couples voiture et circuit du contenu, avec un repli sûr, un niveau de 0 à 100 et la pluie ([contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 143-ia-pilote-limite

## Règles communes

- Worktree `E:\Projets\RacingGame-slot3`, branche `feature/ia-rythme-reel`. Jamais de `git stash`.
- Sans `AiDriver.Limit`, la sortie reste identique au bit. Dans le pas : aucune allocation, aucune entrée-sortie, aucun profil recalculé.
- Un fichier ou un cache périmé, illisible ou d'une autre révision donne un repli et un avertissement, jamais une erreur.
- Changer la sonde, l'optimiseur ou le pilote : suivre le § 4 de `contrat-fichiers.md` (révision, test de garde, régénération).
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `-Only` à chaque prompt, paliers entiers à la finalisation.

## Critère de sortie

- Scénarios H1 à H6, L1 à L9 et B1 de `contrat-scenarios.md`.
- Tableau des 16 couples : temps, écart à l'ancien, cran utilisé. Un couple au cran 1 ou 2 a 10 tours valides, sans mur ni sortie.

## Essai en jeu (non bloquant)

L'utilisateur fait une seule série d'essais après les trois plans d'IA. À prévoir alors :

- Cup à Sebring, sec, 1 IA : niveau 100 proche de la pole réelle, niveaux 80 et 50 plus lents, dans l'ordre.
- IndyCar à Long Beach, 4 IA : départ arrêté sans tête-à-queue ; une IA poussée dans le mur repart.
- Cup à Sebring sous la pluie, 4 IA : elles ralentissent et restent en piste. Contacts entre IA attendus avant le plan 142.

## Contrats figés

- [contrat-fichiers.md](contrat-fichiers.md) : ligne version 2, enveloppe, empreintes, révisions du code, statuts.
- [contrat-parts.md](contrat-parts.md) : `LimitCourse`, parts ρ et μ, niveau, style, pneus froids, pluie.
- [contrat-hors-ligne.md](contrat-hors-ligne.md) : consignes imposées, retour sur la ligne, états, reculs.
- [contrat-generation.md](contrat-generation.md) : outils `--ai-envelopes` et `--ai-limit`, étapes, reprise, tableau.
- [contrat-scenarios.md](contrat-scenarios.md) : scénarios et seuils.

## Acquis

- Prompt 01 : `LearnedLine` version 2 (`Limit`, `LimitVerdict`), `LimitLine.Check`, `LimitFingerprint` (physique, tracé), `LimitRevisions` (1, 1, 1) et test de garde `LimitRevisionTests`.
- Prompt 01 : restent à ajouter l'empreinte d'enveloppe et `LimitEnvelopeProbe` aux sources de `Probe` (prompt 02), `LimitCourse` aux sources de `Pilot` (prompt 03).

- Prompt 02 : `LimitEnvelopeRecord`, `LimitEnvelopeFile`, `LimitFingerprint.Envelope`, `LimitEnvelopeSource` et `--ai-envelopes` ; 9 enveloppes livrées ; sonde déplacée dans `Race.Server`, tables identiques au bit.
- Pilote commun du chantier IndyCar fusionné au commit 911fea1f (révision `Pilot` 2, `HybridPlan` inactif par défaut). Référence de la Cup : 121,956 / 122,516 s. Les réglages IndyCar suivront avant le prompt 08.
- Prompt 02 : plage de masse utilisable 0,98 à 1,01 (freinage de la Cup à 0,97 : 2,17 % d'écart médian).
- Prompt 03 : `LimitCourse` (7 rangées d'adhérence × 5 de freins, 30 à 43 ms à Sebring), `LimitProfile` avec `grip`, `LimitLevel` (`ShareForGap`, `WithError`, `Approach`), `DriverStyle.NextLapGap`.
- Prompt 03 : `LimitControl.DriverShare` (ρ) et `TrackGrip` (μ), à 1 par défaut et non branchés ; relais inchangés au millième, Cup 121,956 / 122,516 s, IndyCar 73,260 / 74,347 s.
- Prompt 04 : `--ai-limit` relançable (état par couple dans `artifacts/ia-limite`, reprise à la génération, `--import`, `--report <fichier.md>`), `LimitFixtures` dans `Harness`, tests longs dans `Reference.Tests/Ia/LimitLongTests.cs`.
- Prompt 04, conditions du jeu (pneus froids, 10 tours valides) : Cup à Sebring 120,784 / 123,008 s, IndyCar à Long Beach 72,373 / 73,908 s.
- Fusion IndyCar faite (910e244c) : réglages `.tune` avec l'hybride (245 kJ par tour).
- Prompt 05 : `LimitControl.Impose`, états `Drive`/`Slide`/`Turn` (demi-tour en plusieurs manœuvres, `TurnReversals`), moteur calé relancé au point mort, `LapRunOptions.Spawn`, `AiDriver.RecoveryCount`, `HybridKilojoules` dans `LimitLine` ; révision `Pilot` 3. H1 à H6 passent (reprise : 26,1 s au plus).
- Prompt 05 : `D_f` = 6 400 m ; Cup 121,351 / 122,309 s, IndyCar 71,822 / 74,133 s. Pilote historique inchangé : `ai-lap` et `contact-race` de `--determinism-report` identiques.
- Pneus de l'IndyCar fusionnés (chauffe réduite, `PhysicsModelRevision` 19) et les deux couples réimportés : Cup 121,351 / 122,309 s, IndyCar 71,787 / 71,873 s (stable sur 10 tours). La ligne historique de l'IndyCar à Road Atlanta est périmée et ne se régénère plus (sortie au tour 4).
- Prompt 06 : `AiLineSource.ResolveLimit`, `LimitPlan` (cours partagé, un `LimitControl` par voiture), `AiRoster` fabrique le pilote à la limite sur circuit bouclé et sec ; cran 2 calculé en 3 à 10 s puis gardé dans `<cache>/<circuit>/<véhicule>.limit.json`.
- Prompt 06 : niveau et style sur ρ par `LimitLevel.ShareForRealGap` ; L1 à L7b passent. T50 / T80 / T100 : Cup 127,413 / 124,140 / 121,398 s, IndyCar 75,365 / 73,051 / 71,853 s.
- Prompt 06 : `PneusFroids` (prompt 05) échoue depuis la correction des pneus de l'IndyCar : à rythme réduit, elle n'atteint pas sa fenêtre. Traité au prompt 07, avec l'hybride des couples sans réglage importé.
- Prompt 07 : code écrit et compilé (pluie, plateau des pneus froids, hybride, grilles du banc), **pas encore validé** (arrêt du PC) : scénarios et banc à 31 IA à lancer avant de le passer à `Fait`.
- Prompt 07 : garde `LimitRevisionTests` (`Pilot`) en échec sur `main`, avant et après la fusion du réglage de course (qui change `LimitControl` quand un décalage est demandé) ; correctif en cours sur `fix/tests-ia-affichage`.
- Prompt 07 : critères fonctionnels tenus (révision `Pilot` 6, `D_f` 10 000 m mesuré, freinage pluie 0,4, L8 et L9 passent, B1 à 0 octet, sortie de mur). Reste B1 « aucun AVERT » à 31 IA : échoue pareil sur `main` (c996688c, session RDP), calcul moyen ~1 ms pour 1 ms de budget. Prompt laissé « À faire » ; le 08 est lancé quand même, le code du pilote étant prêt.
- Prompt 07 : l'import des `.tune` de la Cup ne passe plus la validation (pertes aux nœuds 96 à 99) ; à traiter au prompt 08.
- Prompt 08 : 16 couples traités (`docs/mesures/ia-pilote-limite.md`) : Cup à Sebring affinée à 122,091 s (+0,6 % sur la pole) ; repli historique pour GT3 R à Sebring (perte hors ligne) et IndyCar à Sebring et Daytona (carburant épuisé au 8e des 10 tours) ; Mercedes à Long Beach non validée sous la pluie. `IaLimite` 17/17, `LignesApprises` passe.
- Prompt 08 : ne pas reconstruire avec `--force` un couple déjà validé sans revérifier la pluie (IndyCar Long Beach, bloc précédent rétabli) ; relancer l'outil recrée le fichier de l'IndyCar à Daytona, que `LignesApprises` refuse.
- Prompt 09 : revue faite (`66a14b65`) ; non corrigé : plancher 0,03 rad et marge 0,006 rad non multipliés par μ (contrat-parts § 4), effet au plus +0,03 s par tour.
- Prompt 09 : l'empreinte des lignes historiques ignore désormais son et écran de bord (`9387d9c3`) ; `LignesApprises` ne fait qu'avertir d'une ligne périmée.
- Prompt 07 (abandonné à la clôture) : L8 et L9 passent et 0 octet ; non tenus : banc au repos du 25 décembre 2026 (48/48, 0 octet) : cadence à 31 IA non tenue (`AVERT`), peloton `AiRoster` sec 764 pas/s en série et 940 à 2 travailleurs, pluie 635, pour 1 000 ; 99e centile du lot 1,5 ms (pipeline) et 2,6 ms (avec vue) pour 1 ms ; `PneusFroids` échoue (IndyCar ne se stabilise pas sous 1 °C par tour) ; L2 à 0,0264 pour une borne de 0,025.
- Prompt 10 : clôture demandée par l'utilisateur ; contrôles ciblés seulement ; essais en jeu non faits.

## Prompts

- [Prompt 01 — Ligne version 2, empreintes et révisions](prompt-01.md) — Fait
- [Prompt 02 — Enveloppes livrées, mesurées ou mises en cache](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Profils partagés et parts d'adhérence](prompt-03.md) — Fait — dépend de 01
- [Prompt 04 — Outil de génération relançable, tests longs déplacés](prompt-04.md) — Fait — dépend de 02, 03
- [Prompt 05 — Hors de la ligne : départ, décalage, tête-à-queue, mur](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Dans le jeu : trois crans, niveau et style](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Pluie et banc à 31 IA](prompt-07.md) — Abandonné — dépend de 06 — essai en jeu
- [Prompt 08 — Génération des 16 couples](prompt-08.md) — Fait — dépend de 07 — et de la fusion de `feature/ia-indycar-rythme`, faite hors du plan (ligne « Fusion IndyCar faite » dans Acquis), et de celle de `feature/indycar-chauffe-pneus`
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09

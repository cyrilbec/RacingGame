# Chantier « hote-modulaire » — index

Orchestrateur : Haiku, thinking low

Objectif : chaque fonctionnalité de présentation de l'hôte devient un module `IHostFeature` d'une liste unique ordonnée (`HostFeatures.All`), avec un écrivain unique par bloc de `FrameView`, rien de composé quand elle est éteinte, un budget mesuré et une entrée de registre vérifiée ; `FrameView` identique au bit sur une séquence de référence.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 118-hote-modulaire

## Règles communes

- À lancer avant le plan 117 (contrat et données), qui dépend de ce plan et le vérifie à son prompt 01. Indépendant du plan 116 (affinité de threads).
- Intouchables une fois écrits : `HoteReferenceScenarios.cs`, `testdata/hote-reference.txt` et son masque (prompt 01), `EcrivainUniqueScenarios.cs`, `FonctionnalitesDesactiveesScenarios.cs` ; un écart = `Bloqué (échec : …)`.
- Aucun changement de `FrameView`, de `Host.Contract`, de l'API C, du client Unreal ni du solveur ; 0 octet par `Tick`.
- Validation : exception à `AGENTS.md` ; `RG_ONLY` avec « hôte : vue rejouée identique » à chaque prompt, suite complète, banc et `verify-quick` au dernier.

## Contrats figés

- [contrat-reference.md](contrat-reference.md) : séquence, empreintes par bloc, fichier de référence, masque, mesures initiales.
- [contrat-interface.md](contrat-interface.md) : `IHostFeature`, capacités facultatives, `HostFeatureEntry`, `HostFeatures.All`, pseudo-écrivains.
- [contrat-ecrivains.md](contrat-ecrivains.md) : quatre blocs à écrivain unique, scénario d'écrivain unique, tableau des fonctionnalités éteintes.
- [contrat-registre.md](contrat-registre.md) : budgets par formule, registre, verrou des partiels de `GameHost`.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Référence de la vue et mesures](prompt-01.md) — À faire
- [Prompt 02 — Interface et migration des publieurs de la liste](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Migration des publieurs hors liste](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Écrivain unique par bloc](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Fonctionnalités éteintes non composées](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — RefreshSamples sans allocation](prompt-06.md) — À faire — dépend de 01
- [Prompt 07 — Budgets par module](prompt-07.md) — À faire — dépend de 05, 06
- [Prompt 08 — Registre et verrous](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Revue du diff](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09 — essai en jeu

# Chantier « doc-a-jour » — index

Orchestrateur : Haiku, thinking low

Objectif : une doc vérifiée à chaque validation (`tools/check_docs.py`), corrigée, sans historique, découpée pour la lecture par titre, avec le catalogue des contrôles headless généré.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 32-doc-a-jour

## Règles communes

- Aucun fichier de production modifié. Seuls `docs/`, les README, les `SPECIFICATIONS.md`, `tools/` et le banc headless (prompt 04) bougent.
- `docs/plans/` n'est ni contrôlé ni nettoyé par ce plan.
- Restructuration : aucune valeur ni aucun nom de paramètre perdu (voir `contrat-redaction.md`).
- Validation : exception au règlement de `AGENTS.md`. Les prompts de doc seule (01, 03, 05 à 08) se valident par `python -I tools/check_docs.py` et `check_plans.py`, sans build. Les prompts 02 et 04 lancent `verify-quick -HeadlessOnly`, et le 09 la validation complète.

## Contrats figés

- [contrat-check-docs.md](contrat-check-docs.md) : règles, sorties et exceptions de `check_docs.py`.
- [contrat-derives.md](contrat-derives.md) : dérives relevées sur `main` et leur correction.
- [contrat-redaction.md](contrat-redaction.md) : règles de rédaction et garde-fous de restructuration.
- [contrat-catalogue.md](contrat-catalogue.md) : `RG_LIST`, `CATALOGUE.md`, `headless-catalogue.ps1`.

## Acquis

- Prompt 01 : `tools/check_docs.py` écrit (liens, ancres, chemins, symboles, fichier-ligne, titres historiques, avertissements) ; exceptions dans `tools/check_docs_exceptions.txt` ; 106 erreurs et 105 avertissements à traiter au prompt 02.
- Prompt 02 : check_docs et check_plans à 0 ; `verify-quick -HeadlessOnly` : échecs audio/glb (banks LFS absentes) et budget pare-brise (1,743 ms, seuil 1,5) acceptés par l'utilisateur, non corrigés.
- Prompt 03 : règles de rédaction dans `docs/regles-agents.md` ; historique retiré de force-feedback, Physics README et SPECIFICATIONS GT3 R/Cup ; check_docs 0 erreur, historique restant : README Physics.Headless (prompt 05).
- Prompt 04 : mode liste `RG_LIST=1` du banc, `tools/headless-catalogue.ps1` (-Check, -NoBuild), `CATALOGUE.md` généré (330 libellés), contrôle ajouté dans verify.ps1.
- Prompt 05 : README du banc ramené à 5 744 mots, sections ≤ 800 mots, renvois vers CATALOGUE.md ; 96 valeurs de descriptions retirées, écart accepté par l'utilisateur.
- Prompt 06 : sections et lignes découpées sans réécriture (tableaux en listes, sous-titres `####`) ; CATALOGUE.md découpé par domaine via le générateur ; 0 section > 800 mots dans CATALOGUE.md.
- Prompt 07 : section pare-brise et DashboardLightsEngine déplacées vers le README Host ; nouvelle section Présentation (une ligne par composant).
- Prompt 08 : doublons GT3 R / AMG remplacés par des liens vers la GT3 R (162 → 0 fenêtres communes), nombres conservés à un seul endroit.

## Prompts

- [Prompt 01 — Contrôle des docs (`tools/check_docs.py`)](prompt-01.md) — Fait
- [Prompt 02 — Corriger les dérives et brancher le contrôle](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Règles de rédaction et retrait de l'historique](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Mode liste du banc et catalogue généré](prompt-04.md) — Fait — dépend de 02
- [Prompt 05 — README du banc headless : prose par domaine et catalogue](prompt-05.md) — Fait — dépend de 03, 04
- [Prompt 06 — Découper les grosses sections](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Documenter la présentation dans le README Host](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Texte commun des fiches véhicules](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 08

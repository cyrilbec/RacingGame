# Chantier « relief des surfaces Unreal » — index

Orchestrateur : Haiku, thinking low

Objectif : vibreurs en géométrie issue du profil physique publié, gravier, terre, herbe et murs en relief borné par classe, sous Unreal, sur sebring, daytona, long_beach et road_atlanta ; surcoût ≤ 1,0 ms GPU en Haut à Sebring.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 122-relief-surfaces-unreal

## Règles communes

- Rendu seul : physique et `content/` non modifiés ; `KerbTeethField.TrySample` intouché.
- Amplitudes et profil des dents viennent du cœur (`PresentationConstants`, `rg_content_kerb_heights`) ; aucun littéral de relief dans un client.
- Imola hors périmètre ; pas d'import forcé (`prepare.ps1 -Force`) sans raison constatée.
- Validation : contrôles ciblés de chaque prompt (`AGENTS.md`) ; Unreal : `build.ps1` puis `test.ps1`, captures selon [contrat-mesure.md](contrat-mesure.md).

## Contrats figés

- [contrat-coeur.md](contrat-coeur.md) : constantes de relief, `KerbTeethField.SurfaceHeight`, export `rg_content_kerb_heights`, repère.
- [contrat-reglages.md](contrat-reglages.md) : rangs 37 et 38, forçages, jumeaux `_Kerb`, rapport d'import.
- [contrat-mesure.md](contrat-mesure.md) : vues rasantes, outil de comparaison, tags, seuils.

## Acquis

- Aucun prompt fait : plan clos sans être lancé le 2026-12-14, absorbé par le chantier « réalisme du rendu des circuits » (voir les décisions de [contexte.md](contexte.md)).

## Prompts

- [Prompt 01 — Mesure de référence et outils de capture](prompt-01.md) — Abandonné
- [Prompt 02 — Sondes : déplacement Nanite (S5) et subdivision des vibreurs (S7)](prompt-02.md) — Abandonné — dépend de 01
- [Prompt 03 — Cœur : amplitudes publiées et hauteur brute des dents](prompt-03.md) — Abandonné
- [Prompt 04 — Réglages 37 et 38, forçage et accès côté Unreal](prompt-04.md) — Abandonné — dépend de 03
- [Prompt 05 — Vibreurs : géométrie des dents à l'import et choix au chargement](prompt-05.md) — Abandonné — dépend de 02, 03, 04 — essai en jeu
- [Prompt 06 — Sols et murs : relief borné par classe](prompt-06.md) — Abandonné — dépend de 02, 04 — essai en jeu
- [Prompt 07 — Godot : relief des sols meubles depuis la valeur publiée](prompt-07.md) — Abandonné — dépend de 03
- [Prompt 08 — Mesure finale sur les quatre spéciales et préréglages](prompt-08.md) — Abandonné — dépend de 05, 06
- [Prompt 09 — Revue du diff](prompt-09.md) — Abandonné — dépend de 07, 08
- [Prompt 10 — Finalisation](prompt-10.md) — Abandonné — dépend de 09

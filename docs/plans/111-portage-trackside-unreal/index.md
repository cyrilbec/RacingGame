# Chantier « portage de rg_host_trackside_objects vers Unreal » — index

Orchestrateur : Haiku, thinking low

Objectif : étendre l'ABI C d'une table de liaison des objets de bord de piste (identifiants, parent, famille, clip, liaisons visuelles), la consommer côté Unreal, et lever la dérogation Unreal `rg_host_trackside_objects`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 111-portage-trackside-unreal

## Règles communes

- Critère de réussite : scénario headless seul ; pas d'essai en jeu (le rendu relève du plan 104).
- Périmètre strict : l'export de la table, sa consommation Unreal, et la levée de la dérogation.
- Ne jamais élargir une tolérance ni modifier un seuil existant.
- Ne pas écrire `RG_API_VERSION` ailleurs que là où le contrat le prescrit.

## Contrats figés

- [contrat-trackside.md](contrat-trackside.md) : struct, signature, règles de taille, version d'API 25 (produit et figé par le prompt 01).

## Acquis

- Prompts 01 à 05 commités (cb5e3453, 79a03f16, 0ca8a98a, f3f12fff, 55466180) ; plan non clos : suite headless complète propre et compilation du client Godot non validées.
- Validés : build Unreal, couvertures Godot et Unreal, besoins, check_plans, scénarios bordpiste, natif, champs consommés.

## Prompts

- [Prompt 01 — Contrat de la table de liaison](prompt-01.md) — À faire
- [Prompt 02 — Scénarios de parité (échouent d'abord)](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Export natif, en-tête, version d'API](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Consommation par le client Unreal](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Levée de la dérogation et finalisation](prompt-05.md) — À faire — dépend de 04

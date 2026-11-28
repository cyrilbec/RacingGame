# Chantier « essais en jeu des surfaces hors piste » — index

Orchestrateur : Haiku, thinking low

Objectif : outiller puis mener les essais en jeu que le headless ne couvre pas (gravier, sable, herbe, vibreurs, retour de force, audio, débris sur la piste), puis corriger d'après les relevés. Détail dans [contexte.md](contexte.md).

## Prompt de lancement (à coller dans une nouvelle session)

> Orchestre le plan `docs/plans/16-essais-hors-piste/index.md` sur la branche `feature/essais-hors-piste` : lance chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, chacun dans un sous-agent au modèle de sa ligne `Modèle`. Lis seulement cet index ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/essais-hors-piste`, tirée de `main` après la fusion du plan 03. Validation (`verify-quick`) seulement au dernier prompt ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Cible : Porsche 992 GT3 R, Imola, volant DD Moza R12 V2.
- Prompts 01 à 04 : outils et documentation seulement, aucune valeur physique, FFB ou audio modifiée.
- Sorties de diagnostic dans `artifacts/essais-hors-piste/` ; scripts réutilisables dans `tools/` et son index.
- Godot : prompts 01, 02 et 05.

## Contrats figés

- [contrat-essais.md](contrat-essais.md) : fichier des départs d'essai, enregistrement des sessions, sortie du rapport hors piste.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Départs d'essai à Imola](prompt-01.md) — À faire
- [Prompt 02 — Enregistrement des sessions conduites](prompt-02.md) — À faire — parallélisable avec prompt 01 (fichiers distincts, un seul Godot à la fois)
- [Prompt 03 — Rapport hors piste depuis un replay](prompt-03.md) — À faire — après prompt 02
- [Prompt 04 — Fiche d'essais en jeu](prompt-04.md) — À faire — après prompts 01 et 03
- [Prompt 05 — Dépouillement et corrections](prompt-05.md) — À faire — après les essais de l'utilisateur au volant, notés dans `notes-essais.md` (modèle dans la fiche du prompt 04)

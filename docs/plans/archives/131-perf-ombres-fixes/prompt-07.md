# Prompt 07 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-precalcul.md](contrat-precalcul.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : documentation, contrôles ciblés, archivage. Aucune fonctionnalité. Une correction de code délicate : un sous-agent `sonnet` demandé explicitement dans le compte rendu, jamais de seuil élargi.
- Documentation (sections existantes, ajouts courts) : `tools/README.md` (`bake-static-shadows.ps1`, `compare_static_shadows.py`, paramètre `-Set` de `capture-track-render.ps1`) ; `src/clients/RacingGame.Client.Godot/Track/README.md` (`StaticShadows`, règle de validité, repli temps réel, cuit hors Git à refaire après toute modification du décor) ; `docs/import-circuit-assetto-corsa.md`, section des cuissons : cuit facultatif des ombres des objets fixes, commande, emplacement non suivi par Git ; `docs/ARCHITECTURE.md` seulement si le contrôle `python -I tools/check_docs.py` l'exige.
- Contrôles ciblés : `python -I tools/check_docs.py`, `python -I tools/check_plans.py`, `./tools/test.ps1 -Palier unit,architecture`, `pytest tools/godot/test_compare_static_shadows.py -q`, `./tools/test.ps1 -Palier godot -Only static_shadows` ; `git ls-files content/stages` ne liste aucun fichier de `/cache/`. Un échec hors `ImpactAudioTests` : le rejouer sur la base avant de l'imputer.
- Dans le compte rendu : noter pour l'orchestrateur que le cuit est à refaire après la fusion du plan 132. Puis `git mv` du dossier du plan vers `docs/plans/archives/`, liens corrigés, commit sans l'index (`docs/plans/README.md`, « Fin de prompt et fin de plan »).

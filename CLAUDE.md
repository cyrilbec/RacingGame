@AGENTS.md

# Économie de tokens — RacingGame

## Périmètre de lecture
- Ne jamais lister ni parcourir récursivement : `artifacts/`, `.git/`, `.vs/`, `.dotnet-home/`, `fmod/`, `**/bin/`, `**/obj/`, `__pycache__/`. Les exclure de toute recherche (grep/glob).
- Le code utile est dans `src/` (projets RacingGame.*) et `tools/`. Partir de là.
- Ne jamais ouvrir un `.csv`, `.log`, `.glb`, `.blend`, `.exe` ou `.dll` en entier. Pour une trace CSV : en-tête + quelques lignes, ou un script Python qui calcule et n'affiche que les résultats.
- Lire `README.md` et `docs/*.md` par section (repérer les titres avec grep), jamais en entier sauf demande explicite.
- Ne pas ouvrir `docs/plans/archives/` sauf demande explicite.
- Chercher avec grep/rg avant d'ouvrir un fichier ; ne lire que les plages de lignes utiles.

## Validation
- Itération : `./tools/verify-quick.ps1 -HeadlessOnly` ; fin de tâche : `./tools/verify-quick.ps1`. Ne pas parcourir `Godot_exe/`.
- Pendant un prompt de plan : seulement les scénarios `RacingGame.Physics.Headless` concernés, pas toute la validation.
- Ne pas relancer une validation identique si rien n'a changé.

## Façon de travailler
- Ne pas résumer le dépôt ni réexpliquer l'architecture : AGENTS.md et docs/ARCHITECTURE.md font foi.
- Modifications ciblées (Edit), pas de réécriture de fichiers entiers.
- Sous-agents : seulement sur demande explicite de l'utilisateur. Si demandé : modèle haiku pour le mécanique, sonnet pour le code délicat, opus jamais par défaut ; parallèle seulement pour des tâches indépendantes (fichiers distincts ; un seul build/Godot à la fois, ou worktree) ; prompt autonome et borné ; compte rendu de 5 lignes au maximum.
- Compte rendu final : contenu défini dans AGENTS.md, bref. Pas de rappel de la demande, de récapitulatif des étapes ni de code recopié.
- Si une information manque (chemin Godot, véhicule, circuit), poser une question courte plutôt qu'explorer.

## Plans (`docs/plans/`)
- Un plan actif est `docs/plans/<chantier>.md`, avec un nom en minuscules sans espaces.
- Ses prompts sont numérotés `Prompt 01`, `Prompt 02`, etc., dans l'ordre d'exécution. Les numéros ne changent pas une fois attribués.
- Titre de chaque prompt : `## Prompt 03 — Titre — À faire`. Le passage à `Fait` ne modifie que cette ligne, dès que le prompt est terminé.
- Lire uniquement le prompt en cours, ses contrats d'interface et les règles communes du plan, jamais les autres prompts.
- Quand tous les prompts sont `Fait`, déplacer le plan avec `git mv` vers `docs/plans/archives/<chantier>.md`, puis corriger les liens qui le citent. Ne jamais archiver un plan partiellement fait.

## Sorties de diagnostic
- Écrire les nouveaux artefacts (traces, rendus) dans `artifacts/<nom-de-tâche>/`, ne jamais les relire en entier et ne rapporter que les chiffres clés.

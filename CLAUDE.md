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
- Pendant l'itération : `./tools/verify.ps1 -HeadlessOnly`. Validation complète avec Godot seulement en fin de tâche (cf. AGENTS.md).
- Godot se trouve dans `Godot_exe/` à la racine du dépôt : validation complète avec `./tools/verify.ps1 -GodotPath './Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe'`. Ne pas redemander le chemin ; ne pas parcourir ce dossier. Le script écrit ses journaux dans `artifacts/verification/` (hors bac à sable) et, sous PowerShell 5.1, `2>&1` transforme le stderr de Godot en erreur fatale : lancer `cmd /c "powershell -NoProfile -ExecutionPolicy Bypass -File tools\verify.ps1 -GodotPath .\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe > %TEMP%\rg_verify.log 2>&1"`, puis filtrer le journal.
- Filtrer les sorties : `dotnet build -v q`, et n'afficher que les erreurs, les nouveaux avertissements et les lignes PASS/FAIL (`| Select-String 'error|FAIL|PASS'`). Pour un journal Godot, ne remonter que les lignes d'échec et leur contexte.
- Pendant un prompt de plan : seulement les scénarios `RacingGame.Physics.Headless` concernés, pas toute la validation.
- Ne pas relancer une validation identique si rien n'a changé.

## Façon de travailler
- Ne pas résumer le dépôt ni réexpliquer l'architecture : AGENTS.md et docs/ARCHITECTURE.md font foi.
- Modifications ciblées (Edit), pas de réécriture de fichiers entiers.
- Déléguer à un sous-agent seulement si la tâche touche au moins 3 fichiers ou produit une sortie volumineuse (recherche large, build, logs), et qu'elle est indépendante. Sinon, travailler directement. Modèle : haiku pour le mécanique, sonnet pour le code délicat, opus jamais par défaut. Ne paralléliser que ce qui ne se gêne pas (fichiers distincts ; un seul `dotnet build`/Godot à la fois sur le dépôt, ou worktree).
- Chaque sous-agent reçoit un prompt autonome et borné, et rend 5 lignes au maximum (fichiers modifiés, résultat du contrôle, échecs).
- Compte rendu final bref : fichiers modifiés, contrôles exécutés, échecs, vérifications restantes. Pas de rappel de la demande, de récapitulatif des étapes ni de code recopié.
- Si une information manque (chemin Godot, véhicule, circuit), poser une question courte plutôt qu'explorer.

## Plans (`docs/plans/`)
- Un plan actif est `docs/plans/<chantier>.md`, avec un nom en minuscules sans espaces.
- Ses prompts sont numérotés `Prompt 01`, `Prompt 02`, etc., dans l'ordre d'exécution. Les numéros ne changent pas une fois attribués.
- Chaque prompt porte un statut sur une ligne : `À faire` ou `Fait`, mis à jour dès qu'il est terminé.
- Lire uniquement le prompt en cours, ses contrats d'interface et les règles communes du plan, jamais les autres prompts.
- Quand tous les prompts sont `Fait`, déplacer le plan avec `git mv` vers `docs/plans/archives/<chantier>.md`, puis corriger les liens qui le citent. Ne jamais archiver un plan partiellement fait.

## Sorties de diagnostic
- Écrire les nouveaux artefacts (traces, rendus) dans `artifacts/<nom-de-tâche>/`, ne jamais les relire en entier et ne rapporter que les chiffres clés.

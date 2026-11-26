@AGENTS.md

# Économie de tokens — RacingGame

## Périmètre de lecture
- Ne jamais lister ni parcourir récursivement : `artifacts/`, `.git/`, `.vs/`, `.dotnet-home/`, `fmod/`, `**/bin/`, `**/obj/`, `__pycache__/`. Les exclure de toute recherche (grep/glob).
- Le code utile est dans `src/` (projets RacingGame.*) et `tools/`. Partir de là.
- Ne jamais ouvrir un `.csv`, `.log`, `.glb`, `.blend`, `.exe` ou `.dll` en entier. Pour une trace CSV : en-tête + quelques lignes, ou un script Python qui calcule et n'affiche que les résultats.
- Lire `README.md` et `docs/*.md` par section (repérer les titres avec grep), jamais en entier sauf demande explicite.
- Chercher avec grep/rg avant d'ouvrir un fichier ; ne lire que les plages de lignes utiles.

## Validation
- Pendant l'itération : `./tools/verify.ps1 -HeadlessOnly`. Validation complète avec Godot seulement en fin de tâche (cf. AGENTS.md).
- Godot se trouve dans `Godot_exe/` à la racine du dépôt : validation complète avec `./tools/verify.ps1 -GodotPath './Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe'`. Ne pas redemander le chemin ; ne pas parcourir ce dossier. Le script écrit ses journaux dans `artifacts/verification/` (hors bac à sable) et, sous PowerShell 5.1, `2>&1` transforme le stderr de Godot en erreur fatale : lancer `cmd /c "powershell -NoProfile -ExecutionPolicy Bypass -File tools\verify.ps1 -GodotPath .\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe > %TEMP%\rg_verify.log 2>&1"`, puis filtrer le journal.
- Filtrer les sorties : `dotnet build -v q`, et n'afficher que les erreurs, les nouveaux avertissements et les lignes PASS/FAIL (`| Select-String 'error|FAIL|PASS'`). Pour un journal Godot, ne remonter que les lignes d'échec et leur contexte.
- Ne pas relancer une validation identique si rien n'a changé.

## Façon de travailler
- Ne pas résumer le dépôt ni réexpliquer l'architecture : AGENTS.md et docs/ARCHITECTURE.md font foi.
- Modifications ciblées (Edit), pas de réécriture de fichiers entiers.
- Déléguer à des sous-agents quand c'est pertinent (lots indépendants, recherches larges, documentation, diagnostics) : toujours choisir le modèle le moins coûteux qui convient (haiku pour le mécanique, sonnet pour le code délicat) et paralléliser les travaux indépendants pour gagner du temps. Ne paralléliser que ce qui ne se gêne pas (fichiers distincts ; un seul agent à la fois pour `dotnet build`/Godot sur le même dépôt, ou utiliser un worktree). Chaque agent reçoit un prompt autonome et borné, et rend un compte rendu bref.
- Chantier en plusieurs étapes : objectif rapide et peu coûteux. Le découper en lots indépendants décrits dans `docs/plans/<chantier>.md` (règles communes, contrats d'interface figés pour que les lots parallèles compilent seuls, vagues, modèle par lot : haiku par défaut, sonnet seulement pour le code délicat). Lots parallèles en worktree, fusion entre les vagues, validation Godot complète une seule fois à la fin. Modèle : `docs/plans/gomme-piste.md`.
- Compte rendu final bref : fichiers modifiés, contrôles exécutés, échecs, vérifications restantes. Pas de récapitulatif des étapes ni de code recopié dans la réponse.
- Si une information manque (chemin Godot, véhicule, circuit), poser une question courte plutôt qu'explorer.

## Sorties de diagnostic
- Écrire les nouveaux artefacts (traces, rendus) dans `artifacts/<nom-de-tâche>/`, ne jamais les relire en entier et ne rapporter que les chiffres clés.

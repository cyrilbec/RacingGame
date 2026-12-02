# Contrat — tools/check_docs.py

Lu par les prompts 01 et 02. Python 3, bibliothèque standard seule. Lancement : `python -I tools/check_docs.py [--root <dépôt>]`. Code de retour 1 si au moins une erreur, 0 sinon (les avertissements ne changent pas le code).

## Fichiers analysés

- Tous les `.md` du dépôt sauf `docs/plans/`, `ressources/`, `fmod/`, `Godot_exe/`, `artifacts/`, `.vs/`, `.git/`, `.claude/`, et les dossiers `bin/`, `obj/`, `.godot/` à toute profondeur.
- On ignore le contenu des blocs ``` avant toute analyse.
- Code de référence (symboles) : fichiers `.cs .gd .gdshader .json .ps1 .py .tscn .csproj .props .tres` sous `src/` et `tools/`, de moins de 3 Mo. Mots = `[A-Za-z_][A-Za-z0-9_]*`. Les noms de fichiers sans extension s'ajoutent à cet ensemble.

## Erreurs (bloquantes)

Format de sortie, une ligne par erreur : `ERREUR <fichier.md>:<ligne> <code> <détail>`.

| Code | Règle |
|---|---|
| `lien` | `[x](cible)` hors `http:`, `https:`, `mailto:` : le chemin, résolu depuis le dossier du `.md`, existe (fichier ou dossier). |
| `ancre` | `cible#ancre` vers un `.md` : l'ancre existe. Slug : titre en minuscules, backticks retirés, on garde lettres (accents compris), chiffres, espaces, `-` et `_`, puis espaces → `-` ; doublons suffixés `-1`, `-2`. |
| `chemin` | Texte entre backticks finissant par `.cs .md .json .ps1 .py .gd .gdshader .tscn .txt .csproj`, sans espace, `*` ni `<` : il existe relativement au `.md`, à la racine ou à `src/`, ou son nom de fichier existe quelque part. |
| `symbole` | Texte entre backticks (sans `()` final) de forme `Majuscule…Majuscule…` (CamelCase, éventuellement pointé `A.B`) : chaque partie pointée est un mot du code de référence. |
| `fichier-ligne` | Motif `<nom>.(cs\|gd\|gdshader\|ps1\|py):<chiffres>` hors bloc de code : interdit, citer le symbole. |
| `titre-historique` | Titre contenant `plan <n>` ou `prompt <n>` (casse ignorée). |

## Avertissements

Format : `AVERT <fichier.md>:<ligne> <code> <détail>`, puis un total.
- `section` : plus de 800 mots entre deux titres (titre et compte cités).
- `ligne` : ligne de plus de 150 mots.
- `historique` : plus de 5 marqueurs dans un fichier (`plan <n>`, `prompt <n>`, `retiré(e)(s)`, `supprimé(e)(s)`, `désormais`, `n'est plus`, `ne sont plus`, date `AAAA-MM-JJ` hors titre de mesure datée).

## Exceptions (fichier `tools/check_docs_exceptions.txt`)

Une ligne par exception : `<code> <motif>` (motif = sous-chaîne exacte du jeton). Commentaires `#`. Contenu initial :

```
chemin artifacts/
chemin user://
chemin prompt-NN.md
symbole CreateWaitableTimerEx
symbole SetParameters
symbole AskUserQuestion
symbole PublishAot
symbole GodotSharp
symbole CofR
symbole VehicleModel
```

Une nouvelle exception exige une raison en commentaire sur la ligne précédente. On n'ajoute jamais d'exception pour un symbole que le code a renommé.

## Cas de référence (sur `main` 45dd68e, avant correction)

- `README.md` → `docs/AUDIT.md` : `lien`.
- `src/RacingGame.Audio/README.md` → `../RacingGame.Physics.Headless/README.md#essuie-glaces` : `ancre`.
- `docs/CONTRIBUTING.md` : `` `PhysicsSession.DefaultStepDeltaSeconds` `` → `symbole`.
- `docs/portage-moteur.md` : `RubberOverlay.cs:185` → `fichier-ligne`.
- `src/RacingGame.Physics/README.md`, titre « Pare-brise : gouttes simulées (plan 21) » → `titre-historique`.
- Pas d'erreur : `` `FfbPurityScenarios.cs` ``, `` `CreateWaitableTimerEx` ``, `` `artifacts/ffb-physique-pure/purete-rapport.txt` ``.

# Chantier « Rangement » — index

Orchestrateur : Haiku, thinking low

Objectif : contenu commun dans `content/`, clients dans `src/clients/`, outils rangés par moteur, `verify-quick -Client`, export Godot avec les données hors paquet ; aucun changement de comportement.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 45-rangement

## Règles communes

- Préalable : plans 25, 43 et 44 fusionnés dans `main` ; branche `feature/rangement` tirée de `main` à jour ; aucune branche de chantier ouverte sur les dossiers déplacés.
- Chaque déplacement : un commit de `git mv` pur, puis un commit de corrections de chemins qui corrige aussi `AGENTS.md`.
- Porte d'essai (prompt marqué « essai en jeu ») : le sous-agent prépare l'essai puis rend `Bloqué (information manquante : essai — commandes et attendus)` sans commit ; relancé avec la réponse de l'utilisateur, il conclut.
- Validation : exception au règlement de `AGENTS.md` : headless complet aux prompts 02 et 03 (tout chemin de données change) ; prompts 01 et 05 validés par leurs outils (Godot).

## Contrats figés

- [contrat-rangement.md](contrat-rangement.md) : arborescence cible, jonctions, chemins à corriger par déplacement, outils, export Godot.
- [contrat-documentation.md](contrat-documentation.md) : table des remplacements, documents à mettre à jour, recherches de fin.

## Acquis

- Prompt 01 : jonction acceptée (import Godot et `verify_dashboard_leds.gd` sur `porsche_992_gt3_cup` verts à travers une jonction `src/RacingGame.Client/vehicles` vers `content/vehicles`).
- Prompt 01 : dans un worktree neuf, compiler le C# (`dotnet build src/RacingGame.Client`) avant tout import Godot, sinon l'import plante (-1073741819).
- Prompt 02 : `content/{vehicles,stages,surfaces}` en place ; jonctions du projet Godot créées par `tools/content/link-content.ps1` (appelé en fin de `sync-assets.ps1`). À reprendre : au prompt 03, le projet Godot codé en dur dans `link-content.ps1` (`src\RacingGame.Client`) et `GameHostScenarios` (la recherche de la racine du client retourne `content/`, celle des sources `src/RacingGame.Client`) ; au prompt 04, l'appel de `link-content.ps1` par `verify.ps1`.
- Prompt 02 : headless complet avec 4 échecs préexistants sur 80de716, non corrigés, à signaler en finalisation (« host : gamehost », « architecture : dépendances » sur un fichier de 501 lignes, 2 × « habitacle sombre : visual.cabinLighting »). Reportés : import Godot et `verify_vehicle.gd` sur `porsche_992_gt3_cup` à travers les jonctions, `tools/unreal/import-content.ps1`, `run-bench.ps1`, launcher avec `{content}`.
- Prompt 02 : pour le prompt 06, liens relatifs des README déplacés dans `content/` et liens de `docs/` vers les anciens dossiers à corriger. Après fusion, dans le dépôt principal : retirer les vrais dossiers `src/RacingGame.Client/{vehicles,stages,surfaces}` restants (fichiers ignorés) avant de relancer `sync-assets.ps1`.
- Prompt 03 : clients dans `src/clients/RacingGame.Client.{Godot,Unreal}` ; l'espace de noms `RacingGame.Client.Godot` masque `Godot` : tout `Godot.X` qualifié s'écrit `global::Godot.X`. `dotnet build RacingGame.sln -c Release` : 0 erreur. `tools/*` portent déjà les nouveaux chemins du client.
- Prompt 03 : reportés en finalisation : headless complet (attendu : les 4 échecs connus seulement), import Godot (cache `.godot/` déplacé avec le dossier), `verify_imola_stage.gd`, build Godot, `tools/unreal/build.ps1` (chemins relatifs Unreal rallongés d'un niveau, non essayés).
- Prompt 04 : `tools/` rangé (`tools/godot` : scripts `.gd`, lanceurs ; `tools/content` : `sync-assets.ps1`, `link-content.ps1`, Blender, surfaces, scripts Python) ; chemins `res://` des `.gd` corrigés d'un niveau. Contrôles : build de la solution, analyse syntaxique de 10 `.ps1` et de 12 `.py`, sans exécution.
- Prompt 04 : `verify.ps1` et `verify-quick.ps1` acceptent `-Client godot|unreal|all` (défaut `godot`, Unreal absent = avertissement et code 0) ; `verify.ps1` appelle `tools/content/link-content.ps1` avant Godot et lit `content/` directement. Aucun mode essayé en réel : à lancer en finalisation.
- Prompt 04 : le hook local `.git/hooks/post-checkout` du dépôt principal (hors dépôt, partagé par les worktrees) appelle encore `tools/sync-assets.ps1` : à passer à `tools/content/sync-assets.ps1` après fusion.
- Prompt 05 : `tools/godot/export-godot.ps1` (export puis copie de `content/`, contrôle de la présence des `vehicle.json`, `stage.json` et `surfaces.json`) ; préréglage d'export sans données (`include_filter` réduit à `assets/sky/*,stages/*.tscn`). Profil launcher du jeu exporté : `RacingGame.exe`, arguments `--fullscreen -- --session {session} --link {link}` (sans `--path`).
- Prompt 05 : modèles d'export Godot 4.7.2 .NET absents de cette machine (`%APPDATA%\Godot\export_templates\` vide) ; export et essai du jeu exporté non lancés, reportés au prompt 07 (attendu : `artifacts/export/godot/RacingGame.exe` et `content/` à côté, code 0).
- Prompt 06 : documentation alignée sur `content/`, `src/clients/` et `tools/godot|content` (31 documents) ; `check_docs` : 0 erreur (158 avant, dont 42 doublons dus aux jonctions) ; `check_docs.py` ne suit plus les jonctions (modification d'outil hors liste du prompt).
- Prompt 06 : contrats et prompts du plan 45 non réécrits (chemins d'origine gardés comme historique) ; recherches de fin vides hors de ce plan. `docs/force-feedback.md` cite `verify_ffb_ui.gd`, absent du dépôt (préexistant).
- Prompt 07 : validation complète non lancée et porte d'essai non passée, décision de l'utilisateur (fusion directe) : ni headless complet, ni `verify-quick -Client all`, ni Godot, ni Unreal, ni export, ni essai en jeu. Plan archivé en l'état.
- Prompt 07 : restent à faire après fusion : headless complet (attendu : les 4 échecs préexistants seulement), `./tools/verify-quick.ps1 -Client all`, essais en jeu depuis le launcher (Porsche à Imola dans Godot, Mercedes à Imola dans Unreal), modèles d'export puis `tools/godot/export-godot.ps1`, hook `post-checkout` et anciens dossiers de contenu du dépôt principal.
- Consigne de l'utilisateur pour la suite du plan : ni `verify-quick` ni Godot avant la fin (exception unique : l'essai du prompt 01), ni tests headless à partir du prompt 03 ; seul contrôle : `dotnet build`. Contrôles reportés à décider en finalisation.

## Prompts

- [Prompt 01 — Essai de jonction](prompt-01.md) — Fait
- [Prompt 02 — Contenu commun dans content/](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Clients déplacés et renommés](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Outils rangés par moteur et vérification par client](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Export Godot : données hors paquet](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Documentation : chemins et arborescence](prompt-06.md) — Fait — dépend de 04
- [Prompt 07 — Finalisation](prompt-07.md) — Fait — dépend de 05, 06 — essai en jeu

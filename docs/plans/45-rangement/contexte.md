# Chantier « Rangement » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Quatrième et dernier plan issu du découpage du plan 25 (revue du 2026-12-04) : 25 (hôte et launcher d'avant-partie), 43 (pause dans le launcher), 44 (Unreal), 45 (rangement et export). Il reprend les anciens prompts 23 à 26 du plan 25 et la moitié « jonction » de son ancien prompt 01.

## Fiche de cadrage

- **Symptôme** : le contenu commun (`vehicles/`, `stages/`, `surfaces/`) est rangé dans le projet Godot (115 références dans 52 fichiers, relevé du 2026-12-03) ; les deux clients n'ont pas le même rang dans `src/` ; 32 scripts `.gd` sont à la racine de `tools/`.
- **Réussi si** : (1) headless complet et `verify-quick -Client all` verts ; aucune donnée de jeu sous `src/` hors jonctions (« architecture : contenu hors de src ») ; plus aucune occurrence de `src/RacingGame.Client` ni `src/RacingGame.Unreal` hors archives ; (2) en jeu : depuis le launcher, une partie Godot et une partie Unreal démarrent comme avant le rangement ; l'exécutable Godot exporté démarre depuis le launcher.
- **Priorité** : ne rien changer au comportement ; historique lisible (`git mv` purs).
- **Hors périmètre** : renommage du module C++ Unreal (`RacingGame`, `RACINGGAME_API`, `.uproject`) ; empaquetage Unreal de `content/`.

## Décisions

- Rangement en dernier (pré-mortem du plan 25) : il entre en conflit avec toute branche ouverte sur les clients. Préalable : plans 25, 43 et 44 fusionnés, aucune branche de chantier ouverte sur `src/RacingGame.Client` ou `src/RacingGame.Unreal`.
- `AGENTS.md` est corrigé par le prompt qui déplace, pas par le prompt de documentation (revue du 2026-12-04) : les sous-agents le chargent d'office, et sa commande `--vehicles src/RacingGame.Client/vehicles` cesse de fonctionner dès le déplacement des clients.
- L'essai de jonction ouvre le plan : son résultat choisit entre jonctions et copie au prompt 02.
- Export Godot : prompt indépendant du rangement des outils près ; la documentation ne dépend pas de lui.

## Faits établis

- 2026-12-04 : `%APPDATA%\Godot\export_templates` est vide sur le poste : le prompt 05 rendra `Bloqué (modèles d'export absents)` tant que les modèles 4.7.2 .NET ne sont pas installés. Les installer avant de lancer le plan, ou retirer le prompt 05 (décision à consigner ici).
- 2026-12-04 : Unreal 5.8 présent sous `%USERPROFILE%\Epic Games\UE_5.8`.
- Relevé du 2026-12-03 (plan 25) : `Physics.Headless.csproj` (~19, ~21) copie `surfaces.json` et les données de spéciale depuis `..\RacingGame.Client` ; `HeadlessOptions` (~165) et `Program` (~52) ont `src/RacingGame.Client/vehicles` par défaut ; 32 `tools/verify_*.gd` listés un par un dans `verify.ps1`.

## Pré-mortem

- Godot n'importe pas à travers une jonction → prompt 01, repli par copie.
- Un sous-agent lance la commande headless d'`AGENTS.md` sur un chemin disparu → `AGENTS.md` corrigé dans le commit du déplacement.
- Déplacements en conflit avec d'autres branches → préalable ci-dessus ; commits de `git mv` purs.
- Modèles d'export absents → fait établi ci-dessus, à traiter avant le lancement.

## Suite

- Empaquetage Unreal de `content/` (`DirectoriesToAlwaysStageAsNonUFS`).

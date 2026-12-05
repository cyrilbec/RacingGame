# Prompt 08 — Scripts : validation, comparaison, preuve

Modèle : Sonnet, thinking low (quatre scripts PowerShell selon un contrat complet)

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-lanceur.md](contrat-lanceur.md).

- Objectif : `tools/verify.ps1`, `tools/verify-quick.ps1` et `tools/rg-only-from-diff.ps1` lancent la suite par le lanceur (une commande, plus de lots ni de libellés codés en dur) ; deux nouveaux scripts, `tools/compare-headless.ps1` et `tools/headless-proof.ps1`, comme décrit dans `contrat-outils.md`.
- Fichiers de départ : `tools/verify.ps1` l. ~202-322 (garder le contrôle `sync-assets.ps1 -Check` l. ~351) (`$quickSkip` défini plus haut : le chercher, le retirer), `tools/verify-quick.ps1` l. ~30-60, `tools/rg-only-from-diff.ps1` l. ~30-45, `src/RacingGame.Physics.Headless/CheckFilter.cs` l. 19 et 39 ; scripts Godot et Unreal appelés par `verify.ps1` : n'adapter que l'ordre d'appel.
- `compare-headless.ps1` : essai sur deux fichiers fabriqués à la main (un écart de verdict, un d'empreinte, un libellé absent) avant usage réel ; ne pas commiter les fichiers d'essai.
- `headless-proof.ps1 -Quick` : une exécution réelle complète (quatre passes) ; relever durées et écarts. Un écart n'est pas corrigé ici : le noter avec le libellé (prompt 09).
- Contrôles : `./tools/verify-quick.ps1 -HeadlessOnly` une fois (étapes headless réécrites) ; `./tools/rg-only-from-diff.ps1 -Check` ; `python -I tools/check_docs.py`.
- Critère de sortie : `verify-quick -HeadlessOnly` vert hors échecs préexistants (`json empreintes` daytona, `host : gamehost` verrou `LinkEndpoint.cs`, `architecture` taille des fichiers, `options : écriture`, `options : équivalence magasins`, `habitacle sombre` ×2 — à recompter, signaler toute différence) ; plus aucune occurrence de `RG_SHARD`, `hors lot parallel`, `expectedIsolated`, `heavyChecks` dans `tools/` et les `.cs` de `src/` (les README suivent au prompt 10). Prompt exécuté juste après le 01 : les contrôles encore dépendants du temps peuvent varier ; un écart de la preuve rapide se note, sans correction.

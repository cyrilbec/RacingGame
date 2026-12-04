# Prompt 04 — Outils rangés par moteur et vérification par client

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-rangement.md](contrat-rangement.md).

- Objectif et périmètre : section « Outils » du contrat : commit de `git mv` pur vers `tools/godot/` et `tools/content/`, puis corrections de chemins internes ; `verify.ps1` et `verify-quick.ps1` : paramètre `-Client godot|unreal|all` (défaut `godot`), chemins `tools/godot/` ; `rg-only-map.txt`, `rg-only-from-diff.ps1`, `check_docs_exceptions.txt`, `tools/README.md`, `AGENTS.md` (chemins d'outils, `-Client`).
  - `verify-quick.ps1` sans `-Client` : comportement inchangé ; `-Client unreal` sans Unreal : validation partielle signalée, code 0 avec avertissement.
- Fichiers de départ : `tools/verify.ps1` (~52, ~108, ~329-367), `tools/verify-quick.ps1` (`param` ~4-8), `tools/rg-only-map.txt`, `tools/rg-only-from-diff.ps1` (~39), `tools/README.md`, `AGENTS.md`.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1` sur le diff ; fin de prompt : `./tools/verify-quick.ps1 -HeadlessOnly`, puis `./tools/verify-quick.ps1 -Client godot` (Godot complet), `-Client unreal` si Unreal est présent.
- Critère de sortie : plus aucun `.gd` à la racine de `tools/` ; les trois modes de vérification fonctionnent.

# Prompt 08 — Documentation de l'import AC

Modèle : Haiku, thinking low

Contrats à lire : [contrat-commande.md](contrat-commande.md).

- Lire d'abord la section « Documentation » de `docs/regles-agents.md`.
- Créer `docs/import-circuit-assetto-corsa.md`, guide d'un utilisateur qui veut importer un mod :
  1. Prérequis (Python 3, NumPy, Pillow, .NET, mod rangé hors de `src/RacingGame.Client/`).
  2. Commande unique : exemple Sebring réel (prompt 07), tableau des paramètres, ce que fait chaque étape.
  3. Choisir un layout (`--list-layouts`), lire le résumé et `artifacts/ac-import/<id>/report.json`.
  4. Cas particuliers : pas de `fast_lane.ai` (`-Axis`), clé inconnue ou écartée (`-SurfaceMap`, format du JSON), spéciale point à point, KN5 animés ignorés, `ROTATION` non appliquée, `ext_config.ini` (CSP) ignoré, carte de gomme en échec (`-SkipMaps`).
  5. Rangement : données suivies par git, GLB et `materials/` dans le magasin de ressources ; dans un worktree, la commande range elle-même ; après fusion, `tools/sync-assets.ps1` depuis le dépôt principal.
  6. Contrôles en jeu à faire avant de livrer ; droits du mod.
  7. Tests de l'outil (commande unittest) et mini-mod.
- `src/RacingGame.Client/stages/README.md`, section « Importer un circuit Assetto Corsa » : garder les tableaux de correspondance et des options Python, renvoyer au guide pour la procédure ; remplacer « Avec `--max-texture 1024`, Sebring donne un GLB de 195 Mo » par les tailles mesurées (« Acquis » des prompts 01 et 07) ; corriger « une clé inconnue est classée d'après son frottement » en ajoutant le cas des maillages écartés.
- `tools/assetto_corsa/README.md` et `tools/README.md` (section « Données et véhicules ») : une ligne et un lien vers le guide. `docs/integration-circuit-toolkit.md` ligne 5 : lien vers le guide.
- Validation : `python -I tools/check_docs.py`, puis `./tools/verify-quick.ps1 -HeadlessOnly`.
- Critère de sortie : guide créé, liens corrects, contrôle des docs sans erreur.

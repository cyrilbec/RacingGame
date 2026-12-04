# Prompt 06 — Documentation : chemins et arborescence

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-documentation.md](contrat-documentation.md), [contrat-rangement.md](contrat-rangement.md).

- Objectif et périmètre : tout le contrat de documentation : table des remplacements appliquée à chaque document de la liste, règle « contenu commun » de `docs/ARCHITECTURE.md` avec son contrôle, plans actifs de `docs/plans/`. Aucun changement de code ni de comportement.
  - `AGENTS.md` : déjà à jour (prompts 02 à 04) ; signaler un chemin oublié, le corriger.
- Fichiers de départ : `docs/ARCHITECTURE.md` (« Modules » ~5, « Règles » ~27), puis les documents du contrat (titres par grep).
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_docs.py`, `RG_ONLY=architecture`, recherches de la section « Contrôles de fin de prompt » du contrat.
- Critère de sortie : contrôles verts et recherches vides ; liste des documents modifiés dans le compte rendu.

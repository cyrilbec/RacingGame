# Prompt 03 — Floraison du jacaranda

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-contenu-autres.md](contrat-contenu-autres.md).

- Objectif : atlas fleuri du jacaranda (3 variantes), champ `bloomTexture` dans `phenology.json` et dans son contrôle, transmis dans la description de spéciale (clé de l'essence, comme `bloomColor`).
- Outils : ceux qui ont produit l'atlas feuillu du jacaranda (`tools/content/blender/vegetation/`) ; un seul passage, sans boucle d'aperçus.
- Scénarios : `python -I tools/content/check_phenology.py`.
- Critère de sortie : atlas produits, champ renseigné.

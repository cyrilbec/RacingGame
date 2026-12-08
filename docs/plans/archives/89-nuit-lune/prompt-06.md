# Prompt 06 — Étoiles et lune : contenu

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-ciel-contenu.md](contrat-ciel-contenu.md).

- Objectif : `content/sky/stars_equatorial.exr`, `content/sky/moon_albedo.png`, `content/sky/ATTRIBUTION.md`, `tools/content/sky/make_starfield.py`.
- Téléchargements (catalogue BSC5, Moon Kit) : `User-Agent` générique, fichiers dans un dossier neuf de `tools/content/sky/cache/`, lus seulement par le script.
- Contrôle : le script affiche le nombre d'étoiles retenues (attendu 8 000 à 9 200) et la position de Sirius en texels (α 101,29°, δ −16,72°).
- Si `content/` a des jonctions vers les clients (`tools/content/link-content.ps1`), ajouter `sky` à la liste.
- Scénarios : aucun.
- Critère de sortie : fichiers produits, commande de génération rejouable depuis le cache.

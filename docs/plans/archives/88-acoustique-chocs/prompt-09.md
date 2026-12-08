# Prompt 09 — Précalcul des cinq circuits et ajout à l'import

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-champ-acoustique.md](contrat-champ-acoustique.md).

- Objectif : `acoustics.json` et `acoustics.bin` pour `daytona`, `imola_2024`, `long_beach`, `road_atlanta`, `sebring`, et l'outil lancé par chaque import de circuit.
- Fichiers de départ : `tools/content/acoustics/bake_acoustics.py` (prompt 08) ; `tools/content/assetto_corsa/import-ac-track.ps1` (ajouter l'appel après l'écriture du `.glb` et de `trackside.json`/`dressing.json`, en fin d'étape de bord) ; `.claude/skills/import-circuit/SKILL.md` (~l.102, mention de l'étape et du rapport à lire) ; `docs/import-circuit-assetto-corsa.md` (~l.49, liste des sorties) ; `content/stages/README.md` (« Données d'une spéciale » ~l.11 : deux fichiers en plus, facultatifs).
- Lancer l'outil un circuit à la fois ; un échec d'alignement = `Bloqué (échec : alignement <circuit>)`, sans contourner le contrôle.
- Commit des dix fichiers produits (vérifier leur taille : moins de 2 Mo chacun, sinon le signaler).
- Critère de sortie : cinq rapports sans erreur ; Acquis : par circuit, temps de calcul, tronçons couverts (abscisses en m) et part de l'axe avec `open < 0,5`, sur une ligne chacun. Signaler tout circuit sans tronçon couvert alors qu'un pont est attendu (Road Atlanta).

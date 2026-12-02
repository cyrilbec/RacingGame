# Prompt 04 — Mesure après le pas léger

Modèle : Haiku, thinking low

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : relever `charge à 31` après les prompts 02 et 03. Aucune modification de code.
- Fichiers de départ : aucun. Le scénario existe (prompt 01).
- Mesure : trois lancements isolés de `RG_ONLY=charge à 31`, sans autre charge sur la machine ; médiane par fréquence. Écart à la référence de l'index (« Acquis », prompt 01), en points de pourcentage.
- Décision, recopiée telle quelle dans le compte rendu :
  - `CHARGE 2000 Hz` ≤ 50 % : `Décision : cible atteinte, prompts 05 à 07 sans objet`.
  - Sinon : `Décision : parallélisme nécessaire`.
- Acquis proposés : `après pas léger CHARGE 1000 Hz <x> % (réf. <a> %)`, `CHARGE 2000 Hz <y> % (réf. <b> %)`, ligne de décision.
- Critère de sortie : deux médianes et la décision relevées ; aucun fichier modifié, donc aucun commit.

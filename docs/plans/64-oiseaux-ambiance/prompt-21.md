# Prompt 21 — Skill import-circuit : oiseaux des circuits importés

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-donnees.md](contrat-donnees.md).

- Prérequis : prompts 05, 09 (recette de `place_birds.py`) et 19 `Fait`. Sinon `Bloqué (information manquante : prérequis non fait)`.
- Objectif : qu'un circuit importé par `/import-circuit` reçoive ses oiseaux, comme Sebring et les cinq circuits livrés.
- Fichiers de départ :
  - `.claude/skills/import-circuit/modele-plan/` : ajouter `prompt-09.md` (« Oiseaux »), placé après 05 et avant 06.
    - Paramètres à fixer par circuit, consignés dans la recette et dans `contexte.md` :
      - espèces : 2 à 4, tirées du tableau de `contrat-donnees.md` si le circuit est livré ; sinon par zone : herbe ou aéroport → `white_ibis`, `cattle_egret`, `american_crow` ; urbain ou bord d'eau → `western_gull`, `rock_pigeon` ; forêt ou campagne → `american_crow`, `starling`, `common_buzzard` ; rapaces (`soar`) : une espèce, en zone dégagée seulement ;
      - densité : 12 à 20 groupes et 150 à 300 oiseaux au total, réduits de moitié si le circuit est sans herbe ou sans bord dégagé ;
      - distance à l'axe : 8 à 30 m ; pente maximale 20° ; matériaux de sol permis ceux de la chaussée exclus ;
      - perchoirs : arbres de `vegetation.json` à moins de 40 m de l'axe, sinon clôtures de `trackside.json` ;
      - si aucune zone ne convient (ni sol, ni perchoir) : `wildlife.json` absent et le dire dans `contexte.md`, sans bloquer le plan.
  - `modele-plan/index.md` : ligne du prompt 09 (`dépend de 05`) ; le prompt 06 passe à `dépend de 09`.
  - `prompt-09.md` : choisir les espèces du circuit d'après le tableau de `contrat-donnees.md` ou, sans correspondance, d'après le voisinage (urbain, herbe, forêt, sans oiseaux si aucun sol exploitable) ; écrire `tools/content/wildlife/recipes/{ID}.json` d'après `recipes/sebring.json` ; lancer `place_birds.py --stage content/stages/{ID} --recipe …`, deux fois, mêmes octets ; contrôles de l'outil sans erreur ; écrire le résultat dans `Acquis`. Ne jamais modifier les autres circuits.
  - `.claude/skills/import-circuit/SKILL.md` : liste des prompts (01 à 09) ; tableau de la section 5 : ligne « Espèces : tableau par zone du contrat, décision consignée dans `contexte.md` » ; section 7, étape 2 : ajouter `content/stages/<id>/wildlife.json` et `tools/content/wildlife/recipes/<id>.json` à la liste des fichiers à committer.
- Vérifier : `nouveau-plan.py` produit neuf prompts (copie de tous les `prompt-*.md` du modèle) ; `python -I tools/check_plans.py` sans erreur sur un plan généré en test, puis supprimé.
- Contrôles : `python -I tools/check_plans.py` ; ceux du script `nouveau-plan.py`. Pas de `dotnet`, pas de Godot, pas de Blender.
- Critère de sortie : le skill décrit les oiseaux à chaque étape où il décrit un circuit importé ; un plan généré contient le prompt 09 ; « Acquis » : chemins modifiés.

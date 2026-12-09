# Prompt 05 — Problème de temps minimal (CasADi, IPOPT)

Modèle : Sonnet, thinking high (formulation et convergence d'un problème d'optimisation non linéaire)

Contrats à lire : [contrat-modele.md](contrat-modele.md), [contrat-trajectoire.md](contrat-trajectoire.md), [contrat-export.md](contrat-export.md).

- Objectif : `mltp.py` et la commande `solve` : collocation de Legendre degré 3, boucle périodique, contraintes du contrat, départ sur l'axe au profil quasi-statique, sortie `trajectory.json`.
- Mise à l'échelle des variables (v / 50, efforts / m·g, n / 5) pour la convergence ; continuation si IPOPT échoue : résoudre d'abord sans 3D ni transfert latéral, puis repartir de cette solution.
- Essais Python (`test_mltp.py`) :
  - cercle plat de rayon 100 m, largeur 10 m, appui nul : vitesse ≈ racine de `μy·g·R_eff` à 2 % près (rayon effectif de la ligne intérieure) ;
  - ligne droite de 1 km bouclée par deux demi-cercles : temps du modèle point-masse de même enveloppe à 3 % près ;
  - déterminisme : deux résolutions identiques au bit près sur la même machine.
- Reprise (après le plan 98) : `mltp.py` et `solve` existent ; les relancer sur les modèles du prompt 04, sans réécrire.
- Lancer sur GT3 R / Imola et Mercedes / Sebring ; noter `theoreticalLapSeconds` et la durée de résolution (budget ≤ 10 min avec l'identification).
- Scénarios d'itération : `pytest tools/ai/optimal_lap`.
- Critère de sortie : tests verts ; GT3 R / Imola entre 0,95 et 1,02 fois le profil quasi-statique relevé au prompt 01 (sinon `Bloqué` avec les écarts par virage contre le diagnostic du prompt 01) ; durées dans « Acquis ».

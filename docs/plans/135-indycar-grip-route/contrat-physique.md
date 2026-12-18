# Calcul et garde-fous

## Chemin de force

Une hauteur de piste modifie le contact, puis les efforts du pneu, le pivot, la colonne et la commande. Aucun signal direct depuis la vitesse, le taux de glisse, le lacet arrière ou l’identité du revêtement vers le volant. Garder les gains de composantes à 1, détails à 1 et lissage à 0. Un seul facteur global fixe pour égaliser les essais. Pas de correction par virage.

- Pneu. Conserver les interfaces existantes. Pour |Fy| ≥ 1 N, chasse = −moment de brosse / Fy. Exemple −30 N·m et +1 500 N donnent +0,020 m à 10⁻⁶ m près. En dessous, reproduire la garde existante. Ajouter le moment de torsion une seule fois au moment de brosse. Comparer la relaxation par distance parcourue jusqu’à 63,2 % d’un petit échelon stabilisé. Ne pas ajouter de retard au signal FFB.
- Relief. Contrat interne proposé pour le banc, Height(xM, yM, seed) → mètres dans le repère fixe de piste. Construire hors boucle une grille déterministe par matériau ou exploiter un relevé autorisé. Retirer le plan local et les bandes déjà maillées. Pour chaque bande résolue, interpoler les quatre voisins, puis pondérer aux points de contact par les poids géométriques positifs normalisés. Exemple de test, cinq poids égaux et un seul point à 5 mm donnent 1 mm à 10⁻⁶ m près. Zéro si le contact est absent. Le test ne prescrit pas cinq poids égaux en production.
- Résolution. Pour une vitesse maximale v et un pas dt, écarter les longueurs d’onde inférieures à quatre fois v·dt ou quatre mailles, retenir le seuil le plus grand. À 80 m/s et 0,5 ms, la première borne vaut 0,16 m. Vérifier la convergence de l’intégration sur l’empreinte par rapport à une quadrature dense hors ligne. Une onde de 1 m traversée à 20 m/s donne 20 Hz dans le profil avant filtrage du pneu. Aucune amplification des fréquences perdues.
- Direction. Par roue, couple de colonne = moment signé au pivot × dérivée de l’angle de roue par rapport à la colonne. 30 N·m et 1/15 donnent 2 N·m à 10⁻⁵ près. Vérifier par travaux virtuels. Pour un élément dissipatif seul, somme de couple × déplacement angulaire ≤ 0 à l’erreur d’intégration près. Comptabiliser l’énergie élastique stockée avant de juger un retour.
- Aéro. À assiette, densité, lacet et coefficients imposés, appui = 0,5 ρ v² SCl, positif vers −Z. Pour ρ = 1,2 kg/m³, SCl = 3 m² et 40 m/s, attendre 2 880 N à 0,1 N près. Balance 40 % → 1 152 N avant. Distinguer ce terme de la charge verticale totale.

## Décisions

Ne changer qu’une famille de paramètres identifiable à la fois. Distinguer mesure constructeur, estimation issue du jeu et hypothèse. Documenter unité, bornes, domaine et sensibilité dans la fiche véhicule. Aucune valeur d’exercice ci-dessus ne devient un réglage IndyCar. Si une nouvelle loi nécessite des paramètres non identifiés, conserver la loi actuelle et livrer le diagnostic.

Protéger les scénarios et seuils du prompt 02 ainsi que les tests existants. Un seuil faux donne Bloqué (échec motivé). Pour chaque bloc optionnel, vérifier la sortie historique au bit près en son absence et le coût sans allocation dans le pas. Rester dans le cœur commun, aucun branchement sur le nom du véhicule.

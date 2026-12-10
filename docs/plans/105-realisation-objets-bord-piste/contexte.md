# Contexte — réalisation des objets de bord de piste

## Périmètre retenu

Le pilote Sebring couvre les obstacles rigides, les pneus qui se compriment sans casser et les objets mobiles. Un panneau se déplace s'il reste entier et casse quand la force du choc atteint son seuil. Le redémarrage de la session restaure l'état initial. La détection part du GLB et doit pouvoir être corrigée après les essais en jeu.

## Critères de réussite

- Scénarios reproductibles à Sebring avec unités, critères de freinage, rebond, butée, conservation des impulsions et absence de traversée. Montrer le déplacement intact et la rupture d'un même type de panneau de part et d'autre du seuil.
- Identité et pose d'un objet communs à toutes les voitures, stables au repos et après réveil ; reset de session reproductible.
- Aucun changement du comportement par défaut sur les circuits non configurés.
- Profils initiaux réglables et documentés, puis coût mesuré sur l'implémentation. En jeu, relever les objets absents ou mal classés avec la pose et l'identifiant disponibles.

## Ordre de réalisation

L'outil d'inventaire et le manifeste précèdent les solveurs. Le plan sépare les barrières amortissantes des mobiles, puis réunit leurs états dans le contrat hôte pour le rendu. Le dernier essai permet de compléter les associations sur Sebring avant de réutiliser l'outil dans un plan de déploiement.

## Hors périmètre

Le plan suivant couvrira les autres circuits. Godot est le client de référence retenu pour le premier essai.

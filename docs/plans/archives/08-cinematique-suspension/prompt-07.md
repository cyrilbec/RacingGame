# Prompt 07 — Hub de suspension (masqué par défaut)

Modèle : Sonnet, thinking medium (dessin Godot alimenté par l'état du solveur).

Contrats à lire : [contrat-cinematique.md](contrat-cinematique.md), [contrat-hub-dessin.md](contrat-hub-dessin.md).

- Objectif : **voir la suspension bouger en temps réel**, par un dessin schématique animé de ce que calcule le moteur, sans recalcul côté client. Aucun texte ni chiffre à lire. Aucun effet sur la physique ni sur les résultats headless.
- Données : exposer en lecture seule, dans l'instantané physique déjà transmis au client, la pose de chaque roue (`KinematicPose` : centre de roue, axes de roue et de pivot, points d'ancrage des bras et de la biellette dans leur position courante, débattement, braquage) et la position de la crémaillère. Sans bloc `kinematics`, dessiner la roue qui coulisse sur son axe vertical.
- Dessin (`_Draw`, dans `src/RacingGame.Client/Gameplay/`, dans l'esprit de `MinimalHud`) : trois vues (arrière du train avant, dessus, profil), couleurs de charge, sans texte ; détail et référence visuelle dans le contrat.
- **Masqué par défaut**, basculé par une action de contrôle libre (touche clavier, assignable aussi à un bouton du volant dans l'écran des contrôles) ; choix mémorisé avec les autres réglages d'affichage. Léger : aucune allocation par image, aucun calcul quand il est masqué.
- Scénario headless : l'instantané exposé est identique au bit près aux grandeurs du solveur, et l'égalité sans `kinematics` reste vraie.
- Essais restants : lisibilité en conduite, coût image, contrôle avec la Moza R12 V2.

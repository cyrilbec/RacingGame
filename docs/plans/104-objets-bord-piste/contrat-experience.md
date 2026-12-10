# Contrat — expérience préalable

Lu par le prompt 01.

- Simulation côté cœur, repère ISO 8855 et unités SI. Aucun accès client hors RacingGame.Host.Contract.
- Barrière de pneus fixe : sa position et son orientation ne changent jamais ; le contact doit dissiper de l'énergie et limiter le rebond sans traversée. Une simple baisse de restitution ne démontre pas à elle seule une décélération plus progressive.
- Objet léger : un seul état commun à toutes les voitures ; transfert d'impulsion réciproque, géométrie de collision et identité stables. Un objet au repos peut sortir du calcul actif et doit pouvoir être réveillé par une collision.
- Tester au minimum les scénarios : choc frontal lent et rapide contre pneus, comparaison avec mur rigide, plot frappé puis frappé à nouveau après repos, deux voitures sur le même objet, absence de traversée à grande vitesse et réinitialisation de session. Fournir les entrées, unités, résultats et critères de chaque mesure.
- Mesurer séparément la référence et le prototype : aucun objet actif, un objet et une charge multiple explicitée ; préciser véhicule, circuit, nombre de voitures, objets, taux, machine, SDK et commande. Mesurer 1 000 et 2 000 Hz avec le banc du dépôt, un contrôle à la fois et machine au repos. Signaler chaque AVERT ou FAIL sans modifier les seuils.
- Inventorier tous les circuits : nombre d'objets potentiellement concernés par type, données de collision correspondantes, absences et ambiguïtés. Les associations non prouvées restent non résolues, sans correspondance supposée.
- Le prototype est isolé derrière un drapeau désactivé par défaut ou retiré après mesure. Ne pas présenter ses constantes comme calibrées ni livrer une modification du comportement par défaut.
- Livrer des observations reproductibles, limites et données nécessaires à un choix ; si les résultats sont insuffisants, signaler le blocage au lieu d'inventer une limite CPU ou des paramètres physiques.
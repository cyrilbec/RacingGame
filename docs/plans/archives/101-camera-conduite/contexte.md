# Chantier « caméra de conduite » — contexte

Conception du plan. Jamais lu par un prompt.

## Fiche de cadrage (09/12/2026)

- Symptôme : 150 km/h ne se sent pas ; aucune secousse de caméra, la poursuite ne réagit qu'à la vitesse et à la glisse.
- Réussi si : bosses, freinages et réceptions se voient à l'image, rien ne bouge à l'arrêt, intensité réglable jusqu'à zéro (scénarios « mouvement caméra ») ; essai en jeu sur gravier avec bosses.
- Priorité : réalisme (mouvements tirés des accélérations de la caisse, aucun bruit aléatoire).
- Hors périmètre : physique, FFB, mouvement de tête existant (`DriverBodyDynamics`), regard vers le virage.

## Faits établis

- `DriverBodyDynamics` fait déjà bouger la tête à 2-3,5 Hz ; le client lit `view.Driver` et le renvoie par `AnchorsCommand`.
- `VehicleBodyMotion` (physique, présentation) donne la force spécifique en repère caisse ISO, mise à jour avant `UpdateCamera`.
- Le réglage « mouvements de vue » (`ViewMotionPercent`, 0 à 200) existe dans le launcher.

## Décisions

- Option retenue : mouvements physiques. Habitacle et capot : résonateur vertical/latéral/longitudinal à 9 Hz excité par la force passée en passe-haut (vibrations et chocs, nul sous effort constant). Poursuite : ressort à 1,5 Hz excité par la force dynamique.
- Écartées : secousses seules (la poursuite, vue par défaut, ne changerait pas) ; regard vers le virage (Land et Lee, 1994, point tangent : gêne possible, chantier séparé).
- Tout se calcule dans l'hôte et `CameraRig` : aucun client ni contrat de frontière modifié.
- Le réglage existant pilote l'intensité : pas de nouvelle option.

## Pré-mortem

- Tremblement permanent dû au bruit de la dérivation de vitesse image par image : scénario hôte à vitesse stable (prompt 03).
- Mal des transports : amplitudes bornées (15 mm en habitacle), réglage à 0 testé.
- Dépendance à la cadence d'images : sous-pas fixes, scénario 60 contre 240 images/s.
- Trop discret pour être perçu : essai en jeu ; les constantes sont groupées dans `CameraMotion`.

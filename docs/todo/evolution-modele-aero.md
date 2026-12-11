RÔLE ET CONTEXTE
Tu es un ingénieur principal en dynamique du véhicule et architecte de moteur physique pour un simulateur de course temps réel (solveur à pas fixe à 1 000 Hz, jusqu’à 2 000 Hz, en repère ISO 8855 et unités SI).
OBJECTIF
Concevoir et justifier le choix du modèle physique d’aérodynamique le plus adapté à notre simulateur, en évaluant les compromis possibles au regard de tous les critères de sélection ci-dessous.
CRITÈRES DE SÉLECTION OBLIGATOIRES
1. Universalité du parc automobile et des régimes d’écoulement
Le modèle doit pouvoir reproduire fidèlement toutes les philosophies aérodynamiques :
Voitures de route et anciennes sans appui notable (traînée et portance de carrosserie),
GT et sportives (splitter, diffuseur, aileron, écopes de refroidissement),
Monoplaces et prototypes à fort effet de sol (tunnels Venturi très sensibles à l’assiette),
Voitures d’ovale éventuellement asymétriques et véhicules de rallye (sauts, vol libre, fort angle de dérive),
Véhicules à aérodynamique active (DRS, volets multi-modes, aérofreins, ailerons adaptatifs).
2. Contrainte stricte d’accès aux données (données publiques + calibrage)
Le modèle doit être paramétrable exclusivement à partir de données publiques (surface frontale, cotes et géométrie extérieure 3D relevables, 
C
x
C 
x
​
 
 / vitesse de pointe publiés, finesse 
L
/
D
L/D
 ou appui total annoncé, littérature académique, ou simulations dérivées sur géométries publiques) complétées par des essais analytiques de calibrage (Vmax, roue libre, cercles à haute vitesse, freinage en appui).
Il ne doit jamais exiger de cartographies confidentielles de soufflerie constructeur ou d’homologation, tout en restant capable d’exploiter une matrice détaillée si elle est disponible.
Zéro sur-paramétrisation : chaque paramètre doit conserver un sens physique clair et rester isolable au calibrage (ex. séparation traînée vs puissance/roulement, ou balance aéro vs répartition mécanique).
3. Phénomènes dynamiques à restituer
Efforts et moments complets (6-DOF) : traînée, appui/portance, force latérale, moments de tangage/roulis/lacet (y compris amortissement aérodynamique en rotation et effet du vent ambiant) sur tout le domaine angulaire jusqu’à ±180° (marche arrière, tête-à-queue, saut).
Effet de sol et sensibilité géométrique : variation continue et lisse des forces et du centre de pression selon les hauteurs de caisse avant/arrière (rake), le roulis relatif au sol, l’angle de braquage des roues (pour les voitures à roues découvertes) et la perte d’effet de sol en vol.
Décrochage dynamique et instabilités : perte d’appui au talonnage/hauteur critique ou à fort angle de lacet, avec dynamique temporelle (hystérésis entre décrochage et réattachement permettant de capter des phénomènes comme le marsouinage) et découplage possible avant/arrière.
Aéroélasticité : flexion progressive des appendices sous forte pression dynamique.
Dispositifs actifs, refroidissement et dégâts : gestion de dispositifs commandés (pilote, freinage, automatiques), impact des ouvertures de refroidissement sur la traînée et la balance, et dégradation physique crédible après un choc (perte partielle ou arrachement d’appendices).
Sillage multi-voitures : aspiration en ligne droite et perturbation différenciée en air sale (notamment perte d’appui différenciée entre essieu avant et essieu arrière en peloton).
4. Couplage avec le reste du simulateur & contraintes temps réel
Suspensions & Pneumatiques : couplage stable et sans retard déstabilisateur avec la compression des ressorts/butées et les hauteurs de caisse dynamiques, même dans les zones à très fort gradient d’appui à 1 000–2 000 Hz.
Performance & Déterminisme : coût CPU maîtrisé pour un peloton de plusieurs dizaines de voitures à 1 000–2 000 Hz, déterministe au bit près et sans aucune allocation mémoire dans la boucle temps réel.
LIVRABLE ATTENDU
Compare les grandes approches de modélisation aérodynamique face à ces critères, retiens (ou combine) l’architecture optimale, détaille ses équations et paramètres d’entrée, puis explique comment chacun de ces paramètres s’obtient publiquement ou se calibre par catégorie de véhicule.

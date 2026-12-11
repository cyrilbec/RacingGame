Voici un prompt prêt à l’emploi qui pose l’ensemble du cahier des charges et des critères de sélection, **sans orienter ni dévoiler la solution technique** :

---

> **RÔLE ET CONTEXTE**
> Tu es un ingénieur principal en dynamique du véhicule et architecte de moteur physique pour un simulateur de course temps réel (solveur à pas fixe à **1 000 Hz**, jusqu’à 2 000 Hz, en repère ISO 8855 et unités SI).
>
> **OBJECTIF**
> Concevoir et justifier le choix du modèle physique de gestion des suspensions le plus adapté à notre simulateur, en évaluant les compromis possibles au regard de **tous les critères de sélection ci-dessous**.
>
> **CRITÈRES DE SÉLECTION OBLIGATOIRES**
>
> **1. Universalité du parc automobile (course et série)**
> Le modèle doit pouvoir reproduire fidèlement toutes les architectures courantes :
> - Monoplaces et prototypes à fort effet de sol et actionnement interne (*pushrod* / *pullrod*),
> - GT modernes (double triangulation, multibras, *MacPherson*),
> - Voitures de route et sportives de série (avec déformation élastique sous charge / silentblocs),
> - Véhicules à trains liés (essieux semi-rigides à barre de torsion, ponts rigides).
>
> **2. Contrainte stricte d’accès aux données (données publiques + calibrage)**
> - Le modèle doit être paramétrable **exclusivement à partir de données publiques** (fiches techniques, règlements, manuels d’atelier/d’écurie, cotes relevables sur photos/modèles 3D, catalogues de pièces, essais presse) complétées par des essais de calibrage analytiques (ligne droite, cercles stabilisés, freinage en appui, passage sur bosses).
> - Il ne doit **jamais exiger** de données industrielles confidentielles (CAO complète des trains, bancs K&C complets, raideurs internes cachées), tout en restant capable d’exploiter des points géométriques 3D précis lorsqu’ils sont connus.
> - **Zéro sur-paramétrisation :** chaque paramètre exigé doit avoir un sens physique clair et être isolable ou identifiable lors du calibrage sans créer d’ambiguïtés compensatoires.
>
> **3. Phénomènes dynamiques à restituer**
> - Prise en compte des **masses non suspendues** et de la **déformation verticale/radiale du pneu** (réponse haute fréquence sur vibreurs et relief).
> - Évolution réaliste de la géométrie de roue selon le débattement et le braquage (carrossage dynamique, braquage induit, variation de voie, hauteur du centre de roulis et forces de soulèvement).
> - Comportement longitudinal géométrique au freinage et à l’accélération (anti-plongée et anti-cabrage).
> - Capacité à dissocier la raideur en pompage vertical de la raideur en roulis (critique pour maîtriser les hauteurs de caisse sous fort appui aéro).
> - Prise en compte des lois d’amortissement asymétriques (compression/détente, basse et haute vitesse) et des butées progressives.
> - Restitution des effets de couplage gauche/droite (trains liés) et de la souplesse sous contrainte des trains roulants routiers.
>
> **4. Couplage avec le reste du simulateur & contraintes temps réel**
> - **Aérodynamique :** fournir à chaque pas des hauteurs de caisse et une assiette dynamiques stables et précises.
> - **Retour de force (FFB) :** permettre le calcul purement mécanique du couple à la crémaillère à partir des efforts au contact, sans recourir à des effets synthétiques, tout en s’adaptant aux directions assistées comme non assistées.
> - **Performance & Déterminisme :** compatible avec un solveur à 1 000–2 000 Hz, déterministe au bit près et **sans aucune allocation mémoire** dans la boucle temps réel.
>
> **LIVRABLE ATTENDU**
> Compare les grandes approches possibles face à ces critères, retiens (ou combine) l’architecture optimale, détaille ses équations et ses paramètres d’entrée, puis explique comment chacun de ces paramètres se trouve publiquement ou se calibre par catégorie de véhicule.
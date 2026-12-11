Voici le prompt équivalent pour le **modèle de pneumatiques**, construit exactement sur la même logique de cahier des charges et **sans orienter ni dévoiler la solution technique** :

---

> **RÔLE ET CONTEXTE**
> Tu es un ingénieur principal en dynamique du véhicule et architecte de moteur physique pour un simulateur de course temps réel (solveur à pas fixe à **1 000 Hz**, jusqu’à 2 000 Hz, en repère ISO 8855 et unités SI).
>
> **OBJECTIF**
> Concevoir et justifier le choix du modèle physique de gestion des pneumatiques le plus adapté à notre simulateur, en évaluant les compromis possibles au regard de **tous les critères de sélection ci-dessous**.
>
> **CRITÈRES DE SÉLECTION OBLIGATOIRES**
>
> **1. Universalité des pneus, véhicules et surfaces**
> Le modèle doit pouvoir reproduire fidèlement toutes les montes et tous les terrains :
> - Pneus de compétition (slicks de monoplace/prototype à fort appui, GT, rainurés pluie, historiques diagonaux à flancs hauts),
> - Pneus routiers et semi-slicks (flancs plus souples, sculptures, plages thermiques larges),
> - Pneus tout-terrain / rallye (terre, gravier, neige/clous),
> - Surfaces variées : asphalte sec, humide à détrempé (avec hauteur d’eau variable), vibreurs, gomme/billes/débris en piste, et sols meubles ou glissants (herbe, terre, gravier, sable, neige, glace).
>
> **2. Contrainte stricte d’accès aux données (données publiques + calibrage)**
> - Le modèle doit être paramétrable **exclusivement à partir de données publiques** (dimensions normalisées, indices de charge/pression, données réglementaires, littérature académique générale) complétées par des essais de calibrage analytiques (ligne droite, cercles stabilisés, freinage/motricité, sol mouillé et hors piste).
> - Il ne doit **jamais exiger** de fichiers confidentiels de manufacturiers (mesures complètes de banc Calspan/TIRF, dizaines de coefficients empiriques abstraits non identifiables sans laboratoire d’essai).
> - **Zéro sur-paramétrisation :** chaque paramètre requis doit avoir un sens physique clair et rester isolable ou bornable au calibrage sans créer d’ambiguïtés compensatoires.
>
> **3. Phénomènes dynamiques, thermomécaniques et de dégradation à restituer**
> - **Glissement combiné :** interaction réaliste entre efforts longitudinaux et latéraux, et comportement maîtrisable autour et au-delà du pic d’adhérence jusqu’au blocage ou patinage complet.
> - **Sensibilité à la charge et au carrossage :** décroissance réaliste de l’adhérence avec la charge verticale, poussée de carrossage et perte d’efficacité hors angle optimal.
> - **Réponse transitoire et contact :** établissement progressif des efforts avec la distance parcourue (élasticité de carcasse), réponse radiale sur relief/vibreurs et **stabilité numérique absolue à très basse vitesse et à l’arrêt** (maintien en côte sans dérive parasite).
> - **Thermique et pression :** évolution thermique multi-couches (surface vs cœur/carcasse) et transversale (intérieur/centre/extérieur sous carrossage), couplage température $\leftrightarrow$ pression interne $\leftrightarrow$ rigidité/empreinte $\leftrightarrow$ adhérence (pneu froid vs fenêtre optimale vs surchauffe).
> - **Usure, plats et contamination :** usure uniforme, usure localisée lors d’un blocage (*flat spots* générant une variation périodique d’effort au tour de roue), et perte temporaire d’adhérence par salissure hors piste.
> - **Eau et sols meubles :** transition continue sec $\rightarrow$ humide $\rightarrow$ perte d’adhérence hydrodynamique selon la hauteur d’eau, la vitesse, la pression et la capacité d’évacuation des sculptures ; enfoncement et résistance au déplacement sur sol déformable.
>
> **4. Couplage avec le reste du simulateur & contraintes temps réel**
> - **Retour de force (FFB) :** calcul purement physique du couple d’auto-alignement cohérent avec l’effort latéral et la saturation de l’empreinte (notamment l’allègement anticipé à la limite et sous film d’eau), sans effet synthétique.
> - **Chaîne de traction & Suspensions :** couplage stable avec l’inertie des roues, les différentiels et les masses non suspendues sur terrain triangulé (y compris fort dévers et vibreurs).
> - **Sorties sensorielles (visuel/audio) :** exposition propre des grandeurs physiques utiles (déformation de carcasse, états thermiques/usure, émissions liées au frottement et à l’eau) sans rétroaction sur le calcul d’effort.
> - **Performance & Déterminisme :** compatible avec un solveur à 1 000–2 000 Hz (y compris avec plusieurs dizaines de véhicules simultanés), déterministe au bit près et **sans aucune allocation mémoire** dans la boucle temps réel.
>
> **LIVRABLE ATTENDU**
> Compare les grandes familles de modèles de pneus face à ces critères, retiens (ou combine) l’architecture optimale, détaille ses équations et ses paramètres d’entrée, puis explique comment chacun de ces paramètres se trouve publiquement ou se calibre par catégorie de pneu.
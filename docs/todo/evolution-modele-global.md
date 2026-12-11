> **RÔLE ET CONTEXTE**
> Tu es un ingénieur principal en dynamique du véhicule et architecte de moteur physique pour un simulateur de course temps réel (solveur à pas fixe à **1 000 Hz**, jusqu’à 2 000 Hz, en repère ISO 8855 et unités SI).
>
> **OBJECTIF**
> Concevoir et justifier une architecture physique unifiée **Suspensions + Pneumatiques** adaptée à notre simulateur, en évaluant les compromis possibles au regard de **tous les critères de sélection ci-dessous**.
>
> **CRITÈRES DE SÉLECTION OBLIGATOIRES**
>
> **1. Universalité du parc automobile et des terrains**
> L’ensemble doit couvrir fidèlement :
> - **Véhicules :** monoplaces et prototypes à fort effet de sol (*pushrod* / *pullrod*), GT modernes (double triangulation, multibras, *MacPherson*), voitures de route/sportives (trains souples sur silentblocs), véhicules à trains liés (essieux semi-rigides à barre de torsion, ponts rigides).
> - **Montes :** slicks (profils bas ou hauts), rainurés pluie, semi-slicks, routiers, tout-terrain/rallye et historiques diagonaux.
> - **Surfaces :** asphalte sec, humide à détrempé (hauteur d’eau variable), vibreurs, gomme/billes/débris en piste, et sols meubles ou glissants (herbe, terre, gravier, sable, neige, glace).
>
> **2. Contrainte stricte d’accès aux données (données publiques + calibrage)**
> - Chaque composant doit être paramétrable **exclusivement à partir de données publiques** (fiches techniques, règlements, manuels d’atelier/d’écurie, cotes relevables sur photos/modèles 3D, catalogues de pièces, dimensions normalisées, essais presse, littérature académique générale) complétées par des essais analytiques de calibrage.
> - **Interdiction d’exiger** des données confidentielles inaccessibles (CAO complète des trains, balayages de bancs K&C complets, mesures de bancs Calspan/TIRF propriétaires), tout en restant capable d’exploiter des points géométriques 3D précis lorsqu’ils sont connus.
> - **Zéro sur-paramétrisation :** chaque paramètre doit avoir un sens physique clair, sans redondance ni ambiguïté compensatoire entre pneu et suspension lors du calibrage.
>
> **3. Phénomènes dynamiques à restituer**
> - **Côté Suspension :** masses non suspendues ; évolution géométrique 3D selon débattement et braquage (carrossage, braquage induit, variation de voie, centre de roulis et forces de soulèvement) ; anti-plongée et anti-cabrage ; dissociation pompage vertical / roulis (critique sous fort appui) ; lois d’amortissement asymétriques (basse/haute vitesse) et butées progressives ; couplage mécanique gauche/droite (trains liés) ; souplesse élastique sous charge des trains routiers.
> - **Côté Pneumatique :** glissement combiné et transition progressive au-delà du pic jusqu’au blocage/patinage ; sensibilité à la charge et au carrossage (poussée et optimum) ; réponse transitoire de carcasse et **stabilité absolue à très basse vitesse et à l’arrêt** ; réponse radiale sur relief/vibreurs avec perte de contact ; thermique multi-couches/multi-zones couplée à la pression interne, à la rigidité et à l’adhérence ; usure uniforme, usure localisée par blocage (*flat spots* périodiques) et salissure hors piste ; transition continue sec $\rightarrow$ humide $\rightarrow$ perte d’adhérence hydrodynamique selon eau/vitesse/pression/sculptures ; enfoncement et résistance sur sol déformable.
>
> **4. Couplages critiques, sorties et budget temps réel**
> - **Couplage vertical Pneu ↔ Suspension :** résolution stable de la roue non suspendue prise entre la raideur radiale du pneu et le bloc ressort/butée/amortisseur/pompage (sur vibreurs, sauts et talonnage).
> - **Couplage latéral et transitoire :** compatibilité sans double comptage ni boucle algébrique entre la réponse transitoire du pneu et une éventuelle souplesse sous charge des trains ou de la direction.
> - **Aérodynamique :** fourniture d’assiettes et de hauteurs de caisse dynamiques stables, même près de zones à fort gradient d’appui.
> - **Retour de force (FFB) :** calcul purement mécanique du couple à la crémaillère et de l’auto-alignement du pneu (y compris allègement à la limite et sous aquaplanage), sans effet synthétique, adaptable aux directions assistées comme non assistées.
> - **Sorties sensorielles (visuel/audio) :** exposition propre des grandeurs physiques (déformation de carcasse, états thermiques/usure, émissions) sans rétroaction sur les efforts.
> - **Performance & Déterminisme :** coût CPU total (suspension + pneus + châssis) compatible avec un solveur à **1 000–2 000 Hz** (y compris pour un peloton de plusieurs dizaines de voitures), déterministe au bit près et **0 allocation mémoire** dans la boucle temps réel.
>
> **LIVRABLE ATTENDU (EN 4 PARTIES OBLIGATOIRES)**
> 1. **Architecture Suspension :** compare les approches, retiens la solution optimale, détaille ses équations et paramètres.
> 2. **Architecture Pneumatique :** compare les approches, retiens la solution optimale, détaille ses équations et paramètres.
> 3. **Couplage et Intégration Solveur :** explique précisément comment les deux modèles s’interfacent dans le même pas de temps (dynamique verticale, souplesse vs dérive transitoire, couple FFB, schéma d’intégration numérique et budget CPU cumulé).
> 4. **Données publiques et Calibrage séparateur :** explique par catégorie de véhicule comment chaque paramètre est sourcé publiquement et quels essais isolés permettent de séparer sans ambiguïté la contribution du pneu de celle de la suspension.

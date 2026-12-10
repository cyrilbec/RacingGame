# Prompt 03 — Objets mobiles et rupture des panneaux

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-realisations.md](contrat-realisations.md).

- Précondition : prompt 01 Fait et contrat complet pour les objets pilotes. Sinon, `Bloqué` sans coder.
- Charger les mobiles du manifeste et écarter uniquement les collisions statiques qu'ils remplacent. Simuler un corps partagé par toutes les voitures, avec translation, rotation, contacts avec le sol et les objets proches, impulsion opposée et sommeil. Fixer un ordre de contacts stable et intégrer chaque corps une seule fois par pas.
- Fichiers de départ : `src/RacingGame.Physics.Headless/TracksideStudy.cs` et `TracksideStudy.Scenarios.cs` (prototype d'étude seulement) ; utiliser les fichiers de production explicitement identifiés par le prompt 01.
- Comparer la force de choc au seuil du panneau. Mesurer la force moyenne à partir de l'impulsion de contact sur la fenêtre fixée au contrat, en temps simulé. Sous le seuil, garder le corps intact et mobile. Au seuil ou au-dessus, remplacer le corps une fois par ses pièces préallouées. Conserver masse et quantité de mouvement lors de la séparation, hors impulsions de contact.
- Scénarios : choc simple, deux voitures dans le même pas, contact entre objets, réveil, forte vitesse sans traversée, deux chocs encadrant le seuil, rupture unique, pièces au repos et redémarrage avec panneau reconstitué. Vérifier la stabilité du verdict de rupture aux cadences prises en charge.
- Dimensionner les buffers d'après l'inventaire pilote et le nombre maximal de pièces. Le plafond de performance se mesure au prompt 06. Garder les seuils existants.
- Scénarios d'itération : `RG_ONLY=<fragments du diff>` ; fin de prompt : headless ciblé via `./tools/rg-only-from-diff.ps1`.
- Critère de sortie : scénarios passent avec les paramètres validés, état commun confirmé, objet endormi détectable et comportement par défaut inchangé.

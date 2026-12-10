# Prompt 05 — Rendu et inspection dans Godot

Modèle : Sonnet, thinking low

- Précondition : prompt 04 Fait. Limiter l'intégration à Godot et utiliser les états publiés par Host.Contract.
- Déformer visuellement les pneus selon la compression simulée, garder leurs ancrages fixes et restaurer leur forme au retour à zéro. Déplacer et orienter les mobiles selon les poses reçues. Quand un panneau casse, remplacer son visuel entier par ses pièces. Au redémarrage, remettre le panneau intact.
- Masquer seulement les instances statiques remplacées. Pour un élément intégré dans un mesh fusionné, produire un dérivé reproductible qui isole la partie concernée. Préserver les visuels des autres objets et circuits.
- Fournir un mode d'inspection qui montre identifiants, familles et volumes reconnus à Sebring et permette de relever la position d'un objet manquant. Reporter les corrections dans le fichier du prompt 01.
- Exécuter le script Godot ciblé pour ces états. Critère de sortie : mouvement du panneau intact, rupture sans double visuel, pneus qui se compriment puis reprennent leur forme et état initial restauré au redémarrage.

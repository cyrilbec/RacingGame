# Prompt 08 — Arbres, buissons et lisières du modèle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md), [contrat-flore.md](contrat-flore.md).

- Objectif : si le modèle contient des cartes d'arbres ou de buissons (relevé du prompt 01), les remplacer par des arbres 3D d'Émilie-Romagne (`plane_tree`, `lombardy_poplar`, `italian_cypress`, créés aux prompts 16 à 18 ; `slender_oak`, `scrub` ; identifiants vérifiés au prompt 12) ; sinon constater l'absence et ne rien créer : les arbres viendront du prompt 13 et de l'intégration.
- Fichiers de départ : `extract_card_trees.py` (en-tête, `cardSpecies`, `minHeightM`), `tools/content/assetto_corsa/vegetation/daytona.json` (modèle de configuration), `content/stages/daytona/vegetation.json`. Imola n'a pas de configuration : en créer une seulement si des cartes existent et que l'outil peut les lire (sinon `fragments/p08.demande.md`).
- Relever par script les cartes (nombre, taille, matériau). Essence par carte : par matériau ou région d'atlas (2 images au plus à ouvrir) ; non séparables : le dire, ne pas deviner.
- Variante des arbres remplacés : tirée parmi les `variants` de l'essence (5 pour les trois nouvelles ; défaut 3), jamais toujours la même.
- Si une configuration d'Imola est créée : clé `remap` selon « Intégration » 3 du contrat-flore (essences hors flore remplacées).
- Halos dans le ciel et ombres de cartes : `hiddenNodes` et `vegetation.alphaFloor` en fragment `materials_look`.
- Contrôles : tests Python de l'extraction ; extraction lancée deux fois : mêmes octets. `verify_vegetation.gd` : prompt 12.
- Critère de sortie : arbres ajoutés ou absence constatée, essences dans « Acquis ».

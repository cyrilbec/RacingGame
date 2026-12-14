# Prompt 09 — Revue et bancs

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-extraction.md](contrat-extraction.md), [contrat-caracterisation.md](contrat-caracterisation.md).

- Objectif : relire `git diff origin/main...HEAD -- src/` et corriger ou signaler ; mesurer le bilan de coût.
- Relecture : formules déplacées ligne à ligne contre la base (`git show origin/main:<fichier>`), erreurs de signe, d'unité, d'ordre d'opérations, constante renommée de valeur différente, `float` devenu `double`, `Save`/`Load` asymétriques, composant qui lit un état du simulateur, méthode ou champ mort laissé dans `VehicleSimulator*.cs`, analyseur devenu permissif (chaque règle RG2003 à RG2007 a un cas fautif qui échoue). Corriger les écarts de forme ; un écart de calcul qui change des bits = `Bloqué (écart : <fichier>, <formule>)`.
- Scénarios intouchables : ne pas modifier les scénarios ni les références (`solver-m1.json`, `composants-m1.json`).
- Banc : `RG_ONLY="coût du pas par voiture"` avec `--bench`, quatre voitures, 1 000 Hz et 2 000 Hz pour l'IndyCar, deux passes ; comparer au tableau du contrat de caractérisation (prompt 01) ; banc temps réel (`RealtimeBench`) à 1 000 et 2 000 Hz ; confirmer tout `AVERT` de cadence au repos. Reporter bilan par voiture (écart en %) dans le compte rendu ; un cumul au-delà de +3 % sur une voiture est signalé à l'utilisateur sans être corrigé ici.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau|caractérisation des composants|zéro allocation|instantané|architecture|composant|GearboxKind dans le pas|solveur appelle une classe de présentation|présentation atteint le solveur|pont bloque"`.
- Critère de sortie : revue sans écart de calcul ; empreintes inchangées ; bilan de coût chiffré. Acquis : écarts corrigés, bilan par voiture.

# Prompt 01 — Vérification au démarrage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contenu-autres.md](contrat-contenu-autres.md).

- Objectif : ce plan a été écrit avant l'exécution du plan 91 et de son essai ; vérifier qu'il reste exécutable et figer la formule des forêts lointaines. Seul fichier modifiable : `contrat-contenu-autres.md`, paragraphe « Forêts lointaines ».
- Vérifier :
  1. plan 91 archivé et fusionné dans `main` ; retours de l'essai de Road Atlanta consignés dans son `contexte.md` ;
  2. noms du plan 91 présents : `SeasonView`, `SeasonModel`, `phenology.json`, `bareVariants`, état `bare` de `build-vegetation.ps1`, application dans `Foliage.gdshaderinc` et dans le matériau de feuillage Unreal ;
  3. `docs/plans/archives/heure-nuit-saisons-sondes.md`, sonde B : représentation des forêts lointaines à Road Atlanta et Imola ; écrire la formule dans le contrat (point d'injection, masque, pondération) ;
  4. mesures du plan 91 : marges de mémoire et de chargement pour 10 variantes de plus.
- Retours d'essai qui changent la conception (palettes refusées, maillage nu à revoir, discrétion jugée insuffisante), ou marge épuisée : `Bloqué (vérification : <liste>)`, à traiter par `/write-plan 92`.
- Scénarios : aucun.
- Critère de sortie : contrat complété, compte rendu avec les lignes « Acquis » proposées.

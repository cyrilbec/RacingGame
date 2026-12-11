# Contrat — Dossier de référence et décision

Le dossier pérenne est `docs/plans/etudes/migration-physique/`. Il suit les plans après archivage.

## reference.md

Créer `reference.md` avec SHA, version SDK, OS/CPU, runtime JIT/AOT utilisé, fréquence, véhicule et monte, état initial, circuit, météo, commande exacte et version des entrées. Conserver les références de `fingerprints/solver.json` et leurs cas existants. Relever les verdicts de réglage avec leurs sources et les résultats déterministes, sans transformer un temps CPU local en assertion CI.

Matrice de base : quatre manifestes `2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`, `indycar_2026_road`, et toutes leurs montes déclarées pour les essais de chargement/montage. Mesures détaillées en GT3 R/Sebring et IndyCar/Road Atlanta. État fixe de pression/température/usure, carburant, réglage, état de surface et entrées d’essai, pour comparer A/B. Capturer Fz, débattement, contact, hauteurs d’assiette, Fx/Fy/Mz, couple crémaillère, dérive à l’arrêt, états pneus et temps p50/p95/p99 si disponibles. Étiqueter les observables à instrumenter et les essais indisponibles.

Matrice de cadence : solo et 31 adversaires sur circuit sec puis avec eau/gomme, 1 000 et 2 000 Hz. Relever cadence, retards et lots abandonnés, p99, charge CPU, allocations, fréquence de production FFB (360 Hz pour la physique à 1 000 Hz, 1 000 Hz pour la physique à 2 000 Hz) et comparaison série/parallèle. Réutiliser les bancs présents. Distinguer une mesure informative d’un critère d’acceptation. Pour tout `AVERT`, noter la confirmation au repos et l’origine connue.

## decision.md et contrats techniques

Créer `decision.md` après validation du choix par l’utilisateur. Partir de `conception.md` (réponse au prompt de conception) et de son tableau « Repris, adapté, remplacé » : recenser par phénomène ce qui est repris, adapté ou remplacé avec un scénario. Lier la conception, les alternatives et la preuve de la décision.

La décision tranche aussi, chiffres du banc à l’appui : la politique de cadence du peloton (fréquence des adversaires quand le joueur est à 2 000 Hz, nombre de travailleurs, machine minimale), la sous-cadence de la thermique, de l’usure et des plats, le remplacement de l’adhérence statique par les états de carcasse, le lieu de la recette en pente (Sebring est plat) et la source des points durs de l’IndyCar. Livrer les contrats techniques numérotés et pointés par la décision pour le chargement, l’état/Reset, la verticale et l’aéro, la tangente et le FFB, les phénomènes étendus et le calibrage.

Le contrat de calibrage contient une table paramètre → unité → source publique → essai d’identification unique ; un paramètre sans essai ou identifié par une observable de voiture complète est refusé. Il définit les bancs virtuels pneu seul et train seul, et intègre les essais aéro A1 à A6 du plan 110 (`docs/plans/110-aero-sillage/contrat-calibrage-aero.md`) : la résistance au roulement du pneu est figée avant la roue libre.

La décision valide aussi les choix aéro du plan 110 (sillage analytique lié à la traînée du meneur, écoulement transversal, vent advecté) et sa place dans l’ordre 107 → 108 → 110 → 109.

Chaque contrat fournit noms, unités, signes, plages, défauts, états et propriétaire, ordre du pas, pseudo-code et bornes d’itération, cas numériques avec entrées/résultats/tolérances indépendantes du code et cibles sourcées. Fixer la charge et la machine de référence, les critères de cadence selon les bancs du dépôt, et préciser quand mesurer en JIT et en AOT. Si des valeurs dépendent d'une expérience, la réaliser et les figer avant les prompts d’implémentation.

Consigner la version de configuration et la politique de révision/rejeu/cache avec conditions de lecture, reconstruction et rejet, conformément aux garde-fous du dépôt. Préserver le comportement historique par défaut et vérifier les empreintes historiques, même si les métadonnées évoluent. Indiquer comment rejouer les essais, puis préparer les prompts dépendants en leur joignant les contrats figés.

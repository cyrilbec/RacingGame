# Prompt 13 — Lisières, sous-bois et horizon

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md), [contrat-flore.md](contrat-flore.md).

- Objectif : lisières épaisses, sous-bois et buissons en grappes, arbres lointains continus autour du circuit et du paddock, sans coupure d'horizon ; le modèle n'ayant probablement pas de végétation, c'est la source principale des arbres d'Imola.
- Fichiers de départ : `place_undergrowth.py` (constantes `UNDER`, `PINE`, `RING` ; clé `rural`), `dressing/daytona_horizon.json` et `dressing/road_atlanta_horizon.json` (modèles).
- Créer `dressing/imola_2024_horizon.json` (clé `rural`, sans clé `undergrowth`) : `plane_tree` (parc, bords de piste), `lombardy_poplar` (alignements, anneau lointain), `italian_cypress` (talus, enceintes, paddock), `slender_oak` et `scrub` en sous-bois (identifiants des prompts 16 à 18, vérifiés au prompt 12) ; probabilités, distances et plafonds. Sans ce fichier, les autres circuits donnent les mêmes octets.
- Anneau à partir du bord du terrain, altitude suivant le relief (`terrain.bin`, `far_height.bin` lus, jamais écrits) ; 2500 arbres lointains et 1200 buissons au plus ; rien sur l'asphalte, les stands ni dans les zones de `blockedGround`.
- Variantes : `place_undergrowth.py` tire `rng.randrange(3)` en trois endroits (lignes ~160, ~285, ~373). Lire `variants` de `species.json` (défaut 3 ; `randrange(variants)`, même appel du générateur : sans la clé, mêmes octets). Variation de taille de ±15 % autour de la hauteur ciblée, lacet libre (déjà fait). Passe de décorrélation seulement pour les essences à `variants` ≥ 5, qui ne consomme pas le générateur des autres : deux arbres de même essence à moins de 6 m n'ont pas la même variante avec un lacet à moins de 30 °.
- Code, configuration et tests seulement : ne pas écrire `content/stages/imola_2024/vegetation.json` (propriétaire : 08 ; généré au prompt 12).
- Essences posées : seulement celles de la flore d'Imola (contrat-flore) ; une essence nécessaire et absente du registre : `Bloqué (information manquante : essence <id> à créer)`.
- Contrôles : tests Python (dont la décorrélation : 0 paire identique à moins de 6 m, les 5 variantes de chaque nouvelle essence utilisées sur l'essai) ; essai sur une copie hors dépôt de l'étape : deux passes, mêmes octets, lignes d'origine inchangées.
- Critère de sortie : clés de `rural` et ajouts par essence de l'essai dans « Acquis ».

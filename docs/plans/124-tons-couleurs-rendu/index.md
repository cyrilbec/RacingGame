# Chantier « tons et couleurs du rendu » — index

Orchestrateur : Haiku, thinking low

Objectif : sur sebring, daytona, long_beach et road_atlanta, dans Unreal et Godot, amener chaussée, béton, herbe, feuillage et ciel aux tons des photos de référence (luminance à 0,05, saturation à 0,08, teinte du végétal à 15°), albédos dans leurs plages physiques, frange abaissée.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 124-tons-couleurs-rendu

## Règles communes

- Physique et fichiers qu'elle lit intouchés ; Imola, voitures, nuit et pluie hors périmètre (pluie contrôlée en non-régression à la finalisation).
- Couleur : toute correction passe par une matrice calculée par le cœur et publiée ; aucun littéral de couleur ni poids de luminance dans un client.
- Photos de référence hors dépôt (`../RacingGame-ressources/references/<circuit>/rendu/`), jamais copiées dans le dépôt.
- Un seul moteur lancé à la fois ; `./tools/unreal/prepare.ps1` sans `-Force` ; rien de `captures/` n'est commité.
- Validation : contrôles ciblés de chaque prompt (`AGENTS.md`) ; mesures selon [contrat-mesure.md](contrat-mesure.md).

## Contrats figés

- [contrat-frontiere.md](contrat-frontiere.md) : causes et réparations des trois contrôles de frontière en échec.
- [contrat-outil.md](contrat-outil.md) : outil `tools/look/render_compare.py`, définitions, format de `render_reference.json`, commandes, cas de test.
- [contrat-mesure.md](contrat-mesure.md) : photos, captures, étiquettes, seuils, règle de calage, échecs préexistants admis.
- [contrat-couleur.md](contrat-couleur.md) : clés d'auteur, formule de la matrice, types publiés, points d'application.

## Acquis

- Prompt 01 : constantes `FlagWaveGustSpeed` (1,93) et `FlagWaveLiftPhaseRad` (1,2) publiées avec leurs miroirs `RG_*`, lues par les deux clients.
- Prompt 01 : `PresentationConstants` compte 40 constantes, toutes lues par les deux clients ; ligne périmée `31.32` retirée de `doublons-formules.txt`.
- Prompt 02 : `render_compare.py` fournit stats|sheet|zones|targets|compare|albedo ; options globales avant la commande (`--config`, `--photos` pour targets/zones, `--captures <dossier>`, `--state` = `sec` par défaut).
- Prompt 02 : cibles écrites avec 6 décimales (4 décimales faussaient l'écart attendu de +0,10168) ; `targets --write` écrit même avec des MANQUE.
- Prompt 03 : zones posées (sebring 4/10, daytona 4/8, long_beach 7/16, road_atlanta 4/10). Daytona feuillage : aucune zone, `targets` reste en MANQUE (choix de l'utilisateur : sans feuillage Daytona pour l'instant). Test `test_json_manque_daytona_feuillage` à réécrire quand les photos seront là.

## Prompts

- [Prompt 01 — Frontière : trois contrôles réparés](prompt-01.md) — Fait
- [Prompt 02 — Outil de comparaison capture / photo](prompt-02.md) — Fait
- [Prompt 03 — Cibles : zones des photos et cibles par circuit](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Témoins : vues, état initial des deux clients et albédo](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Cœur et contrat : matrices de couleur publiées](prompt-05.md) — À faire — dépend de 01
- [Prompt 06 — Godot : matrices de couleur et calage de la lumière](prompt-06.md) — À faire — dépend de 04, 05
- [Prompt 07 — Unreal : matrices de couleur et frange](prompt-07.md) — À faire — dépend de 04, 05 — essai en jeu
- [Prompt 08 — Calage des revêtements : chaussée et béton](prompt-08.md) — À faire — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Calage de la végétation : herbe et feuillage](prompt-09.md) — À faire — dépend de 08 — essai en jeu
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09

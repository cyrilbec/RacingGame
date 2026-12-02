# Chantier « doc-a-jour » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-02)

- **Symptôme** : la documentation dérive sans que rien ne le signale. Elle est aussi coûteuse à lire par titre : de grosses sections, de l'historique mêlé à l'état actuel, des passages recopiés.
- **Réussi si** :
  - `python -I tools/check_docs.py` sort à 0 et tourne dans `tools/verify.ps1` ;
  - aucune section de plus de 1 200 mots, et les sections de plus de 800 mots sont listées en avertissement ;
  - le README du banc headless passe de 14 100 à 6 000 mots au plus, et son catalogue de contrôles est généré et vérifié ;
  - aucun titre ne porte de numéro de plan ou de prompt.
- **Essai** : un agent cherche les titres puis lit une section (README Physics, README du banc, `force-feedback.md`) et obtient au plus 800 mots.
- **Priorité** : exactitude d'abord, puis coût de lecture, puis durée du chantier.
- **Hors périmètre** : le code de production est inchangé. Seuls `docs/`, les README, `tools/` et le banc headless (mode liste) bougent. `docs/plans/` n'est pas contrôlé par `check_docs.py` (`check_plans.py` s'en charge).

## Faits établis (2026-12-01, sur `main` 45dd68e)

- Environ 120 000 mots de `.md` hors plans, répartis dans 39 fichiers.
- Aucune vérification de la doc dans `verify.ps1` : `check_plans.py` ne couvre que les plans.
- Dérives confirmées : 7 liens, 4 ancres, une dizaine de symboles et 11 renvois `fichier:ligne` (tous dans `portage-moteur.md`). Le détail est dans [contrat-derives.md](contrat-derives.md).
- Sections de plus de 1 200 mots : 11. La plus longue fait 2 827 mots (README du banc, « Couple de direction et retour de force »). 16 lignes dépassent 250 mots.
- Marqueurs d'historique : 39 dans `force-feedback.md`, 35 dans le README du banc, 24 dans la fiche de la GT3 R. Les liens vers les archives sont des impasses pour les agents, car `docs/plans/archives/` leur est bloqué.
- Les fiches `SPECIFICATIONS.md` de la GT3 R et de l'AMG partagent 144 fenêtres de 14 mots.
- Le README Physics documente du code qui se trouve dans `Host/Presentation` : gouttes de pare-brise et `DashboardLightsEngine`.
- Le README du banc décrit à la main les contrôles que `Program.cs` déclare par `Run(name, …)`, défini dans `Program.cs` vers la ligne 733.
- Prototypes des contrôles (session de cadrage, hors dépôt) : liens, ancres, symboles et chemins entre backticks, renvois `fichier:ligne`, tailles, doublons. Leur logique est reprise dans [contrat-check-docs.md](contrat-check-docs.md).

## Options

| Option | Retenue | Raison |
|---|---|---|
| Correctifs ponctuels sans contrôle | non | La dérive reviendrait : c'est l'absence de garde qui l'a produite. |
| Contrôle + correctifs + règles + restructuration (points 1 à 7) | **oui** | Choix de l'utilisateur. |
| Registre complet des scénarios pour générer le catalogue | non | Gros chantier sur `Program.cs` (306 `Run`), source de conflits ; reste un chantier à part. |
| Mode liste minimal (`RG_LIST=1`) | **oui** | Quelques lignes dans le banc ; le catalogue est généré, puis comparé par `verify.ps1`. |

## Décisions

- 2026-12-02 : `check_docs.py` bloque sur les liens, les ancres, les chemins, les symboles, les renvois `fichier:ligne` et les titres portant un plan ou un prompt. Il ne fait qu'avertir sur la taille des sections et des lignes et sur les marqueurs d'historique dans le corps du texte.
- 2026-12-02 : les renvois `fichier:ligne` sont interdits dans la doc ; on cite un symbole à la place.
- 2026-12-02 : la doc décrit l'état actuel. L'historique reste dans les commits et les plans.

## Pré-mortem

- **Le contrôle crie au loup** (faux positifs) et on finit par le contourner : une liste d'exceptions est versionnée dans le contrat, et le prompt 01 doit sortir zéro faux positif sur la liste connue.
- **La restructuration perd de l'information** (seuils, raisons) : chaque prompt de restructuration garde chaque valeur chiffrée, ce que vérifie un décompte des nombres avant/après dans le compte rendu.
- **Le catalogue généré varie d'une machine à l'autre** : les libellés ne dépendent que des données versionnées, et la génération fixe `RG_SHARD` vide.
- **Une ancre renommée casse des liens ailleurs** : `check_docs.py` les détecte, et on le relance à chaque prompt.

# Contrat — liste des retraits

Lu par les prompts 01 et 02.

## Fichiers produits par le prompt 01 (dossier du plan)

- `controles-avant.txt` : sortie de `RG_LIST=1`, sans `--bench` puis avec `--bench`, un libellé par ligne, triés en ordre ordinal, sans le préfixe `LIST  `. Deux sections, `# suite` puis `# banc`.
- `retraits.md` : première ligne `Validé : non`. Seul l'utilisateur écrit `Validé : oui` ; il peut barrer ou modifier des lignes avant de valider. Puis un tableau par catégorie :

| Élément (chemin, `Classe` ou `Classe.Méthode`, libellé de contrôle) | Catégorie | Preuve (grep, appelant absent, contrôle qui couvre) | Action | Docs à corriger |

## Catégories

- `mort` : type ou méthode jamais appelé, ou scénario non enregistré.
- `doublon` : même contrôle enregistré deux fois, ou cas déjà couvert par un autre contrôle, que la colonne Preuve nomme.
- `étude` : contrôle derrière une variable d'étude (`RG_TRACKSIDE_STUDY`).
- `migration` : équivalence avec un ancien calcul ou de vieilles clés, ou reste « à réécrire sur Sebring ». Action `garder` si le contrôle protège encore une donnée livrée ; la Preuve dit laquelle.
- `jamais lancé` : test Python, script Godot ou contrôle de doc absent de toute passe.
- `doc` : symbole cité dans un `.md` mais absent du code (erreurs actuelles de `tools/check_docs.py`).
- `donnée` : fichier de `testdata/`, `targets/`, `variants/`, `replays/` ou `fingerprints/` que plus aucun code ne lit.
- `stabilité` : défaut de test à corriger à la source (dossier temporaire hors `HeadlessEnvironment.UniqueName`, par exemple dans `AcousticFieldScenarios`).

## Actions

- `supprimer` : le code, son enregistrement, ses données et ses citations dans les docs.
- `rebrancher` : enregistrer le scénario mort dans le registre de son domaine, s'il passe.
- `brancher` : réservé aux tests Python et aux scripts Godot, exécuté par les prompts 07 et 08.
- `corriger` : réservé aux catégories `doc` et `stabilité`.
- `garder`.

Les tests Python qui échouent sont classés dans `jamais lancé`, avec l'une de ces actions :
- `supprimer` (test obsolète) ;
- `brancher` (passe, ou dépend d'une ressource absente : il se saute alors avec une raison) ;
- `garder` avec la mention « échec réel : <message> ». Un échec réel n'est jamais corrigé dans ce plan.

## Règles

- Aucun retrait choisi sur un critère de durée (aucune mesure).
- Un contrôle `RunTuned` n'est jamais classé ici : le prompt 06 s'en charge.
- Les modes outils (`--…`) ne sont jamais classés ici : les prompts 04 à 06 s'en chargent.

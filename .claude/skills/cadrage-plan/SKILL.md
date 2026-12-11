---
name: cadrage-plan
description: Cadre une nouvelle fonctionnalité avant écriture de plan : symptôme, critère de réussite mesurable, périmètre, options comparées, décision de l'utilisateur. Produit une fiche de cadrage dans docs/plans/etudes/ que /write-plan reprend. Usage : /cadrage-plan <besoin en quelques mots> ou /cadrage-plan <fiche existante> pour la compléter.
---

# Cadrer une fonctionnalité

Ce skill ne rédige pas de plan et ne touche pas au code. Il produit une **fiche de cadrage** qui répond sans ambiguïté à : quel problème, pour qui, comment saura-t-on que c'est réussi, quelle solution, et qu'est-ce qui est exclu. `/write-plan` part de cette fiche, n'a plus à poser ces questions et tourne alors en Sonnet plutôt qu'en Opus : c'est la seule source du cadrage. Passer le statut à « décidé (<option>) » dès que l'utilisateur a tranché.

Session : **Sonnet, thinking medium** (Opus seulement si le choix d'architecture est difficile et que Sonnet a échoué deux fois). Lecture du dépôt par sous-agents `Explore` Haiku, jamais par exploration directe. Règles générales : `AGENTS.md` ; conventions de plan : `docs/plans/README.md`.

## 1. Entrée

Lire la demande. Si elle nomme un fichier, un symbole ou un scénario, le noter ; sinon, poser une seule question : « Quel fichier, symbole ou scénario est concerné, ou quel comportement observes-tu ? ». Ne pas explorer pour deviner.

## 2. Questions groupées (une seule `AskUserQuestion`)

Poser seulement ce qui manque, et proposer des options quand c'est possible :

1. **Symptôme** : ce qui ne va pas aujourd'hui, en jeu ou en chiffres. Refuser la formulation « ajouter X » : demander ce que X doit corriger.
2. **Réussi si** : un critère mesurable (scénario headless et valeur, tolérance) **et** un essai en jeu (voiture, circuit, manœuvre, ce qui doit se sentir).
3. **Priorité** en cas de conflit : fidélité physique, ressenti, coût CPU, durée du chantier.
4. **Hors périmètre** : ce qu'on ne touche pas maintenant (véhicules, catégories, rendu, FFB matériel…).
5. **Contraintes dures** : à compléter seulement si la demande en suggère (temps réel, compatibilité des sauvegardes, clients).

## 3. Trois questions à vérifier avant les options

- Le problème est-il **mesuré** ? Si non, le premier prompt du futur plan sera la mesure : le noter.
- Que se passe-t-il **si on ne fait rien** ? Si la réponse est « rien de grave », la fonctionnalité est peut-être à reporter.
- Quel est le **plus petit changement** qui permettrait de juger ? C'est le premier incrément.

Remonter au besoin : demander « pourquoi ? » jusqu'au symptôme, deux ou trois fois au plus.

## 4. État existant

Lancer des sous-agents `Explore` Haiku, un par question indépendante, en parallèle. Consigne : « conclusion en 10 lignes maximum : fichiers, symboles (`Classe.Méthode`), conventions de signe et d'unités, ce qui existe déjà ; aucun numéro de ligne ni extrait de code ». Cette section de la fiche est le point de départ de `/write-plan`, qui ne réexplore que ce qu'elle ne couvre pas : la rendre complète, en symboles qui ne se périment pas. Lire soi-même seulement les plages que la décision exige. Ne pas lancer de sous-agent pour moins de trois recherches.

## 5. Options

Deux ou trois, toujours dont :
- **la plus simple** qui pourrait suffire ;
- **la demande telle quelle** ;
- **la référence du domaine** (modèle utilisé en simulation ou dynamique du véhicule, avec source : publication, ouvrage, documentation). Recherche web `standard` si la connaissance ne suffit pas ; `extended` seulement si le résultat est mince.

Ordre d'examen :
1. **Éliminatoires** : règles de `docs/ARCHITECTURE.md`, physique pure (aucun effet synthétique), tenue à 2 000 Hz et du FFB temps réel, sortie identique au bit quand le nouveau bloc est absent. Une option qui en viole une est écartée sans autre analyse.
2. **Comparaison** des survivantes sur les critères qui les départagent, selon la priorité de la fiche : gain attendu sur « réussi si », coût (nombre de prompts, part Sonnet), risque (inconnues, scénarios menacés), réversibilité.
3. **Inconnue décisive** : si une mesure ou un essai changerait le choix, ne pas trancher au jugé. Noter l'expérience la moins chère qui départage.

## 6. Décision

Présenter à l'utilisateur, en texte court : besoin reformulé, tableau des options (une ligne chacune), recommandation, ce qu'elle laisse de côté, objections éventuelles. **Attendre sa décision.** Challenger ne veut pas dire refuser : chaque objection s'appuie sur un fait (mesure, code, coût, source) et propose une alternative.

## 7. Pré-mortem

Sur l'option retenue : « le plan est fini, le résultat déçoit : pourquoi ? ». Chaque cause plausible devient un critère de sortie, un scénario, une mesure préalable ou un `— essai en jeu`. Consigner les causes dans la fiche.

## 8. Fiche

Écrire `docs/plans/etudes/cadrage-<chantier>.md` (en français, sans code recopié, 1 à 2 pages) :

```markdown
# Cadrage : <chantier>

**Statut** : en attente de décision | décidé (<option>) | abandonné
**Date** : AAAA-MM-JJ

## Symptôme
## Réussi si
- Scénario / mesure : …
- Essai en jeu : …
## Priorité et hors périmètre
## Contraintes dures
## État existant (fichiers et symboles, sans numéros de ligne ; repris par /write-plan)
## Options
| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
## Option retenue et pourquoi
## Mesures préalables (premier prompt du plan si le problème n'est pas mesuré)
## Pré-mortem : causes et contre-mesures
## Questions ouvertes
```

Ne pas créer de worktree ni de branche : la fiche est une étude, elle se commit seule (`docs(etude): cadrage <chantier>`) si l'utilisateur le demande.

## 9. Compte rendu (5 lignes au plus)

Chemin de la fiche ; option recommandée et statut de la décision ; inconnue décisive éventuelle ; questions restantes ; étape suivante : `/write-plan <chantier>` une fois la décision prise, et seulement quand le plan sera lancé ensuite (au plus 2 plans écrits non commencés : la fiche décidée attend sans se périmer).

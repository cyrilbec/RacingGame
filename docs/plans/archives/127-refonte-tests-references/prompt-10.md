# Prompt 10 — Retrait des simulations couvertes

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-couverture.md](contrat-couverture.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-portage.md](contrat-portage.md).

- **Porte** : si `couverture.md` ne contient pas la ligne `Exceptions acceptées : oui`, rendre `Bloqué (attente d'acceptation des exceptions par l'utilisateur)` sans rien modifier.
- **Objectif** : retirer de l'ancienne suite les sites `course:` couverts et les sites `retire:` listés par `couverture.md`, rien d'autre.
- Fichiers de départ : `couverture.md` (liste des sites), `inventaire-restes.tsv`, `src/RacingGame.Physics.Headless/Registres/*Checks.cs`, `src/RacingGame.Physics.Headless/Program.cs` (appels `Register`), `src/RacingGame.Physics.Headless/gel.txt`, `controles-avant.txt`. Le sous-agent ne cherche rien d'autre.
- **À faire** : pour chaque site listé, retirer la ligne de registre, le libellé de `gel.txt`, les classes de scénarios plus citées par personne (`git mv` dans `Harness` si un projet de tests en dépend encore, suppression sinon), les données devenues orphelines ; un registre vide disparaît avec son appel. Statut `retire` dans l'inventaire. Corriger les citations de docs (`grep` du libellé et de la classe).
- **Ne pas** : retirer un site dont le statut n'est pas `couvert`, `couvert-par-test` ou `retire:` accepté ; toucher aux sites `reste` ; modifier une course ou une tolérance.
- **Contrôles** : build Release de Headless et de `RacingGame.sln` ; `RG_LIST=1` (suite et `--bench`) : l'écart à `controles-avant.txt` est exactement l'ensemble des libellés `migre` ou `retire` ; `RG_ONLY=gel` ; `./tools/test.ps1 -Palier reference -Only <un fragment par domaine retiré>` ; `python -I tools/check_plans.py`.
- **Critère de sortie** : commit `test(plan 127): retrait des simulations couvertes`. Acquis : sites et libellés retirés, registres supprimés, libellés restant dans `RG_LIST` (doit être 0 hors sites `reste` propres au prompt 11, sinon la liste).

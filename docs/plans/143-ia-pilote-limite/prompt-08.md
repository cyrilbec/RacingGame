# Prompt 08 — Génération des 16 couples

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-generation.md](contrat-generation.md).

- **Condition d'entrée.** La branche `feature/ia-indycar-rythme` est terminée et fusionnée ici : `git merge-base --is-ancestor feature/ia-indycar-rythme HEAD` rend 0, et l'index porte la ligne « Fusion IndyCar faite ». Sinon : `Bloqué (information manquante : fusion de feature/ia-indycar-rythme)`. Ne pas fusionner soi-même.
- Objectif et périmètre : enveloppes et lignes de tous les couples du contenu, avec le tableau final. Aucun changement du pilote.
- IndyCar à Long Beach : ses parts (0,92 ; 0,72) avaient été baissées à cause de pneus qui surchauffaient, défaut corrigé depuis. Repartir aussi de celles de la qualification (1 ; 0,85, `.tune` `-qualification`) et livrer le meilleur des deux relais valides.
- Fichiers de départ : `src/RacingGame.AI/Limit/LimitRevisions.cs` (`LimitRevisions.Current`), `src/RacingGame.DevTools/AiLimitTool.cs`, `docs/mesures/ia-lignes.md`.
- Étapes :
  1. `./tools/test.ps1 -Palier architecture -Only LimitRevision`. La fusion a pu changer la sonde, l'optimiseur ou le pilote : augmenter chaque révision dont les sources ont changé, puis mettre à jour le test de garde.
  2. Compiler en Release, puis `--ai-envelopes --force`.
  3. Un circuit à la fois, en arrière-plan, journal dans `artifacts/ia-limite/` : Long Beach, Sebring, Road Atlanta, Daytona. Commande : `dotnet run --project src/RacingGame.DevTools -c Release --no-build -- --ai-limit --stage <id>`. Prévoir 1 h 20 à 2 h par circuit. Attendre la notification de fin ; aucune autre charge sur la machine.
  4. Un commit par circuit terminé. Interruption : relancer la même commande, elle reprend.
  5. Un couple sans cran 1 ni 2 : baisser `LimitLevel.CommonUse` selon le contrat, puis relancer les seuls couples du cran 2. Un couple qui reste en échec est livré avec son verdict, en pilote historique.
  6. `--ai-limit --report docs/mesures/ia-pilote-limite.md`.
- Règles :
  - ne pas modifier le pilote, ses gains, les étapes de l'outil ni les scénarios. Une erreur de l'outil = `Bloqué (échec : …)` ;
  - le journal ne se lit que par filtre (couple, statut, durée).
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only LignesApprises` ; `-Palier reference -Only IaLimite`.
- Critère de sortie : 16 lignes dans le tableau, chacune avec un cran et une raison en cas de repli ; aucun fichier périmé ; Cup à Sebring au cran 1. Le compte rendu donne les crans par circuit, l'écart à la pole des deux couples connus et la durée totale.

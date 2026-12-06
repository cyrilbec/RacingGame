# Contrat — preuves du plan 73

Lu par les prompts 02 et 08. Échelle : `.claude/skills/auto-plan/preuves.md`.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | aucune exception transitoire | N1 | `RG_ONLY=aucune exception transitoire` | PASS (liste vide) | échoue, liste du contrat-inventaire | non |
| 2 | aucun champ lu par Unreal seul | N1 | `RG_ONLY=champs lus par les deux clients` | PASS | échoue | non |
| 3 | Godot ne lit pas les réglages de vue hors vue | N1 | `RG_ONLY=Godot lit les réglages de vue` | PASS | échoue | non |
| 4 | lectures de la vue inchangées côté hôte | N2 | `RG_ONLY=champs consommés\|client factice\|adversaires\|équivalence\|architecture` | PASS, mêmes libellés qu'avant | PASS | non |
| 5 | le client Godot compile | N1 | `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q` | 0 erreur | 0 erreur | non |
| 6 | suite complète | N2 | `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` | 0 échec | 0 échec | machine |
| 7 | plans valides | N1 | `python -I tools/check_plans.py` | 0 erreur | 0 erreur | non |

Rouge avant vert (prompt 02) : les scénarios 1 à 3 sont lancés sur la base (code d'avant le prompt 03) et échouent chacun pour la raison annoncée, le compte rendu donne le nombre d'entrées listées.

## Essai final

Aucun test Godot n'est lancé par les agents : tout ce qui suit se contrôle en jeu sous Godot, après la fusion de la campagne.

- Rétroviseurs : réglage gauche, droit et central dans le launcher, retrouvé en jeu ; mouvements de vue à 0 % et 200 %.
- Porte-clés : balancement en virage, identique à avant (Porsche 992 Cup, Imola).
- Adversaires : trois adversaires sous la pluie (saleté, mouillé), après contact si des dégâts sont publiés.
- Lots résiduels : les champs de `contrat-inventaire.md` (colonne Lot 06 et 07), un par un.
- Godot et Unreal ouverts en même temps, chacun avec son dossier utilisateur : aucune gêne.

Indicateur indirect déjà contrôlé : build du client, scénarios d'équivalence de l'hôte (valeurs publiées identiques) et scénarios 1 à 3.

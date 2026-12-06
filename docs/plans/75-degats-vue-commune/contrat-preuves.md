# Contrat — preuves du plan 75

Lu par les prompts 02 et 06. Échelle : `.claude/skills/auto-plan/preuves.md`.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | champs `Damage` lus par les deux clients | N1 | `RG_ONLY=dégâts lus par les deux clients` | PASS, décisions en attente listées | échoue, liste du contrat-inventaire | non |
| 2 | dégâts des adversaires constatés et gardés | N1 | `RG_ONLY=dégâts des adversaires` | PASS | échoue (section absente de `docs/degats.md`) | non |
| 3 | lectures et équivalences inchangées | N2 | `RG_ONLY=champs consommés\|client factice\|équivalence dégâts\|adversaires\|architecture` | PASS, mêmes libellés | PASS | non |
| 4 | le client Godot compile | N1 | `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q` | 0 erreur | 0 erreur | non |
| 5 | Unreal compile et ses tests passent | N1 | `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1` | code 0 ; Unreal absent : `AVERT` | idem | machine |
| 6 | Unreal lit les champs (plan 72) | N1 | `RG_ONLY=champs consommés (Unreal)` | PASS, `Damage.*` absent de `UnrealNotRead` | PASS | non |
| 7 | hôte, physique et session inchangés | N1 | `git diff --stat <base>...HEAD -- src/RacingGame.Host src/RacingGame.Physics src/RacingGame.Session src/RacingGame.Host.Native` | vide (aucune version d'API, aucun banc) | vide | non |
| 8 | suite complète | N2 | `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` | 0 échec | 0 échec | machine |
| 9 | plans valides | N1 | `python -I tools/check_plans.py` | 0 erreur | 0 erreur | non |

Rouge avant vert (prompt 02) : les scénarios 1 et 2 sont lancés sur la base et échouent chacun pour la raison annoncée ; le compte rendu donne le nombre de champs listés.

## Essai final

Aucun test Godot n'est lancé par les agents : tout ce qui suit se contrôle en jeu, après la fusion de la campagne.

- Godot : Porsche 992 Cup, Imola, dégâts en mode `Full` ; choc frontal puis choc de roue ; ouvrir la surface choisie : écrasement, moteur, liquide, crémaillère, roue, voyant suivent le choc ; valeurs de la scène (becquet, aileron, formes `dmg_<zone>`) inchangées.
- Unreal : même manœuvre, mêmes valeurs affichées qu'en Godot (comparer deux relevés après le même choc rejoué).
- Godot et Unreal ouverts en même temps, chacun avec son dossier utilisateur : aucune gêne.
- Décisions en attente (U1, U2…) : à trancher par l'utilisateur, jamais exécutées par le plan.

Indicateur indirect déjà contrôlé : build des deux clients, scénarios 1 à 3 et 6, hôte inchangé.

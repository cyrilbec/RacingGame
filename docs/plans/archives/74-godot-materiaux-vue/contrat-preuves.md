# Contrat — preuves du plan 74

Lu par les prompts 02 et 11. Échelle : `.claude/skills/auto-plan/preuves.md`. Libellés : [contrat-regles.md](contrat-regles.md).

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | Godot ne lit plus `materials_look.json` hors liste justifiée | N1 | `RG_ONLY=Godot ne lit pas materials_look` | PASS | échoue, liste des lectures | non |
| 2 | rôles égaux au classement de Godot (5 circuits) | N2 | `RG_ONLY=rôles de la description` | PASS, 5 circuits | échoue (listes vides) | non |
| 3 | valeurs égales aux valeurs de Godot (5 circuits) | N2 | `RG_ONLY=valeurs de la description` | PASS, 5 circuits | échoue | non |
| 4 | Unreal lit les clés publiées | N1 | `RG_ONLY=Unreal lit la description` | PASS | échoue | non |
| 5 | JSON natif égal à la description | N2 | `RG_ONLY=rôles et valeurs de la description` | PASS | échoue | non |
| 6 | description existante inchangée | N2 | `RG_ONLY=équivalence scène\|description de scène\|frontière\|architecture` | PASS, mêmes libellés | PASS | non |
| 7 | scripts Unreal valides | N1 | `python -I -m py_compile tools/unreal/<fichier>.py` pour chaque fichier modifié | 0 erreur | 0 erreur | non |
| 8 | le client Godot compile | N1 | `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q` | 0 erreur | 0 erreur | non |
| 9 | suite complète | N2 | `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` | 0 échec | 0 échec | machine |
| 10 | plans valides | N1 | `python -I tools/check_plans.py` | 0 erreur | 0 erreur | non |

Rouge avant vert (prompt 02) : les scénarios 1 à 5 sont lancés sur la base et échouent chacun pour la raison annoncée ; le compte rendu donne le nombre de lectures (1), de listes vides (2, 3) et de clés absentes (4, 5). Écart zéro : le prompt 02 relève les listes en appliquant les anciennes expressions de Godot aux noms du GLB, pas le code testé.

## Essai final

Aucun test Godot ni Unreal n'est lancé par les agents : tout ce qui suit se contrôle à la main, après la fusion de la campagne.

- Godot, Imola, Sebring, Road Atlanta (voiture Porsche 992 Cup) : herbe, sol de terre (`RATL_DIRT`), murs, drapeaux, traînées, nœuds masqués (`TREESHADOWS`) identiques à avant à l'œil.
- Godot, Long Beach et Daytona : eau de ville et jets de fontaine, lumières de ponts, matériaux opaques et route.
- Unreal réimporté (`./tools/unreal/prepare.ps1 -Force`) : sur Road Atlanta, `RATL_DIRT` en sol et `TREESHADOWS` absent ; sur Sebring, drapeaux et traînées ; les effets déclarés `[moteur]` dans `UnrealNotRead` relevés un par un.
- Godot et Unreal ouverts en même temps, chacun avec son dossier utilisateur : aucune gêne.

Indicateur indirect déjà contrôlé : build du client, scénarios 1 à 6, `py_compile` des scripts Unreal, suite headless.

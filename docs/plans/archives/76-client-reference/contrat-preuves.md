# Contrat — preuves du plan 76

Lu par les prompts 03 et 09. Échelle : `.claude/skills/auto-plan/preuves.md`.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | ctypes depuis les en-têtes, tailles exactes | N2 | `RG_ONLY=client de référence : liaison` | PASS | échoue (module absent) | non |
| 2 | chaque feuille de la vue classée | N2 | `RG_ONLY=client de référence : couverture` | PASS (0 chemin non classé) | échoue (client absent) | non |
| 3 | API seule : aucun fichier, symbole ou jeton interdit | N2 | `RG_ONLY=client de référence : API seule` | PASS | échoue (exports non appelés) | non |
| 4 | tous les besoins couverts | N2 | `RG_ONLY=client de référence : besoins` | PASS (0 absent, 0 manque) | échoue, liste de `contrat-manques.md` | non |
| 5 | contrat inchangé pour Godot et Unreal | N2 | `RG_ONLY=natif :\|frameview\|champs consommés\|frontière\|équivalence\|architecture` | PASS | PASS | non |
| 6 | le client Godot compile | N1 | `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q` | 0 erreur | 0 erreur | non |
| 7 | suite complète | N2 | `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` | 0 échec ; durée de la suite notée (ajout du client) | 0 échec | machine |
| 8 | banc, si l'hôte a changé | N2 | même commande avec `--bench`, un contrôle à la fois | pas de `FAIL` ; `AVERT` signalé | non applicable | machine |
| 9 | documents et plans valides | N1 | `python -I tools/check_plans.py` puis `python -I tools/check_docs.py` | 0 erreur | 0 erreur | non |

Rouge avant vert : les scénarios 1 à 4 sont lancés sur la base (avant le prompt qui les rend verts) et échouent chacun pour la raison annoncée ; le compte rendu donne le nombre de besoins `absent` et `manque` au prompt 06. Un client Python qui ne se lance pas (Python absent, DLL non produite) est un échec, jamais un saut.

## Essai final

Aucun test Godot ni Unreal n'est lancé par les agents. À contrôler en jeu après la fusion de la campagne :

- Godot : un tour d'Imola, rien ne change à l'œil ; rien de lu en plus (build du client et scénarios d'équivalence déjà verts).
- Unreal : reconstruction sur le nouvel en-tête `rg_frame_view.h`, si l'hôte a reçu des champs ; un tour d'Imola.
- Godot et Unreal ouverts en même temps : aucune gêne.
- Hors périmètre, à contrôler en jeu par l'utilisateur : audio FMOD, volant et retour de force sur le même hôte (bench après toute modification de `RacingGame.Host`).

Indicateur indirect déjà contrôlé : scénarios 1 à 5, build du client Godot, banc de l'hôte.

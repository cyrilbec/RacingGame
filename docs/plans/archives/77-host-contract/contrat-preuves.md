# Contrat — preuves du plan 77

Lu par les prompts 02, 09, 13, 14, 15 et 16. Échelle : `.claude/skills/auto-plan/preuves.md`. Fragment des scénarios de ce plan : `contrat d'hôte`.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | le contrat n'est que données et interfaces, sans référence | N1 | `RG_ONLY=contrat d'hôte : assemblage` | PASS | échoue (projet absent) | non |
| 2 | clients et adaptateur ne référencent que le contrat (fermeture, csproj) | N1 | `RG_ONLY=contrat d'hôte : références` | PASS | échoue (Godot et natif référencent Host) | non |
| 3 | aucun jeton interdit dans contrat, clients, adaptateur | N1 | `RG_ONLY=contrat d'hôte : jetons` | PASS | échoue (adaptateur et clients : types de l'hôte) | non |
| 4 | une seule implémentation par interface, dans l'hôte | N2 | `RG_ONLY=contrat d'hôte : interfaces` | PASS | échoue (aucune interface) | non |
| 5 | aucune exception sans plan | N1 | `RG_ONLY=contrat d'hôte : aucune exception` | PASS | échoue tant que les tables ne sont pas vides | non |
| 6 | la racine charge l'hôte et partage l'identité des types du contrat | N2 | `RG_ONLY=contrat d'hôte : composition` | PASS | échoue (racine absente) | non |
| 7 | 0 octet par `Tick` et par lecture de vue, contre le contrat seul | N2 | `RG_ONLY=contrat d'hôte : 0 octet\|frontière : client factice` | PASS | échoue (client factice sur Host) | non |
| 8 | ABI et empreintes inchangées | N2 | `RG_ONLY=natif :\|frameview\|champs consommés\|équivalence\|architecture\|frontière` | PASS | PASS | non |
| 9 | le client Godot compile contre le contrat seul | N1 | `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q` | 0 erreur | 0 erreur | non |
| 10 | DLL native : 34 exports, nom et chemin inchangés, fumée de création | N2 | `./tools/native/publish-host.ps1` puis `python -I tools/native/smoke-host.py` | code 0 ; `rg_host_create` non nul, 10 ticks, `rg_host_destroy` | DLL actuelle : fumée à écrire | non |
| 11 | Unreal compile contre la nouvelle DLL | N1 | `./tools/unreal/build.ps1` | 0 erreur ; Unreal absent : `AVERT` | idem | non |
| 12 | suite complète | N2 | `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` | 0 échec ; durée notée | 0 échec | machine |
| 13 | banc de l'hôte | N2 | même commande avec `--bench`, un contrôle à la fois | pas de `FAIL` ; `AVERT` signalé | non applicable | machine |
| 14 | plans et documents valides | N1 | `python -I tools/check_plans.py` puis `python -I tools/check_docs.py` | 0 erreur | 0 erreur | non |

Rouge avant vert : les lignes 1 à 5 sont lancées sur la base au prompt 02 et échouent chacune pour la raison annoncée ; les lignes 6, 7 et 10 au prompt qui les écrit. Un scénario qui passe sur la base, un filtre vide ou une publication non exécutée (MSVC ou Python absent) est un échec, jamais un saut.

## Essai final

Aucun test Godot ni Unreal n'est lancé par les agents. À contrôler en jeu après la fusion de la campagne :

- Godot : démarrage normal (le contrat et `RacingGame.Composition.dll` se chargent dans le même contexte ; sinon question ouverte Q2), un tour d'Imola, menus, rejeu, pare-brise sous la pluie, tableau de bord, porte-clés, rien ne change à l'œil ; rien de plus lent (vitesse d'images et temps de chargement).
- Unreal : reconstruction contre la nouvelle DLL, un tour d'Imola, rejeu ; `RacingGame.Host.Native.dll` inchangé de nom et de chemin.
- Godot et Unreal ouverts en même temps : aucune gêne. Volant et retour de force sur le même hôte : sensation inchangée (banc déjà exécuté).
- Launcher : ne référence que le contrat (`Graph`, « frontière : launcher », « contrat d'hôte : références des clients »).

Indicateur indirect déjà contrôlé : lignes 1 à 14, y compris le banc.

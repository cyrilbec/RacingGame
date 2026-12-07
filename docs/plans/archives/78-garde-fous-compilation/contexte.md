# Contexte — plan 78 « garde-fous-compilation »

Jamais lu par un prompt.

## Fiche de cadrage

- Symptôme : la campagne 68-77 est livrée « Fait » mais rouge (31 contrôles headless en échec, build Unreal cassé), et l'architecture cible (« l'hôte calcule, le client applique », même interface pour Godot et Unreal) n'est tenue que par des scénarios et des tables d'exceptions : rien n'empêche à la compilation un client de lire l'hôte par réflexion, d'ajouter une référence, ou d'ajouter un membre de contrat sans export C.
- Réussi si : suite headless complète verte, `tools/unreal/build.ps1` vert, aucune table d'exception (`ZeroAllowed` comprise) ; chaque garde-fou G1 à G7 prouvé par un build négatif (projet temporaire qui le viole et dont le build échoue avec le diagnostic attendu).
- Priorité : sûreté de l'architecture > durée du chantier.
- Hors périmètre : déplacer la présentation dans l'hôte et retirer les menus (plan 79), matériaux génériques (plan 80) ; leurs violations entrent dans le fichier de dettes, étiquetées par plan.

## Constats (relevé du 6 décembre 2026, branche `campagne/clients-68-72`)

- Build .NET vert (0 avertissement). Suite headless : 31 échecs. `tools/unreal/build.ps1` : 2 erreurs UHT. `check_plans` : 0 erreur.
- Causes localisées : voir [contrat-echecs.md](contrat-echecs.md).
- Pas d'analyseur Roslyn, pas de générateur de source, pas de `Directory.Build.targets` ; `src/Directory.Build.props` met `TreatWarningsAsErrors`. `rg_frame_view.h` est généré (`NativeHeaderWriter`, comparé par le scénario « en-tête à jour ») ; `rg_host.h` est écrit à la main ; 34 exports `[UnmanagedCallersOnly]` sans table qui les relie au contrat. Unreal : avertissements par défaut d'UBT.
- Le graphe autorisé des projets est codé en dur dans `ArchitectureScenarios.cs` (table `Graph`, l.15).
- Godot et le launcher chargent la racine de composition par réflexion (`HostComposerLoader`, `LauncherHost`) : la sortie de l'hôte est copiée à côté du client, donc rien n'empêche aujourd'hui `Type.GetType("RacingGame.Physics…")`.

## Décisions

- Garde-fous à la compilation plutôt que scénarios : un scénario se contourne en ajoutant une exception ; un build rouge ne se livre pas. Les scénarios restent pour prouver que chaque garde-fou mord (builds négatifs).
- Dettes : les violations existantes au moment de poser un garde-fou vont dans `src/garde-fous-dettes.txt`, chaque ligne étiquetée `[plan 79-…]` ou `[plan 80-…]` ; une entrée qui ne viole plus rien est une erreur de build (le fichier ne peut que rétrécir) ; le plan 80 supprime le fichier.
- Chargement de la composition : projet `RacingGame.Host.Loader` (référence le contrat seul) ; plus aucune réflexion dans les clients, ni dans le contrat.
- `ZeroAllowed` : traitée comme une table d'exceptions (règle « pas d'exception » de l'utilisateur) : sessions factices supplémentaires qui provoquent chaque état. Si l'utilisateur la refuse : retirer les prompts 06 et 07 et l'indiquer ici.
- Pas de test Godot ni Unreal en jeu par les agents (campagne) : builds seulement ; l'utilisateur teste à la fin des plans 78 à 80.

## Pré-mortem

- Garde-fou qui ne mord pas (cible MSBuild jamais importée par Godot.NET.Sdk, analyseur non référencé) → builds négatifs du prompt 09, un par garde-fou, sur un projet Godot.NET.Sdk aussi.
- Garde-fou désactivé localement (`NoWarn`, `#pragma`, `ImportDirectoryBuildTargets=false`) → G7.
- Base verte obtenue en affaiblissant un scénario → scénarios intouchables sauf valeurs périmées listées dans contrat-echecs.md.
- Allocation réintroduite par les gardes → banc au prompt 05 et à la finalisation.

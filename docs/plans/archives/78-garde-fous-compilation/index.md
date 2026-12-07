# Chantier « garde-fous-compilation » — index

Orchestrateur : Haiku, thinking low

Objectif : remettre la branche de campagne au vert (suite headless, build Unreal, aucune table d'exception), puis rendre l'architecture cible impossible à violer sans que le build échoue (garde-fous G1 à G7, prouvés par builds négatifs).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 78-garde-fous-compilation

## Règles communes

- Branche `campagne/clients-68-72`, worktree `C:\Projets\RacingGame-campagne` ; plans suivants : 79 puis 80, dans cet ordre.
- Les scénarios ne s'affaiblissent pas : seules les valeurs périmées listées dans [contrat-echecs.md](contrat-echecs.md) changent ; aucune entrée de table d'exception ajoutée ; une violation existante au moment de poser un garde-fou va dans `src/garde-fous-dettes.txt`, étiquetée `[plan 79-…]` ou `[plan 80-…]`.
- Aucun test Godot ni Unreal en jeu par les agents : builds seulement (csproj Godot, `tools/unreal/build.ps1`) ; l'utilisateur teste à la fin du plan 80.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète aux prompts 08 et 15 ; banc aux prompts 05 et 15 (`exclusif machine`).
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Contrats figés

- [contrat-echecs.md](contrat-echecs.md) : les 31 échecs de la base, causes localisées, traitement et prompt.
- [contrat-zero.md](contrat-zero.md) : sessions factices qui vident `ZeroAllowed`.
- [contrat-gardes.md](contrat-gardes.md) : catégories de projets, garde-fous G1-G7, codes, dettes, preuves.

## Acquis

- Prompt 01 : valeurs périmées du contrat corrigées (TyresView 1880, WeatherFxView 44, SimulationFault 14, KeychainContacts exclu) ; build Unreal vert.
- Prompt 02 : égalité explicite `SameAs` sur les types à tableau en ligne (DamageState, VehiclePresentation, VehicleFrame, OpponentState, PublishedStep…), Equals et GetHashCode des records délégués ; les 11 contrôles verts.
- Prompt 03 : publication NativeAOT réparée (exports, racine Composition.Native) ; client de référence conduit au clavier ; besoins reclassés sans seuil affaibli (constantes en non_nul, contrôle `nul` pour embrayage et boîte par défaut) ; kind 7 inconnu ; 33 contrôles verts.
- Prompt 04 : plus d'`InternalsVisibleTo` dans le contrat ni dans Host.Native ; architecture, rôles et 0 octet par Tick verts ; fichiers scindés sous le plafond ; AOT des 3 projets ; `Keychain.Squash` publié ; attente `long_beach/water` réordonnée (même contenu). Reporté à 06-07 (session factice dédiée) : `OpponentExtras.WingDetached` et `Scatter.DebrisCount` ; `frontière : champs consommés` et `aucune exception sans plan` restent rouges jusque-là.
- Prompt 05 : 0 octet par Tick (gerbe et bas-côtés sur un travailleur réutilisé, préréglage lu hors du fil du moteur, pendule du porte-clés sans énumérateur) ; banc 10/10 sans AVERT (physique 1000,1 pas/s, FFB 360/s). Régression FFB du prompt 04 corrigée (horloge de l'hôte partagée par les points et l'export, `9406b190`).
- Prompt 06 : sessions factices Replay, Lap, Crash, Heat, Fault, Camera (cache par script, chacune sous 30 s de calcul) ; ZeroAllowed réduite de 30 à 14 entrées ; WingDetached et DebrisCount écrits par Crash ; champs protégés de base lus par « champs consommés » ; session Heat par contenu de test (seuils de surchauffe abaissés, session seule).
- Prompt 07 : sessions factices Hot (rejeu chaud, véhicule de test sous testdata/vehicules), Controls (clavier, rapport refusé) et Rain (piste détrempée, IA, balai au ressort abaissé, FFB simulé) ; `ZeroAllowed` et `Marginal` supprimées ; `Surface.WaterFilm.AccelXMps2` calculé depuis la force spécifique latérale ; hook interne `HostOptions.WiperSpecsOverride`. À surveiller : `PublishToSend*` dépend de l'ordonnancement des fils.
- Prompt 08 : point vert atteint : suite headless complète 513/513 (180 s), build Unreal vert, `check_docs` à 0 erreur.
- Prompt 09 : scénario « garde-fous : » (20 cas, 30 s) posé, témoins verts, 17 cas rouges attendus jusqu'au prompt 14 ; interfaces fixées pour 14 : `check-boundary.ps1 -Path` et `GardeFousScenarios.Violations(racine)` ; garde-fous C# à placer sous `src/`.
- Prompt 10 : G1 actif (`ProjectGraph.props` source unique, `RG0001` au build, `RG1000` pour dette mal formée ou périmée) ; garde-fous 9/20 verts. 4 dettes FMOD (liaisons du SDK compilées depuis fmod/) étiquetées plan 79, qu'aucun prompt du 79 ne retire : à traiter au plan 79.
- Prompt 11 : G2 actif (`RS0030` sur la catégorie client), chargeur commun `RacingGame.Host.Loader`, réglages du launcher passés par `ILauncherServices` (2 exports de plus à prévoir au prompt 13), aucune dette ; exception au seul `SetDllImportResolver` pour le projet Godot (code généré par le SDK), interdit dans les sources écrites par « architecture ».
- Prompt 12 : G5 actif (`RacingGame.Analyzers` sur contrat et natif, `RG1005` non désactivable, `contrat-utilitaires.txt` fermé, dettes lues par `Debts.cs`) ; « garde-fous » 13/20 verts.
- Prompt 12 : 8 dettes `RG1005` (`DashboardView`, `StageView`, `StageInfo.OverlayReady`) au lieu de `IPresentationServices` (aucun membre à corps) ; elles et les 4 dettes FMOD ne sont reprises par aucun prompt du plan 79 : à y ajouter avant de le lancer.
- Prompt 13 : G3 et G4 actifs (`[NativeExport]`, `RG1003`/`RG1004` sur `Host.Native`, `RG0004` ; régénérer par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`) ; dettes : 249 lignes au maximum (G7).
- Prompt 13 : 237 dettes `RG1003` au plan 79, dont launcher, commandes et contenu client (`IHostControls`, `ILauncher*`, `IContentSource`) : couverture par le plan 79 à vérifier avant de le lancer.
- Prompt 15 : finalisation ; suite headless 514/514 et `RG_ONLY=garde-fous` verts ; build Unreal vert ; banc de cadence sans AVERT (4 contrôles) ; documentation des règles G1-G7 (`docs/ARCHITECTURE.md`, `AGENTS.md`) ; plan archivé.
- Prompt 14 : G6 actif (`tools/unreal/check-boundary.ps1` en tête de `build.ps1`, `RacingGameStrict.h` en premier dans chaque `.cpp`, C4061/C4062 en erreur ; en-têtes moteur fautifs pré-inclus avant le pragma) ; G7 écrit ; « garde-fous » 20/20, build Unreal vert.

## Prompts

- [Prompt 01 — Valeurs périmées et build Unreal](prompt-01.md) — Fait
- [Prompt 02 — Égalité sur les tableaux en ligne](prompt-02.md) — Fait — dépend de 01 — vague 1, parallélisable avec 03
- [Prompt 03 — Publication native et client de référence](prompt-03.md) — Fait — dépend de 01 — vague 1, parallélisable avec 02
- [Prompt 04 — Architecture et frontière](prompt-04.md) — Fait — dépend de 02, 03
- [Prompt 05 — Zéro octet par Tick](prompt-05.md) — Fait — dépend de 04 — exclusif machine (banc)
- [Prompt 06 — Sessions factices multiples (rejeu, tour, choc, défaut, caméra)](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Sessions factices (sec, pluie, aéro, divers), table supprimée](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Point vert](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Scénario « garde-fous » par builds négatifs (en échec)](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — G1 : graphe des projets à la compilation](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — G2 : chargeur commun, clients sans réflexion](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Analyseur, contrat sans logique (G5) et dettes](prompt-12.md) — Fait — dépend de 11
- [Prompt 13 — Parité contrat ↔ API C et en-têtes (G3, G4)](prompt-13.md) — Fait — dépend de 12
- [Prompt 14 — G6 et G7 : frontière Unreal, garde-fous actifs partout](prompt-14.md) — Fait — dépend de 13
- [Prompt 15 — Finalisation](prompt-15.md) — Fait — dépend de 14 — exclusif machine (banc)

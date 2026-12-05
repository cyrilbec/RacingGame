# Chantier « headless déterministe » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt (le prompt 06 y ajoute seulement des lignes au tableau « Correspondance des contrôles »).

## Demande

Tests headless plus efficients et déterministes (indépendants de la machine) ; les règles du projet peuvent évoluer. D'abord confié à un agent autonome unique (prompt 01) ; puis, sur consigne de l'utilisateur, l'agent arrête après référence, audit, conception et premier lot, et découpe le reste en prompts lancés par `/launch-plan`.

## Faits établis (2026-12-05, machine de référence : 16 processeurs logiques, SDK 10.0.404, Windows 11)

### Référence (commit 5a37872, Release)

Passe séquentielle = programme principal puis un processus par circuit (`--stage`), l'un après l'autre.

| Passe | Durée murale | Contrôles | Somme des durées | Échecs |
|---|---|---|---|---|
| repos 1 | 950,4 s (principal 817,2 ; imola 126,7 ; sebring 3,1 ; daytona 1,9 ; long_beach 1,5) | 432 (420 + 9 + 1 + 1 + 1) | 939,5 s | 7 |
| repos 2 | non faite : lancée sur un binaire copié hors du dépôt (822 s, 58 échecs d'environnement, non comparable), relancée puis interrompue sur consigne | | | |
| charge (16 brûleurs) | non faite (même raison) : couverte par la passe `charge` de la preuve (prompts 08, 09, 11) | | | |
| répartition de `verify.ps1` (8 lots + 4 longs + 3 lots par circuit, puis 10 isolés ; saute « IA : chrono optimal d'Imola ») | 187,7 s (lots 130,9 ; isolés 56,8) ; 24 processus | 431 | — | 7 (les mêmes) |
| **après le prompt 01** : suite complète par le lanceur, 16 processus, une commande | **204,4 s** (÷ 4,65) ; chemin critique `calibrage réel … cup : wet` 130 s en parallèle (55 s seul) | 421 bloquants + 11 au banc | 2 242 s (contention) | 7 (les mêmes) |

Le compteur `$expectedIsolated = 9` de `verify.ps1` était faux : 10 contrôles portaient « hors lot parallel ». La passe répartie ne couvre pas tout (chrono optimal d'Imola sauté) ; la nouvelle suite est complète pour une durée voisine. Ciblé au prompt 01 (13 contrôles de la boucle et du chrono optimal) : deux passes, la seconde mélangée et en `fr-FR`, zéro écart d'empreinte.

Échecs préexistants (identiques au repos) : `json : … empreintes` (empreinte de `stage:daytona`), `host : gamehost` (« aucun verrou dans RacingGame.Host : LinkEndpoint.cs »), `architecture` (taille : `VehicleSimulator.Tires.cs` 522 lignes, `VehiclePackageDefinition.cs` 501), `options : écriture` (réouverture), `options : équivalence magasins` (`session.rubber`), `habitacle sombre : visual.cabinLighting` ×2 (« ambientColor mal convertie »).

Constat d'environnement : `FrontendContentScenarios` l. 37, `FrontiereRejeuScenarios` l. 208, `GameHostScenarios` l. 184 cherchent `content/` en remontant depuis le dossier du binaire. Un binaire copié hors du dépôt fait échouer 58 contrôles (passe 2 recommencée pour cette raison) ; le lanceur utilise le binaire du dépôt, sans effet sur la suite.

### Plus longs contrôles (repos 1)

Voir `contrat-audit.md`, section « Prompt 06 ». Cinq contrôles dépassent 45 s (82, 64, 61, 55, 48 s) : avec un processus par contrôle, ils bornent la durée murale.

### Sources de non-déterminisme relevées

- Horloge murale décisive : boucle temps réel (attentes `Thread.Sleep`, cadence mesurée), défaut de simulation (35 ms réels), fraîcheur des axes rapides (20 ms réels), budget en secondes du chrono optimal (`MaxSeconds` : arrêt selon la vitesse de la machine), pas d'images des contrôles d'hôte et de frontière par `Thread.Sleep`, attentes `DateTime.UtcNow` jusqu'à 60 s.
- Seuils de durée dans la suite : `pare-brise simulé : budget` (≤ 2,5 ms), `émissions : coût` (< 3 % du pas), p99 de retard, cadences FFB et physiques.
- Machine : sorties qui impriment µs, p50/p99, nombre de pas parallèles (fonction de `ProcessorCount`) ; dossier temporaire fixe `rg-native2-catalog` ; culture de la machine (`fr-FR` ici) pour l'affichage et l'analyse.
- État partagé entre contrôles d'un même processus : champs statiques mutables (`CabinVibrationScenarios`, `CalibrationQss`, `FfbPhysicsScenarios.SettingsOverride`, `FrontiereClientScenarios`, `LinkScenarios`, `NativeHostScenarios`, `RainAudioScenarios`) ; `RG_SHARD` changeait donc les voisins d'un contrôle.
- Compilation à niveaux : l'allocation d'objets non échappés n'est supprimée que dans le code optimisé (niveau 1) ; une mesure d'allocation faite avant la recompilation (retardée sous charge) peut varier. À trancher par mesure (prompts 02 et 06).

## Conception

- **Taxonomie** : bloquant (`Run`), réglage (`RunTuned`, `ECART` en chantier), banc (`Bench`, verdict propre à la machine, hors suite). Une valeur propre à la machine s'affiche sur une ligne `~`, hors empreinte.
- **Lanceur** : un processus par contrôle (isolement total des états statiques et des dossiers de travail), file dynamique, plus longs d'abord d'après la passe précédente, `RG_JOBS` = processeurs logiques par défaut, banc à 1. Verdict et empreinte (SHA-256 de la sortie normalisée) écrits pour chaque contrôle : base de la preuve. Démarrage d'un processus non mesuré à part (les contrôles courts affichent 0,0 à 0,1 s, démarrage compris dans la durée du processus) ; le cumul de 2 242 s en parallèle contre 940 s séquentiels vient surtout de la contention (16 processus, contrôles eux-mêmes parallèles) : `RG_JOBS` à régler au prompt 06.
- **Temps** : `TimeProvider` (BCL) injecté aux seuls points de production qui lisent l'horloge pour décider ; `IDeadlineWaiter` laisse une horloge virtuelle servir les échéances de la boucle (calcul aussi rapide que la machine, résultat indépendant d'elle). `VirtualClock` libre (attente d'un état) ou pas à pas (`Run`), `SteppingClock` pour un budget en durée.
- **Banc** : les mesures de cadence, de retard et de coût gardent leurs seuils, s'exécutent seules (`--bench`), et chacune garde à côté un contrôle bloquant de la logique en temps virtuel. Les contrôles d'allocation restent bloquants.
- **Garde** : contrôle d'architecture sur l'IL (membres refusés, adaptateurs déclarés avec raison).
- **Gains attendus** : la somme des durées (~940 s) répartie sur 16 processus, bornée par le plus long contrôle (~82 s) et par les contrôles eux-mêmes parallèles (adversaires, chrono optimal) : durée murale visée 150 à 250 s, soit ÷ 4 à ÷ 6 contre 950 s séquentiel ; mesuré 204 s après le prompt 01. Scinder les cinq contrôles de plus de 45 s rapproche la borne de 30 s.
- **Ordre des lots** : lanceur et premiers contrôles en temps virtuel (fait) → scripts (08, d'abord : sans `RG_SHARD`, `verify.ps1` est inutilisable) → temps virtuel par familles de fichiers (02 à 04, fichiers disjoints, séquentiels car un seul build et `Program.cs` partagé) → bancs et lignes `~` (05) → efficacité (06, après stabilisation pour mesurer juste) → garde (07, une fois les violations retirées) → preuve (09) → règles (10) → finalisation (11).

## Portabilité entre processeurs (analyse)

- `MathF`/`Math` transcendantes (`Sin`, `Cos`, `Exp`, `Pow`, `Atan2`…) : appel à la bibliothèque C du système (UCRT sous Windows), qui choisit une variante FMA3 selon le processeur ; deux processeurs x64 récents (FMA3) suivent le même chemin, un processeur sans FMA3 ou un autre système (glibc) peut différer au dernier bit. Non réductible sans changer les empreintes du solveur (réimplémentation) : documenté, commande de comparaison fournie.
- FMA implicite : RyuJIT ne contracte pas `a*b+c` ; aucun `FusedMultiplyAdd` dans `src/`. Mais `float.Lerp` et `VectorN.Lerp` passent par `MultiplyAddEstimate`, fusionné avec FMA (mesuré au prompt 09, section suivante).
- SIMD : `Vector<float>` dans `TrackWaterState` et `TrackRubberState` ; la largeur (8 avec AVX2, 4 sans) change l'ordre des réductions et le partage vecteur/reste : écarts attendus dans la passe `isa`, et sur une machine sans AVX2. `Vector3`/`Vector128` : opérations élément par élément, même résultat.
- JIT à niveaux : n'affecte pas les valeurs flottantes ; affecte les allocations mesurées (voir plus haut).

## Prompt 09 : preuve (2026-12-05)

Machine chargée par les travaux de l'utilisateur (Unreal, 5 à 11 cœurs par moments) ; `RG_JOBS=8`, priorité inférieure à la normale, 6 brûleurs en passe `charge`, tous arrêtés. Preuve réduite à la demande de l'utilisateur en cours de prompt.

- Première preuve (commit 0d30709, 433 contrôles, `artifacts/headless-proof/prompt09-a/`), durées en secondes et écarts : `repos1` 313/0, `repos2` 364/0, `charge` 503/0, `melange` 542/1, `repos3` 398/1, `repos4` 344/0, `repos5` 196/0, `fr` 247/1, `tr` 181/17, `inverse` 253/0, `isa` 276/55, `jobs1` 1587/0, `affinite2` 1303/0.
- Après corrections (commit 862a755, 435 contrôles, `prompt09-b/`) : `repos1` à `repos5` 286, 252, 305, 309, 218 ; `charge` 424 ; `affinite2` 1395 ; ordre mélangé (graine 373978165) et `tr-TR` à 6 processus 289 : 0 écart partout, mêmes 7 échecs préexistants.
- Non relancés après les corrections : `jobs1`, `inverse`, `isa`, passe complète `fr-FR`, `melange` en culture invariante (contrôles corrigés comparés en `RG_ONLY`, invariante, `tr-TR`, `fr-FR` : 0 écart sur 20).
- Cause de l'échec d'allocation (6 256 et 3 432 octets) : une collecte de fond ajoute jusqu'à un quantum à `GC.GetAllocatedBytesForCurrentThread` d'un fil sans allocation (programme d'essai : 57 mesures fausses sur 2 000 avec GC concurrente, 0 hors premier tour sans). Correction : `ConcurrentGarbageCollection` false au banc, `DOTNET_gcConcurrent=1` pour les processus `--bench`.
- `isa` : 54 écarts dus à `float.Lerp`/`VectorN.Lerp` (139 remplacements dans une copie jetable de `src/`, contrôles compris, par `MathF.FusedMultiplyAdd(a, 1 - t, b * t)` : empreintes de référence retrouvées sans AVX2), 1 à la somme `evaporatedV` de `TrackWaterState` (largeur de `Vector<float>`). Seul `DOTNET_EnableAVX2=0` change ces résultats ; `DOTNET_EnableFMA=0` seul ne change rien.
- Proposition non appliquée (décision à prendre) : ce remplacement en production (environ 100 appels) rendrait les empreintes du solveur identiques avec et sans FMA sans changer celles d'ici ; il demanderait une garde contre le retour de `Lerp`.

## Décisions

- 2026-12-05 : preuve du prompt 09 réduite à la demande de l'utilisateur (volets non relancés ci-dessus) ; le prompt 11 relance la preuve.
- 2026-12-05 : pas de `global.json` : figer le SDK casserait la chaîne Godot .NET et d'autres machines ; l'en-tête des résultats et la commande « seconde machine » imposent même commit et même `dotnet --version`.
- 2026-12-05 : culture invariante imposée au démarrage du banc (`HeadlessEnvironment.Apply`) ; `RG_CULTURE` ne sert qu'à la preuve.
- 2026-12-05 : le banc n'est pas retiré du flux : `verify.ps1 -Bench`, obligatoire après une modification temps réel, FFB ou coût (règle d'`AGENTS.md`, prompt 10).
- 2026-12-05 : écart au format : prompt 01 exécuté par une session Opus autonome (audit et conception nécessaires au découpage), conservé `Fait` ; prompts 02 à 11 au format standard, orchestrateur Haiku.

## Correspondance des contrôles

| Avant | Après | Assertions |
|---|---|---|
| (nouveaux, prompt 09) | `preuve : mesure d'allocation exacte sous collectes forcées…`, `preuve : empreinte d'une sortie indépendante de la culture d'affichage` | ajouts ; les deux échouent sans les corrections |
| `rejeu de la spéciale indépendant de la cadence de lecture` (doublon d'Imola) | `imola_2024 : franchissements chronométrés et rejeu de la spéciale` | mêmes (même méthode, mêmes données) |
| `<circuit> : …` lancé par `--stage` dans un processus par circuit | un contrôle par circuit dans la suite (`RegisterStage`) | mêmes |
| 10 contrôles `RunIsolated` « (mesuré seul, hors lot parallel) » | `Bench(...)`, même libellé sans le suffixe | mêmes seuils |
| `Fréquence physique 2 000 Hz` (temps réel, 1 990 à 2 010 pas/s) | bloquant en temps virtuel (mêmes bornes, lots de 2 pas exacts) + `Bench` `… temps réel` (mêmes bornes) | mêmes, plus `AchievedBatchHz == 1000` |
| `Rattrapage borné après un retard à 400 Hz` | temps virtuel | plus stricte : 15 lots en retard exactement |
| `IA : chrono optimal, … budget` (« durée de 0,8 s », `ElapsedSeconds < 30`) | `SteppingClock(.3)` | plus stricte : arrêt `time` après 1 itération exactement |
| `calibrage réel : porsche_992_gt3_cup : wet` | `… : wet : slick` + `… : wet : pluie` | mêmes bandes et bornes : W1, W3, W5, W11 au slick ; toute autre bande du groupe `wet` au pneu pluie (slick sec remesuré pour le dénominateur), « non mesurée » compris |
| `adversaires parallèles : identiques au bit à la série (31 adversaires …, 3 s)` | `… (30 adversaires IA, …, 3 s)` + `… (31 adversaires IA dont un hors route, série forcée, …)` | mêmes : comparaison série / parallèle et pas parallèles > 0 ; comparaison, pas en série > 0 et aucun pas parallèle |
| `pneus pluie : composés par nom, … fenêtre de température, aquaplanage à 1,5 mm` | `… grip …, aquaplanage à 1,5 mm (Porsche)`, `… fenêtre de température après 120 s d'appui (Porsche)`, `… grip …, aquaplanage à 1,5 mm (Mercedes-AMG GT3)` | mêmes, mêmes seuils (appui de 120 s sur la Porsche seule, comme avant) |
| `fiche cible comportementale : g latéral établi, freinage 250 à 80 km/h, tour d’Imola` | `… g latéral établi, freinage 250 à 80 km/h` + `… tour d’Imola` | mêmes gardes |
| `adversaires : charge sur circuit (…, réparti et en peloton, sans seuil)` | `… (…, réparti, sans seuil)` + `… (…, en peloton, sans seuil)` | 0 octet par disposition, mêmes mesures |

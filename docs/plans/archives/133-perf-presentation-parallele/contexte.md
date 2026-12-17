# Chantier « perf-presentation-parallele » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Source : fiche de campagne `artifacts/perf-affichage/fiche.md` (dépôt principal, hors Git) et plan 6 de la feuille de route de la même campagne. Plan conditionnel, écrit en avance : il dépend des plans 128 (socle des réglages) et 129 (allocations), intégrés à `campagne/perf-affichage` avant son lancement ; le prompt 01 le vérifie.

## Faits établis (2026-12-16)

- Fiche : `_Process` C# de présentation médiane 3,1 ms, p99 6,8 ms sur le fil principal de Godot (Sebring, cockpit, 3440×1440, Haut) ; cible de campagne 8,3 ms par image. Plafond d'un gain de parallélisation de la fiche : ≈ 3 ms, une image de retard d'affichage.
- `GameHost.Tick` exécute, sur le fil principal, une phase d'hôte (rejeu, audio, interpolation, caméra, météo, `FrameViewBuilder.Fill`) puis la boucle des 22 modules de `HostFeatures.All`. Les budgets déclarés de ces modules (`HostFeatureEntry`) totalisent ≈ 1,05 ms, dont 785 µs pour `scatter`, qui a déjà son travailleur (`ScatterPublisher`, `VergePublisher` et `RoadMapFolder` utilisent `BackgroundWorker`). Le reste du `_Process` (≈ 2 ms) est du code de client qui appelle l'API Godot : il ne peut pas sortir du fil principal. Le gain atteignable est donc probablement faible : d'où le prompt de mesure en tête et l'abandon documenté sous 1 ms.
- Le client appelle `host.Tick(delta, ref _view)` puis lit `_view` et `host.Buffers` dans la même image (`RacingGameRoot._Process`) ; l'export natif `Tick` (Unreal) a la même sémantique. Les comptes de la vue indexent des tampons de `HostBuffers` (points de traces, particules, objets de bord de piste) : une vue en retard d'une image avec des tampons de l'image courante serait incohérente.
- `BackgroundWorker` (`Presentation/`) : un fil, une action fixée à la construction, aucun objet par lancement ; sert de brique au pipeline.
- Règles : « API Godot seulement sur le thread principal », « chaque état partagé a un seul écrivain » (`docs/ARCHITECTURE.md`, « Règles de threads »).
- Machine : Unreal plante au démarrage (D3D12, préexistant) ; sessions voisines qui chargent la machine : les mesures comparent A/B dans la même session.

## Décisions prises seul (2026-12-16)

- Révision après contre-lecture : ressenti de l'image de retard retiré du prompt 05 (« essai en jeu ») et laissé à l'« Essai final » ; trois tests de concurrence ajoutés (stress, échec du travailleur, `Dispose` et changement d'essai).

- Pipeline **partiel** (seuls les blocs des modules `Worker` ont une image de retard, le reste de la vue reste à l'image courante) plutôt que vue entière retardée : les modules qui écrivent `HostBuffers` ou dont l'hôte lit l'état restent `Main`, ce qui évite la double mise en tampon de `HostBuffers` et garde la caméra et les comptes cohérents. Plus simple, plus réversible (un module revient `Main` par une ligne).
- Aucun changement de contrat ni de client : la copie des blocs Worker de l'image N-1 se fait dans la vue du client à l'intérieur de `Tick`. Unreal en profite par la DLL native sans lecture supplémentaire ; aucune formule recopiée.
- Réglage `PresentationThreading` (rang 121, réservé par la feuille de route), appliqué par l'hôte, préréglages 1/1/1/0 (Ultra privilégie la latence), effet au prochain départ. Réversible : si l'A/B du prompt 07 ne confirme pas le gain, il est livré à 0 partout.
- Pipeline actif seulement avec une horloge de boucle réelle (pas de `SteppedHost`, pas de `OfflineStep`, pas de `MeasureFeatures`) sauf option de test explicite, pour que les scénarios existants gardent leurs valeurs attendues et leur déterminisme.
- Seuil de décision : `G ≥ 1 000 µs` avec `G = min(banc, trace) − 50 µs` (formule dans le contrat) ; les deux estimations indépendantes évitent un `go` sur un chiffre isolé.
- Pas de banc de cadence au sens de la boucle temps réel (aucun fichier de la boucle, du FFB ni de DirectInput touché), mais le prompt 07 exécute les bancs de fréquence par défaut et compare `FIL pas physiques par image` : un fil de plus peut gêner la simulation.
- Écart au sens strict d'`AGENTS.md` (banc obligatoire après modification de la boucle temps réel) : aucun fichier de la boucle n'est touché, mais le pipeline ajoute un fil ; le banc de cadence est donc placé au prompt 07 (critère 9), comparé à la base (commit de synchro) et à HEAD, et non après chaque modification.
- Un seul niveau (pas de variantes de pipeline) ; deux images de retard ou plus : hors périmètre.
- Aucun sous-agent Opus : la mesure et la conception tiennent dans Sonnet ; prompt 05 en `high` pour les invariants, prompt 06 de revue en `high`.
- Abandon : `Fait` du prompt 02 avec `Conclusion : abandon` (ou liste Worker vide) ; le prompt 02 réécrit lui-même les prompts 03 à 07 en `Abandonné` (seule écriture d'index permise à un prompt, révision après contre-lecture), le 08 archive sans code. Sans code, pas d'essai en jeu ni de fusion de code (la fusion du seul dossier de plan archivé suit la procédure de `/launch-plan`).

## Mesure (prompt 02)


Session Bureau à distance (RDP, `qwinsta` sans `>console`) : écart accepté ; temps absolus de trace peu fiables, décision prise sur `G_banc` (banc headless) avec `G_trace` en contrôle. Charge CPU au départ : 1 %. Plans intégrés : 128, 129, 130 ; 131 et 132 parqués (non fusionnés). Sebring sec Haut, 1920x1080, écran 32 Hz, 40 s ; `FIL image` médiane 8,16 ms (122,5 i/s), `FIL process` médiane 1,09 ms (p99 5,01).

## Banc « hôte : coût par module » (µs, moyenne / p99)

tyres 2,34/7,8 ; opponents 5,91/14,6 ; spray 1,96/7,0 ; weather 1,76/10,1 ; surface 0,31/2,5 ; hud 3,30/15,2 ; dashboard 12,91/69,6 ; camera 0,57/3,7 ; weather-fx 0,31/2,4 ; effects 2,54/5,3 ; sky 2,00/12,1 ; seasons 0,14/0,6 ; lamps 0,44/2,3 ; render-schedule 0,08/0,4 ; effects-textures 0,62/0,4 ; particles 1,35/6,2 ; verge 0,20/1,4 ; scatter 9,75/376,8 ; birds 2,34/8,1 ; wake 0,14/0,4 ; driver 1,91/5,5 ; wipers 0,18/0,8 ; windscreen 0,05/0,1.

**Somme des 23 modules : ΣB = 51 µs** (tous modules confondus).

## Trace (`<Classe>.Publish` inclusif, ms par seconde de trace -> T en µs par image = ms/s x 1000 / 122,5)

windscreen 49 -> 400 (écrit `HostBuffers` : Main, B1) ; lamps 22 -> 180 ; dashboard 15 -> 122 ; wipers 13 -> 106 ; scatter 12 -> 98 (`HostBuffers` : Main) ; tyres 1 -> 8 ; effects 1 -> 8 ; autres 0. `GameHost.Tick` inclusif : 195 ms/s (inclut physique, audio, etc.) ; `RacingGameRoot._Process` : 650 ms/s (CPU échantillonné, non comparable à la médiane `FIL process`).
**Somme des Publish, tous modules confondus : ΣT = 113 ms/s = 922 µs par image.**

## Décision

Borne supérieure (tous les modules supposés Worker, ce qui est faux : windscreen, scatter, particles, verge, effects-textures, birds écrivent `HostBuffers`, critère B1) : `G_banc = 51 - 50 = 1 µs`, `G_trace = 922 - 50 = 872 µs`. Le classement fin B1 à B4 ne peut donc que réduire `G` : `G = min(...) = 1 µs` au plus, très inférieur à 1 000 µs. Les deux estimations concordent (pas de divergence RDP).

Conclusion : abandon
Modules Worker : (liste vide)

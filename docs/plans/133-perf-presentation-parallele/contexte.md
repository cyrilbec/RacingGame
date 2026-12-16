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

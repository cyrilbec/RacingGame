# Contrat de conception — perf-presentation-parallele

Lu par les prompts 02 à 07. Vocabulaire : image N = Nᵉ appel de `GameHost.Tick` qui remplit la vue ; **Phase A** = tout `Tick` sauf les modules `Worker` ; **Phase B** = `Publish` des modules `Worker` ; **module** = entrée de `HostFeatures.All`.

## A. Réglage (prompt 04)

| Élément | Valeur |
|---|---|
| `HostRenderSetting.PresentationThreading` | rang 121 (rang réservé par la campagne ; aucun autre rang touché) |
| Choix | `0` « Synchrone », `1` « Parallèle (une image de retard) » |
| Préréglage (`Auto`) | Bas 1, Moyen 1, Haut 1, Ultra 0 ; mêmes valeurs pour les deux moteurs |
| Application | `RenderSettingTable.AppliedByHost` (l'hôte l'applique, aucun `case` de client) ; lu une fois à la composition, effet au prochain départ |
| Aide (`OptionHelp`) | description : prépare une partie de la présentation (tableau de bord, HUD, météo…) pendant l'affichage de l'image précédente ; ces éléments ont une image de retard. Coût : un cœur de plus sollicité. |
| Chemin à suivre | tout fichier qui cite `MirrorCadence` (plan 128, `git grep -l MirrorCadence src tests`) reçoit l'équivalent pour `PresentationThreading`, sauf les `case` de client |

## B. Classement des modules et décision (prompt 02)

Un module est **`Worker`** si les quatre critères sont vrais, sinon `Main` :
1. il n'écrit ni ne lit `HostBuffers` (grep `Buffers` dans sa classe) ;
2. aucun code hors de sa classe, de `HostFeatures.cs` et des tests n'utilise ses membres (grep du nom de classe : `Tick`, `GameHost.*`, `Feature<T>()`, `Weather`, `Birds`…), car le client ou l'hôte les lirait pendant la Phase B ;
3. aucun module `Main` ni `Tick` ne lit les blocs `FrameView` qu'il écrit (grep `view.<Bloc>`, `Built.<Bloc>`) ; si un module `Main` en lit un, le lecteur et lui restent `Main`, ou le lecteur devient `Worker` aussi (il passe après lui dans l'ordre du registre) ;
4. aucune des fonctions du `HostFeatureContext` alimentées par le client (`ViewerIsoPosition`, `UserSettings`, `ScatterRadiusMeters`, `CycleCameraView`, `GroundHeightIso`) n'est appelée dans son `Publish`.

Mesures, par module `m` Worker : `B(m)` = moyenne en µs du banc « hôte : coût par module » ; `T(m)` = temps inclusif de `<Classe>.Publish` dans la trace (`speedscope_top.py`, ms par seconde de trace) × 1000 / images par seconde (1000 / médiane `FIL image` en ms), en µs par image (0 si la fonction n'apparaît pas).
`S` = 50 µs (copie de la vue et des blocs, jointure). `G_banc = ΣB − S`, `G_trace = ΣT − S`, **`G = min(G_banc, G_trace)`**. **`G ≥ 1 000 µs` : `Conclusion : go`** ; sinon **`Conclusion : abandon`**.

## C. Squelette posé par le prompt 03 (comportement inchangé)

- `enum FeaturePlacement { Main, Worker }` et paramètre final `FeaturePlacement Placement = FeaturePlacement.Main` de `HostFeatureEntry`.
- `HostOptions.PresentationPipeline` : `bool?`, `internal init`. `null` : selon le réglage ; `true`/`false` : imposé. `OfflineStep` et `MeasureFeatures` forcent le mode synchrone.
- `GameHost` : `internal long PipelineRuns` (Phases B exécutées par le travailleur), `internal int PipelineThreadId` (`Environment.CurrentManagedThreadId` du travailleur à sa dernière exécution, 0 sinon), `internal long PipelineWaitTicks` (ticks `Stopwatch` d'attente à la jointure). Valent 0 au squelette.
- `GameHost.PipelineWorkerHook` : `internal Action<long>?`, appelé par le travailleur au début de chaque Phase B avec le numéro de l'exécution ; sert aux tests (retard aléatoire, blocage, exception). Jamais assigné en jeu ; non appelé au squelette.

Neuf tests (`tests/RacingGame.Host.Tests/PresentationParalleleTests.cs`, collection `Allocations`, préfixe de nom « présentation parallèle : », hôte réel Sebring comme `AllocationsHoteTests`, `SteppedHost`, 130 images de chauffe puis 300 images, vues copiées octet par octet) :

| Test | Contenu | Au squelette |
|---|---|---|
| `Blocs_worker_en_retard_d_une_image` | deux séquences (synchrone puis pipeline) de mêmes commandes ; pour i ≥ 1, octets des blocs Worker de la vue i du pipeline = ceux de la vue i-1 du synchrone ; garde : au moins 20 images où ces octets diffèrent entre deux images synchrones consécutives, sinon échec « séquence sans variation » | rouge |
| `Reste_identique_au_synchrone` | tout octet de la vue i hors blocs Worker est identique entre pipeline et synchrone | vert |
| `Sans_allocation` | 0 octet sur 1 800 images à 60 i/s virtuelles (`UpdateControls` + `Tick`), pipeline imposé | vert |
| `Travaille_hors_du_fil_principal` | `PipelineRuns ≥ 290`, `PipelineThreadId` ≠ fil du test et ≠ 0 | rouge |
| `Synchrone_hors_temps_reel` | avec `OfflineStep`, `PipelineRuns == 0` même si `PresentationPipeline = true` | vert |
| `Registre_des_modules_worker` | `HostFeatures.All` avec `Placement == Worker` = liste `Writes` des modules Worker de `mesure.md` | rouge |
| `Stress_travailleur_retarde` | au moins 5 000 images, pipeline imposé ; `PipelineWorkerHook` attend un délai pseudo-aléatoire (graine fixe, 0 à 2 ms, une exécution sur quatre) ; mêmes comparaisons d'octets que `Blocs_worker_en_retard_d_une_image` et `Reste_identique_au_synchrone` sur toutes les images, `PipelineWaitTicks > 0` | rouge |
| `Echec_du_travailleur_repli_synchrone` | `PipelineWorkerHook` lève une exception à l'exécution 50 : aucune exception ne sort de `Tick`, exactement une entrée de journal de niveau Error (`HostOptions.Log`), `PipelineRuns` ne croît plus ensuite, et les blocs Worker des images suivantes sont identiques à la séquence synchrone (sans retard) | rouge |
| `Dispose_pendant_le_travail_et_changement_d_essai` | (1) `PipelineWorkerHook` bloque le travailleur sur un verrou de test ; `Dispose` de l'hôte rend la main en moins de 1 s ; (2) sur un autre hôte, `Commands.Send(HostAction.ResetAttempt)` en cours de séquence : à la première image du nouvel `AttemptId` (`AttemptChanged`), les blocs Worker sont ceux du synchrone à cette même image (aucun bloc de l'ancien essai) | rouge |

Les blocs Worker sont ceux de `artifacts/perf-presentation/mesure.md` (compte rendu du prompt 02, ligne `Modules Worker`) ; le test en écrit la liste en constante et un `switch` qui rend les octets de chaque bloc.

## D. Séquence du pipeline (prompt 05)

Actif si `PresentationPipeline == true`, ou `null` avec le réglage effectif à 1 ; jamais avec `OfflineStep` ni `MeasureFeatures` ; **seulement avec une horloge de boucle réelle** (jamais avec `SteppedHost`) sauf `true` explicite. Inactif : code actuel, ordre des modules inchangé, résultat identique au bit.

Classes nouvelles : `PresentationPipeline` (`src/RacingGame.Host/Presentation/`, un `BackgroundWorker` existant, aucun objet par image) et `PipelinedBlocks` (même dossier : `Copy(in FrameView from, ref FrameView to, ReadOnlySpan<string> blocks)`, un `case nameof(FrameView.X)` par bloc, affectations explicites). Un seul état partagé : la vue privée `_ahead`, écrite par le travailleur, lue par le fil principal seulement quand le travailleur est inactif. Le fil du travailleur n'écrit jamais dans la `FrameView` du client ni dans `HostBuffers`.

`Tick(N)` en pipeline :
1. **Jointure** : attendre `IsIdle` du travailleur (`SpinWait` puis `Thread.Yield`, sans verrou ni allocation), cumuler l'attente dans `PipelineWaitTicks` ; une `Failure` du travailleur est journalisée une fois (niveau Error) et bascule définitivement en synchrone.
2. Phase A de l'image N comme aujourd'hui, avec les modules `Main` dans l'ordre du registre ; `Reset` des modules (`IResettableFeature`) sur ce fil après la jointure.
3. Si l'image N est la première, ou si l'essai a changé (`AttemptChanged`) : Phase B de N exécutée tout de suite sur ce fil (aucun bloc d'un ancien essai affiché) ; sinon `PipelinedBlocks.Copy(_ahead → view)` des blocs Worker calculés à l'image N-1.
4. Copier la vue (Phase A) dans `_ahead`, copier les entrées de `FrameContext` de N (`PublishedStep` précédent et courant, fondu, delta, coordonnées, drapeaux de rejeu, joueur, temps avancé, pose) dans des champs, lancer le travailleur : il reconstruit `FrameContext` sur `_ahead` et appelle `Publish` des modules Worker dans l'ordre du registre.
5. Rendre la main au client : la vue contient la Phase A de N et les blocs Worker de N-1.

`Dispose` : arrêt du travailleur et attente bornée (1 s) avant de libérer les modules. Fil du travailleur : priorité normale (jamais au-dessus de la simulation). Fichiers : la logique va dans un partiel `GameHost.Pipeline.cs` (limite de 500 lignes par fichier).

## E. Liste de revue (prompt 06)

1. Le travailleur n'écrit que `_ahead` ; aucun accès à la `FrameView` du client, à `HostBuffers`, à `Presented`, aux Funcs du client.
2. `_ahead` n'est lu par le fil principal qu'après `IsIdle` ; `PipelinedBlocks.Copy` couvre exactement les `Writes` des modules Worker.
3. Changement d'essai et première image : Phase B synchrone ; `Reset` après la jointure.
4. Échec du travailleur : repli synchrone, aucune exception dans `Tick`. `Dispose` borné.
5. Aucune allocation (fermeture, `Task`, lambda capturante, boxing) dans `Tick` pipeline.
6. Aucun module `Main` ni `Tick` ne lit un bloc Worker ; aucun module Worker ne lit `HostBuffers` ni un membre lu ailleurs (critères B1 à B4 revérifiés par grep).
7. Réglage 0 ou mode forcé : chemin identique à l'ancien, au bit.
8. Aucun fichier interdit (critère 6 de `contrat-preuves.md`).

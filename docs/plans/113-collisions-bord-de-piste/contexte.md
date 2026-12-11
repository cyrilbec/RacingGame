# Chantier « collisions-bord-de-piste » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-11)

Source : `docs/plans/etudes/cadrage-collisions-bord-de-piste.md` (dépôt principal, non versionnée), complétée en session.

- **Symptôme** : la voiture traverse plots et panneaux. Seul Sebring a un manifeste physique (`trackside_physics.json`, 8 objets dont 4 mobiles : un plot, un panneau de freinage et ses morceaux) ; Daytona, Long Beach et Road Atlanta n'ont que visuels et murs (`obstacles.json`).
- **Réussi si** : scénario « choc plot / panneau » (plot projeté dans une plage de vitesse et de distance, voiture peu ralentie ; panneau intact à basse vitesse, cassé à haute vitesse) ; option coupée = sortie identique au bit à « sans manifeste » ; banc 2 000 Hz sans `AVERT` sur chaque circuit. En jeu, sur les 4 circuits, Godot et Unreal : plot projeté, panneau intact puis cassé avec débris et particules, poteau ou mur dur sans casse.
- **Priorité** : coût CPU, puis ressenti, puis fidélité physique.
- **Hors périmètre** : dégâts carrosserie, sons d'impact, multijoueur et replays (non retenus par l'utilisateur à la question de périmètre ; seuls débris et particules ont été ajoutés au périmètre).
- **Décisions de l'utilisateur** : panneau cassé = corps libres au sol (les morceaux du profil) ; remise en place au redémarrage de session ; client Unreal inclus (demande explicite).

## Faits établis (2026-12-11, explorations Haiku)

- Plan 105 a déjà réalisé l'option B de la fiche : `MobileObjectWorld` (`src/RacingGame.Session/MobileObjectWorld*.cs`) intègre des corps mobiles avec sommeil, rupture par force moyenne fenêtrée (`breakForceN`, `forceWindowSeconds`) en morceaux (`Separate`), publication `TracksideObjectView` (bits actif / endormi / cassé), affichage Godot (`TracksideField.Dynamic.cs`). `Reset` remet les poses initiales (`PhysicsSession.cs:~268`). Aucune allocation par pas.
- Test voiture / mobiles : boucle sur tous les corps avec rejet par sphère englobante (`MobileObjectWorld.Contacts.cs`), paires corps / corps en O(n²). Pas de grille : sans risque pour quelques dizaines d'objets, à mesurer au-delà.
- Générateur `tools/content/trackside/build_physics_pilot.py` + `pilot_inventory.py` : classification lexicale (cone, bollard, marker, brake.board → mobile ; sign, board, pole… → rigide), lot de corrections par circuit (`lots/sebring_physics.json`). Aucun code propre à Sebring dans les scripts.
- Données : panneaux de freinage dans `dressing.json` (Sebring 10, Road Atlanta 6, Daytona 0, Long Beach 0) ; aucun plot dans les données procédurales ; plots et panneaux éventuels dans les GLB des circuits, à inventorier (prompt 01).
- Codage en dur côté Godot : `sebring.glb`, `sebring-cone-490`, `sebring-board-590` → `brake_board_300` (`TracksideField.Dynamic.cs:~34-39`).
- Unreal : `TracksideObjectPoses` reçu (`RacingHostSubsystem.cpp:~315`) mais lu par personne ; seuls les objets statiques sont affichés (`ARacingTrackside`, HISM). Les particules passent par `FRacingNiagaraFeed` (`NS_RgParticles`).
- Particules : `ParticleSpawnView` (position, vitesse, Kind, Car, Wheel…) produites par `src/RacingGame.Host/Presentation/ParticlePublisher.cs`, qui reçoit le `FrameView` (donc les objets de bord de piste). `ParticleKind` va jusqu'à `Impact = 10`, `ParticleKinds.Count = 11`.
- Option : groupe `simulation` (`OptionCatalog.Simulation.cs`, seule `simulation.rate`), réglages `SimulationSettings` (`src/RacingGame.Frontend/Settings/SimulationSettings.cs`). Point de coupure : `StagePackage.cs:~100` (`TireBarrierManifest.Load`), résultat vide = même forme que manifeste absent.
- Banc 2 000 Hz : `RealtimeBench.Physics2000HzRealtime` sans spéciale ni manifeste ; `TracksidePilot` prend un `StageSetup` (Sebring en dur, `Program.cs:~280`) ; `HeadlessOptions` a déjà `--stage`.

## Options

| Option | Verdict |
|---|---|
| Étendre l'existant : inventaire, manifestes des 4 circuits, option, liaison client générique Godot + Unreal, débris, banc par circuit, grille si la mesure l'exige | Retenue |
| Option B de la fiche telle quelle (éveil par proximité, plafond de corps actifs, réécrits) | Écartée : redondante avec le plan 105, coût sans mesure qui le justifie |
| Mesurer puis décider | Écartée : la mesure décisive (banc par circuit) est intégrée avec une règle de décision écrite (prompt 09) |
| Solveur général (Catto / Box2D) | Écartée dès la fiche : coût CPU |

## Décisions

- 2026-12-11 : les nouveaux circuits ne reçoivent que des objets `mobile` ; pneus, glissières et poteaux restent dans `obstacles.json` (Daytona : ~3 800 pneus, ~1 700 poteaux). Raison : priorité CPU et périmètre.
- 2026-12-11 : particules de débris émises par l'hôte (`ParticlePublisher`, transition des bits publiés), jamais déduites par le client. Générateur aléatoire séparé pour ne pas décaler les autres particules.
- 2026-12-11 : grille spatiale seulement si le banc par circuit dépasse 25 µs par pas pour le monde mobile ou donne un `AVERT` (prompt 09).

## Pré-mortem

- Coût du pas sur un circuit chargé → prompt 08 (banc par circuit), prompt 09 (grille conditionnelle).
- Sortie changée option coupée → scénario d'empreinte (prompt 02).
- Objets mal classés sur les nouveaux circuits → règle de taille écrite (contrat générateur), rapport de comptes, `— essai en jeu` aux prompts 07 et 13.
- Plot trop projeté ou voiture trop freinée, seuil de casse mal réglé → plages du scénario, valeurs dans les lots, essais en jeu.
- Affichage désynchronisé entre clients → même grammaire de liaison (contrat liaison) pour Godot et Unreal.
- Particules : comptes de Kinds désalignés entre hôte, `rg_host.h` et Unreal → prompt 10 met à jour l'ABI et ses tests d'alignement.

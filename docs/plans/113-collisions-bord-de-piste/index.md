# Chantier « collisions-bord-de-piste » — index

Orchestrateur : Haiku, thinking low

Objectif : plots et panneaux percutables et cassables sur Sebring, Daytona, Long Beach et Road Atlanta, affichés dans Godot et Unreal avec éclats, derrière une option du launcher qui coupe tout (sortie identique au bit), sans dégrader la cadence de 1 000 Hz (cadence de la physique, décidée le 12-12 ; le banc `Physics2000HzRealtime` garde son nom).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 113-collisions-bord-de-piste

## Règles communes

- Le moteur des objets mobiles existe (plan 105, `MobileObjectWorld`) : l'étendre, ne pas le réécrire.
- Scénarios intouchables une fois écrits : `BordDePisteScenarios.cs` et ses seuils, `MobileObjectScenarios.cs`, `TracksideBindingScenarios.cs`.
- Aucun nom de circuit ou d'objet en dur dans le code (client, hôte, outils) ; tout vient des manifestes.
- Clients : transitions et effets déduits par l'hôte seulement ; Godot et Unreal ne lisent que le contrat de frontière.
- Validation : exception à `AGENTS.md` ; `RG_ONLY` à chaque prompt, `-Client godot` ou `-Client unreal` aux prompts client, suite complète et `-Client all` au dernier.

## Contrats figés

- [contrat-scenarios.md](contrat-scenarios.md) : scénarios de réception, plages et prompt qui écrit chacun.
- [contrat-option.md](contrat-option.md) : option `simulation.tracksidePhysics`, point de coupure, garantie au bit.
- [contrat-generateur.md](contrat-generateur.md) : classification mobile, profils, mode mobile seul, sorties.
- [contrat-liaison.md](contrat-liaison.md) : grammaire des clés de visuels et affichage Godot / Unreal.
- [contrat-particules.md](contrat-particules.md) : genre `Debris`, émission par l'hôte, ABI.
- [contrat-banc.md](contrat-banc.md) : banc par circuit et règle de grille.

## Acquis

- Prompt 01 : inventaire plots/panneaux : plots retenus sebring 1, daytona 0, long_beach 12, road_atlanta 0 ; panneaux libres retenus 0 sur les 4 circuits ; brake_board dressing sebring 10, road_atlanta 6.
- Prompt 02 : scénarios `ConeProjete`, `PanneauIntactLent`, `PanneauCasseRapide` passent (plages inchangées) après correction de `ResolveGround` (contact sur les sommets) et `braking-board` breakForceN 800 → 1180 (décision utilisateur, hors prompt). Contrôle « sillage 0 allocation » rendu stable (retente si le JIT compile pendant la fenêtre ; seuil 0 inchangé).
- Prompt 02 : AVERT de cadence **préexistant** à 1 000 Hz sur le peloton 31 adversaires (mode d'origine compris : 816 pas/s, p99 du retard 5,5 ms ; mode nouveau 984–988 pas/s, p99 5 ms ; cible p99 ≤ 1,0 ms). Non corrigé ici ; à traiter avant la clôture du plan.
- Prompt 16 : documentation mise à jour (ARCHITECTURE, README trackside, README Unreal). Validation finale non lancée (suite headless, `verify-quick -Client all`, banc 1 000 Hz par circuit) : décision de l'utilisateur, plan clos sans test. Restent à faire : AVERT de cadence 1 000 Hz préexistant (prompt 02) non corrigé ; essais en jeu Godot et Unreal sur les 4 circuits ; `NS_RgParticles` à reconstruire avant essai Unreal.
- Prompt 15 : revue par lecture ; une correction (`Lit = 0` des débris sans éclairage, `ParticleLooks.Fill`). Reste à valider en suite finale : `RG_ONLY=particules|bord de piste|natif :|options :|architecture`.
- Prompt 14 : genre Debris (11) routé Unreal (feed à 12 émetteurs, Impact non alimenté) ; `NS_RgParticles` à reconstruire (`tools/unreal/build-materials.ps1`) avant tout essai, sinon l'émetteur Debris n'existe pas. Non testé. README Unreal non mis à jour (10 genres).
- Prompt 13 : `ARacingTracksideMotion` lit les nœuds GLB `replace` de `trackside_visuals.json` et charge `SM_TS_*` ; visibilité par `IsVisible` ; test `RacingGame.Trackside.Dynamic` ajouté. Non testé : compilation, test, essai en jeu (Sebring, Road Atlanta). Les morceaux restent des cubes.
- Prompt 12 : maillages `/Game/Imported/Stages/<stage>/Moving/SM_TS_<stage>_<node>` ; table `Content/Imported/Stages/<stage>/trackside_visuals.json` (format 1) ; compte rendu `import-report.json` sous `stageRender.trackside_visuals`. Un nœud GLB regroupant plusieurs cônes donne un seul maillage (découpage par triangles non géré). Non testé : `prepare.ps1` et nombres de maillages par circuit à mesurer ; le C++ ne lit pas encore la table (prompt 13).
- Prompt 11 : émetteur `TracksideDebris` (Godot `Track/`), routé depuis `RacingGameRoot` ; collision de sol par height field suivant la voiture (champ 48 m). Non testé : compilation, taille des éclats (0,007 m, très petits), essai en jeu à Sebring.
- Prompt 09 : grille spatiale 8 m (CSR sur les poses initiales) complétée par la liste des corps réveillés ; `UseGrid` faux rétablit les boucles complètes. Non testé ; µs avant/après non mesurés. Si le banc montre que la grille n'apporte rien, annuler le commit `ac2662ad`.
- Prompt 08 : `TracksidePilot` accepte un `stageId` ; banc « banc bord de piste <stage> 1000 Hz référence/chargé » enregistré par circuit (`--bench --stage <id>`, Porsche seul). Non testé : compilation, mesures des 4 circuits et verdict de grille à faire par l'utilisateur, machine au repos.
- Prompt 07 : `DetachNode` lit `nodeName` de la clé GLB `replace` ; `AddMovingObject` prend `asset` du placement source ; plus de nom de circuit dans `TracksideField*.cs`. Non testé : seul le scénario « mobiles racines à clé replace résoluble » a tourné (PASS). Essai en jeu : Sebring puis Road Atlanta.
- Prompt 10 : `ParticleKind.Debris = 11`, API native 27 (contrôle `natif : API C` attendu 25 → 27, périmé avant ce prompt). Émission : `ParticlePublisher.ConfigureTrackside`. Référence `DebrisAbsentSansObjet` = flux vide (0 particule à 5 s) : prouve l'absence de Debris, pas que les particules de pneus sont inchangées au bit. Contrôle `natif : description du véhicule` (keychain Porsche) échoue, préexistant, non vérifié par stash.
- Prompt 06 : Daytona 129 mobiles (93 cônes, 36 panneaux libres) ; Long Beach 0 mobile, pas de manifeste (cône à 86,8 m exclu). Chargement Daytona en headless ou en jeu non contrôlé.
- Prompt 05 : manifestes Sebring (62 mobiles : 46 cônes, 15 panneaux, 1 freinage ; les 9 freinages de dressing restent rigides, décision à prendre) et Road Atlanta (0 mobile, 4 panneaux hors piste exclus). Chargement Road Atlanta non contrôlé en headless.
- Prompt 03 : option `simulation.tracksidePhysics` (défaut `true`) : `SimulationSettings.TracksidePhysics` → `GameHost.CreateCore` → `StagePackage.Load(open, tracksidePhysics)` ; option coupée = `new(obstacles, [], [], [])`, empreinte `OptionCoupee` identique. Contrôle `OptionCoupee` ne place pas la voiture sur le plot : identité seulement.
- Prompt 04 : option `--families mobile` ; ids auto `<stage>-<plot|brake|sign>-<n>` ; profil `sign-panel` ; 9 panneaux de freinage de Sebring restent rigides (contrôle `panel()`, décision à prendre aux prompts 05/06).

## Prompts

- [Prompt 01 — Inventaire des plots et panneaux des 4 circuits](prompt-01.md) — Fait — vague 1, parallélisable
- [Prompt 02 — Scénarios de réception plot et panneau](prompt-02.md) — Fait — vague 1, parallélisable
- [Prompt 03 — Option launcher « physique du bord de piste »](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Générateur : classification mobile, profil panneau, mode mobile seul](prompt-04.md) — Fait — dépend de 01
- [Prompt 05 — Manifestes Sebring et Road Atlanta](prompt-05.md) — Fait — dépend de 04 — vague 2, parallélisable
- [Prompt 06 — Manifestes Daytona et Long Beach](prompt-06.md) — Fait — dépend de 04 — vague 2, parallélisable
- [Prompt 07 — Liaison Godot générique des visuels mobiles](prompt-07.md) — Fait — non testé (975a7bec), validation demandée non faite par l'utilisateur — dépend de 05, 06 — essai en jeu
- [Prompt 08 — Banc 1 000 Hz par circuit](prompt-08.md) — Fait — non testé (899a6236), validation demandée non faite par l'utilisateur — dépend de 05, 06
- [Prompt 09 — Grille spatiale des mobiles (conditionnelle)](prompt-09.md) — Fait — non testé (ac2662ad), validation demandée non faite par l'utilisateur, verdict de grille non établi — dépend de 08
- [Prompt 10 — Particules de débris côté hôte](prompt-10.md) — Fait — dépend de 03
- [Prompt 11 — Particules de débris dans Godot](prompt-11.md) — Fait — non testé (0f19fcdb), validation demandée non faite par l'utilisateur — dépend de 10 — essai en jeu
- [Prompt 12 — Unreal : import des visuels mobiles](prompt-12.md) — Fait — non testé (1c947fea), validation demandée non faite par l'utilisateur — dépend de 05, 06
- [Prompt 13 — Unreal : objets mobiles et morceaux à l'exécution](prompt-13.md) — Fait — non testé (724c8fcc), validation demandée non faite par l'utilisateur — dépend de 12 — essai en jeu
- [Prompt 14 — Unreal : particules de débris](prompt-14.md) — Fait — non testé (a99e2950), validation demandée non faite par l'utilisateur — dépend de 10, 13 — essai en jeu
- [Prompt 15 — Revue du diff](prompt-15.md) — Fait — non testé (71321fd5), revue par lecture seule — dépend de 09, 11, 14
- [Prompt 16 — Finalisation](prompt-16.md) — Fait — documentation (8ebdb53a) ; validation finale non lancée, décision de l'utilisateur — dépend de 15

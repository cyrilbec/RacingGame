# Chantier « godot-vue-commune » — index

Orchestrateur : Haiku, thinking low

Objectif : Godot et Unreal lisent la même vue (`FrameView`, `SessionInfo`, commandes de `RacingGame.Host`) ; toutes les exceptions transitoires de « frontière : champs consommés » disparaissent, un scénario échoue si l'une subsiste.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 73-godot-vue-commune

## Règles communes

- Démarre après l'intégration des plans 71 et 72 dans la branche de campagne (rebase au prompt 01) ; aucune version d'API nouvelle, aucun champ ajouté ni retiré : une donnée manquante est un `Bloqué (contrat : …)`, jamais un calcul dans Godot.
- Godot applique ce que la vue publie et ne calcule pas ; les valeurs affichées restent identiques (les scénarios « équivalence » de l'hôte les garantissent). Aucun test Godot : build du client seulement (`dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q`) ; les essais en jeu vont dans « Essai final » du [contrat-preuves.md](contrat-preuves.md).
- Les scénarios A, B et C du prompt 02 restent rouges jusqu'au dernier lot ; chaque lot vérifie que ses champs ont disparu de leur liste. Aucun scénario ni seuil existant n'est modifié ; seules les entrées de tables du lot sont retirées de `FrontiereClientScenarios.cs`.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète et `verify-quick.ps1 -HeadlessOnly` au prompt 08 seulement.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71 ; 73 après 71 et 72 (le plan 72 contrôle les règles en double dans Unreal et Python).
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; les plans 70, 72 et 73 n'en changent pas.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 73 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION` 16) se vérifie sur elle.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.

## Contrats figés

- [contrat-regles.md](contrat-regles.md) : classes d'exception, grille de décision, spécification des scénarios A, B et C.
- [contrat-inventaire.md](contrat-inventaire.md) : liste mesurée des exceptions et des lectures hors vue, lot de chaque entrée (écrit au prompt 01).
- [contrat-preuves.md](contrat-preuves.md) : preuves par critère et « Essai final ».

## Acquis

- Prompt 01 : inventaire écrit (21 entrées T « transitoire » : miroirs 3, porte-clés 4, adversaires 5 + 9 en ZeroAllowed ; 2 T sans le mot : `Ground.SkidPointCount`, `Wheels.Hub` ; 5 exceptions périmées ou à vérifier : vent, `Dashboard.*`). Mesure par grep, aucun test (mode rapide).
- Prompt 02 : scénarios A, B, C écrits (`FrontiereVueCommuneScenarios.cs`, enregistrés dans `Program.cs`), tables `internal`, raisons H et C préfixées `[hôte]`/`[contrat]` ; build vert, scénarios non lancés (mode rapide : « rouge avant vert » non vérifié).
- Prompt 03 : Godot applique `View.Mirrors` de la vue (`VehicleView.PresentMirrorSettings`), `ApplyCameraSettings` ne lit plus les réglages ; entrées `View.Mirrors.*` retirées. Build seulement. Essai en jeu : rétroviseurs réglés au launcher, mouvements de vue 0 et 200 %.
- Prompt 04 : Bloqué (contrat : le pendule de l'hôte (`DriverPublisher`) est construit sans plans ni boîtes de contact ; seul Godot connaît les maillages du rétroviseur central et du pare-brise, donc `Keychain.Squash` vaut toujours 0 côté hôte et la peluche traverserait la vitre. Brancher Godot sur la vue changerait l'affichage. Exceptions `Keychain.*` conservées ; l'ajout des volumes au contrat (`KeychainInfo`, champs ajoutés seulement) est à décider.)
- Prompt 05 : `OpponentVehicleView.Present` applique `view.OpponentExtras[i]` (Spray, Front, Top, Wet, Dust ; vitesse 0 et rayure nulle, non publiées) ; entrées de lecture retirées. Les 8 exemptions d'écriture nulle de `ZeroAllowed` (View.Mirrors.*, OpponentExtras.*) portent encore la raison « transitoire » : leur donner une raison permanente ("session factice solo / réglage par défaut") a été refusé par le contrôle d'autorisation, décision utilisateur requise. Ni `ZeroAllowed` ni les seuils modifiés. Essai en jeu : 3 adversaires sous la pluie.
- Prompt 06 : `Ground.SkidPointCount` lu par Godot (`RacingGameRoot._Process`) ; exceptions périmées retirées (`Weather.Wind*`, `Dashboard.Values|AvailableMask`, `Ground.SkidPointCount`) : lues par Godot (`WindField`, `VehicleDashboardLights`) sans être détectées comme exceptions nécessaires ; non vérifié par scénario (mode rapide). Essai en jeu : traces de gomme au freinage.
- Prompt 07 : Bloqué (décision : `Wheels.Hub`) : Godot place les moyeux par repos + compression (`VehicleView.Wheels`), alors que `Hub` est un transform monde issu du SuspensionHub ; l'appliquer change le rendu des roues (fonction nouvelle). Exception `Wheels.Hub` conservée, à classer `[hôte]` ou à trancher par l'utilisateur. Reste du lot vide.
- Prompt 08 : finalisation allégée (mode rapide) : builds Godot et Headless verts, README de l'hôte aligné, check_plans sans erreur ; suite complète, verify-quick et archivage non faits (prompt 04 et `Wheels.Hub` bloqués, ZeroAllowed transitoires à trancher).
- Reprise (décision de l'utilisateur : aucune exception) : prompt 04 débloqué par `AnchorsCommand.KeychainContacts` (champ ajouté, volumes de contact mesurés par Godot, pendule de l'hôte reconstruit par `DriverPublisher.SetContacts`) ; Godot ne fait plus que lire `view.Keychain`. Prompt 07 : Godot applique `Wheels[i].Hub` quand `Dynamics.Hub.Present` (rendu des roues possiblement différent : essai en jeu). Session factice : réglages de rétroviseurs personnalisés et un adversaire qui braque ; toutes les exceptions transitoires et `OpponentZeroReason` supprimées. Restent sans lecteur ou nuls : `Keychain.VelocityMps` (aucun client), `OpponentExtras.Top` (l'hôte ne connaît pas la surface sous les roues des adversaires, donc toujours 0). Natif : `KeychainContacts` non transmis (struct `rg_camera_anchors` inchangée), Unreal n'envoie pas de volumes.
- Fermeture des restes (aucune exception) : `Keychain.VelocityMps` lu par une ligne « Peluche » du panneau FFB de Godot (`FfbTelemetryHud`) et d'Unreal (`DrawFfbPanel`) ; `OpponentExtras.Top` calculé par l'hôte à partir de la surface sous les roues de l'adversaire (`VehicleStepResult`/`OpponentState.OffRoadShare01` et `WetTarmac`, champs ajoutés ; la physique est touchée : banc à lancer au retour) ; contrat natif `rg_host_set_keychain_contacts` (export 34, `RG_API_VERSION` 18 comme le plan 76 : à converger à la fusion, ajuster les compteurs d'exports 34 si les deux plans en ajoutent), liaison Unreal (`RacingHostApi`, `RacingHostSubsystem`, `ARacingCarPawn::MeasureKeychainContacts`, non compilée) ; `verify_wiper.gd` sans `ForceKeychain`. Essai en jeu : peluche sous Unreal (volumes mesurés, repère à confirmer), adversaires hors piste (dirt du toit).

## Prompts

- [Prompt 01 — Inventaire mesuré des exceptions](prompt-01.md) — Fait
- [Prompt 02 — Scénarios « aucune exception transitoire » (en échec)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Rétroviseurs et mouvements de vue](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Porte-clés](prompt-04.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 05 — Extras des adversaires](prompt-05.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 06 — Lot résiduel 1](prompt-06.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 07 — Lot résiduel 2](prompt-07.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 03, 04, 05, 06, 07

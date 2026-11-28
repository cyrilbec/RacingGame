# Prompt 03 — Commande de conduite dans Controls

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-commande-conduite.md](contrat-commande-conduite.md).

- Résultat attendu : la conversion des échantillons et des appuis en commande de conduite (`DrivingCommandMapper`) vit dans `RacingGame.Controls` et est testée en headless. `ControlsHost` lit les périphériques, appelle `Map` et exécute les effets. Commande capturée, ordre des effets et textes annoncés inchangés.
- Comportements touchés : volant, pédales, boîte séquentielle et en H, marche arrière, limiteur, essuie-glaces, regards, reset, caméras, télémétrie, pages du tableau de bord, HUD d'entrées.
- Départ : `src/RacingGame.Client/Controls/ControlsHost.Driving.cs` (`PublishDriving`, `Settings`, `WiperModeName`). Déplacer `DevicePress` (de `DirectInputWheelService.cs`) et corriger les `using`.
- `RacingGame.Controls.csproj` : ajouter la référence `RacingGame.Session`. Mettre à jour dans le même commit la ligne `Controls` de la table de `docs/ARCHITECTURE.md` et `ArchitectureScenarios.Graph`.
- Aucune allocation de plus qu'aujourd'hui par image ; réutiliser les listes du mapper.
- `CommandMappingScenarios.cs` : scénario « commandes hors client : commande de conduite ». Il utilise `SimulatedControlBackend` ou des `DeviceSample` construits, et un profil par défaut. Cas :
  - gauche + droite au clavier : braquage 0 ;
  - axe absent : braquage numérique ;
  - pédale numérique à 1 ;
  - boîte en H : deux crans tenus → `Conflict` et pas de rapport tenu, confirmation attendue → `AwaitingConfirmation` ;
  - appuis avant `IgnorePressesBefore` ou venant d'un périphérique indisponible : ignorés ;
  - appuis non triés : traités par horodatage ;
  - limiteur : bascule et notice ; cycle de l'essuie-glace sur quatre modes avec bouclage ;
  - Reset : limiteur coupé, essuie-glace conservé, actions précédentes conservées, rapports suivants absents ;
  - `Settings` : correspondance des trois modes de boîte.
- Docs : `src/RacingGame.Controls/README.md`, `src/RacingGame.Client/controls.md` et, dans `docs/ARCHITECTURE.md`, « Flux d'une commande » et « Autre client » (le mapper est réutilisable).
- Validation : `$env:RG_ONLY="commandes hors client"` pendant l'itération. Dernier prompt : `./tools/verify-quick.ps1` complet (scripts Godot `verify_controls_*`, `verify_dashboard_display`, `verify_wiper`) ; sans Godot, `-HeadlessOnly`, à signaler.
- Essais en jeu à lister : volant et pédalier Moza, boîte en H, limiteur, essuie-glaces, ABS/TC au volant, reset.
- Fin de plan selon `docs/plans/README.md` : archivage, puis demande d'essai en jeu.

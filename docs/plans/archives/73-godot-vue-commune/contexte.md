# Chantier « godot-vue-commune » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026) et décision de l'utilisateur : Godot et Unreal passent par la même interface (`FrameView`, `SessionInfo`, commandes de `RacingGame.Host`). Les plans 68 à 71 ont créé la couche commune ; pour avancer, des champs lus par Unreal seul ont été déclarés par des exceptions transitoires dans `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs`. Ce plan les résorbe toutes.

## Règle de l'utilisateur

« Godot et Unreal doivent passer par la même interface. » Une exception de lecture ou d'écriture est transitoire et nomme le plan qui la supprime (phrase ajoutée à `docs/ARCHITECTURE.md`, « Frontière client »). Le plan finit sur un scénario qui échoue si une exception « transitoire » subsiste.

## Fiche de cadrage

- Symptôme : sur `c68-72/unreal-parite` (6 décembre 2026), 21 entrées `TransitionReason` (« transitoire : plan 73 (Godot à rebrancher sur la vue commune) ») : `View.Mirrors.{YawDegrees,PitchDegrees,Custom}`, `Keychain.{PositionMeters,VelocityMps,TwistRad,Squash}`, `OpponentExtras.{Spray,Front,Top,Wet,Dust}` ; les prompts 03 à 09 du plan 71 en ajoutent peut-être d'autres. Godot lit encore ses réglages de rétroviseurs par `host.Settings.Vehicle` (`RacingGameRoot.ApplyCameraSettings` ~482-492), fait tourner son propre pendule de porte-clés, lit `HostBuffers.SkidPoints` au lieu de `Ground.SkidPointCount`. D'autres entrées (`Wheels.Hub`, `Tyres.Emissions.WaterSprayKg`, `Ground.SkidPointCount`) sont lues par Unreal seul sans le mot « transitoire ».
- Réussi si : trois scénarios passent (A aucune exception transitoire, B aucun champ lu par Unreal seul hors `[hôte]` et `[contrat]`, C Godot ne lit pas les réglages de vue hors vue) et auraient échoué sur la base ; suite headless complète verte ; en jeu sous Godot, rien ne change à l'œil.
- Priorité : une seule interface, valeurs affichées inchangées, puis la durée.
- Hors périmètre : toute version d'API nouvelle ; retirer un champ de la vue ; fonction nouvelle de rendu sous Godot ; les regex de `materials_look.json` lues par Godot (`soil.match` de Road Atlanta, `grass.matte`, etc., arbitrage du plan 69 : opaque, road, hiddenNodes, flagNodes, streaks, casters restent à Godot) ; les champs lus par aucun client (bloc `Damage`, disposition figée par « host : frameview »).

## Faits établis (6 décembre 2026)

- `FrontiereClientScenarios.cs` : `VerifyFields` ~276 (parcours par réflexion, lecture cherchée dans les sources de Godot), tables `ReadElsewhere` ~331, `ZeroAllowed` ~363, `Marginal` ~306. Le plan 72 ajoute le pendant pour Unreal (`UnrealNotRead`, jetons interdits).
- Types publiés par le plan 71 (`FrameView.Parity.cs`) : `ViewSettingsView { ViewMotionPercent, Mirrors : MirrorSettings4 }` (gauche, droit, central, écran), `KeychainView`, `OpponentExtras` (31 × `OpponentExtraView`).
- Godot : `VehicleKeychain` détient un `KeychainPendulumDynamics` de l'hôte (règle en double) ; `OpponentVehicleView` ~107-134 ; `VehicleView.Cockpit.cs` 27-34.
- Les champs de `Damage` ne sont lus par aucun client (`DamageReason`) : classe O, hors plan.

## Décisions

- Le prompt 01 mesure : la liste exacte dépend du plan 71 terminé. Les lots 03 à 05 sont nommés d'après l'état du 6 décembre ; 06 et 07 reçoivent le reste (au plus 8 champs chacun), vides si rien.
- Un champ qui exige une fonction nouvelle sous Godot est consigné `Bloqué (décision)` et remonte à l'utilisateur ; le retrait de la vue exigerait une version d'API, que la campagne n'a pas réservée.
- Les exceptions permanentes restent permises sous deux classes seulement, préfixées dans leur raison : `[hôte]` (lu par un publieur, fichier vérifié) et `[contrat]`. Le scénario B ne peut donc pas être contourné par un texte de raison.
- Pas de banc ni de Godot lancé : le plan ne touche que le client Godot et des scénarios ; `verify-quick.ps1 -HeadlessOnly`.
- Plans à écrire à part (liste du rapport de création) : lectures de `materials_look.json` par regex dans Godot (classe X) et champs lus par aucun client (classe O).

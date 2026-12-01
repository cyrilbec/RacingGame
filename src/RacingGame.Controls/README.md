# Commandes configurables

`RacingGame.Controls` définit le catalogue, les profils, la calibration et les affectations. Il se compile avec .NET sans lancer Godot. Le client fournit ses relevés matériels au module. La session applique ensuite les rampes numériques et les règles de transmission.

Le runtime de retour de force (`ForceFeedbackRuntime`) reste ici et reçoit son matériel injecté par `IForceFeedbackHardware` ; l’adaptateur natif Windows DirectInput qui l’implémente se trouve dans [`RacingGame.Controls.DirectInput`](../RacingGame.Controls.DirectInput/README.md), séparé de Godot. Le module présent conserve les contrats de profils, d’identités, de calibration et de backend simulé.

## Profils

`ControlProfile` enregistre les choix de conduite, les affectations, le retour de force et `WheelRotationRangeDegrees`, la rotation totale butée à butée de la base (180° à 2880°, 900° par défaut). Cette valeur décrit la plage réglée par l’utilisateur dans le pilote constructeur ; le jeu ne transmet pas de commande de configuration au matériel. Les profils plus anciens qui ne contiennent pas ce champ chargent la valeur par défaut. Un axe calibré et deux entrées numériques peuvent coexister sur une commande analogique. La direction sépare la ligne d’axe des deux directions numériques. `ProfileValidation` vérifie la plage, les calibrations et les conflits selon les modes où les actions peuvent être actives ensemble.

`ProfileStore` enregistre la bibliothèque et l’identifiant du profil actif dans le même document JSON versionné. L’écriture passe par un fichier temporaire sur le même volume. Le remplacement conserve le précédent fichier valide. Le chargement peut récupérer cette copie après une interruption ou une corruption. Le client Godot fournit le chemin de données et prend en charge l’import initial des anciens fichiers de configuration.

`VehicleSettingsStore` enregistre de la même façon `vehicle-settings.json` : `VehicleSettingsLibrary` (version, `Vehicles` indexé par id de paquet) contient des `VehicleUserSettings` (FOV intérieur, siège, rétroviseurs : pour chacun des trois, mode « Par défaut » / « Réglé » `MirrorLeftCustom` / `MirrorRightCustom` / `MirrorCenterCustom`, défaut faux, et décalage `MirrorLeft` / `MirrorRight` / `MirrorCenter` de ±15° conservé en mode « Par défaut » ; un ancien fichier sans mode lit un décalage gauche/droit non nul en « Réglé »). Les champs inconnus sont conservés. L’écriture atomique est partagée dans `AtomicJsonFile`.

`CockpitAdjustments` regroupe les règles pures des réglages d’aides (ABS, antipatinage, répartition, cartographies) et du siège, sans état ni événement. `VehicleSettingsSession` garde les valeurs par véhicule, annonce les changements et diffère la sauvegarde de 0,5 s (`Tick`, `Flush` au changement de véhicule) ; le client ne fait que lui router les actions.

`CommandGates` regroupe les verrous appliqués entre les relevés et la commande, sans état Godot : entrées à relâcher avant de compter (`BlockHeld`, `ReleaseUnheld`), pédale figée à l’acquisition maintenue au repos jusqu’à son premier mouvement (`GatePedals`), crans de boîte en H maintenus (`HeldGateActions`, `HeldGears`, `ConnectedGearDevices`). `DrivingCommandMapper` convertit les relevés et les appuis (`DevicePress`) en commande de conduite : `Map` prend un `DrivingFrameInput` (profil, relevés, appuis dans un ordre quelconque triés par horodatage, `IgnorePressesBefore`, confirmation de boîte attendue) et rend un `DrivingFrame` réutilisé d’une image à l’autre (`Controls` sans cockpit, `GearRequests`, `SideActions` dans l’ordre des appuis, `HeldGearDevices`, `ResetRequested`, `ToggleInputHud`). Il garde le limiteur de stand (coupé par un appui Reset) et le mode d’essuie-glace (conservé au reset) ; `Settings` traduit le profil en `DriverControlSettings`. `ControlsHost` (client) lit les périphériques, appelle `Map` puis exécute les effets (caméras, panneaux, réglages du cockpit, annonces, reset) et capture la commande. C’est pourquoi `Controls` référence `RacingGame.Session`.

## Périphériques

Un backend implémente `IControlBackend` et publie des `DeviceSample` avec l’identité, la liste des entrées, leurs plages et leurs valeurs brutes. Le propriétaire du backend sérialise l’accès et contrôle sa durée de vie. Les codes d’entrée sont stables pour un périphérique donné et distincts par type. Une valeur numérique utilise 0 au repos et 1 à l’appui. Un backend avec sortie de force peut exposer `IForceFeedbackBackend` en partageant l’acquisition du périphérique.

`DeviceMatcher` reconnaît l’instance connue ou, si le backend le fournit, un identifiant matériel permanent. Les noms et les identifiants de produit servent à proposer des candidats lorsqu’une instance change. Après confirmation, `ControlProfile.ReassociateDevice` déplace les références d’entrée et de sortie. La calibration mesure ensuite les points choisis dans la plage déclarée du nouvel axe.

`InputCapture` observe plusieurs mesures au repos. Les mouvements candidats dépassent à la fois 2 % de la plage déclarée et quatre fois l’amplitude du bruit au repos. Un bouton maintenu au début doit être relâché avant une nouvelle détection. L’assistant présente les valeurs en direct et la liste des candidats.

## Vérification

Le backend simulé fournit des relevés et une sortie FFB de test. Le lanceur [RacingGame.Physics.Headless](../RacingGame.Physics.Headless/README.md) vérifie la calibration asymétrique, les axes bruités, les conflits, la reconnexion et la récupération des profils.

Le client Godot peut raccorder une source `IControlBackend` à son service de commandes. Son banc sous `--headless -- --controls-simulator` injecte cinq périphériques et exécute l’assistant et la conduite par les mêmes points d’entrée que DirectInput. [Vérification de l’écran Godot](../RacingGame.Client/ControlsUi/README.md)

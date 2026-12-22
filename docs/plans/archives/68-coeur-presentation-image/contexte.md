# Chantier « coeur-presentation-image » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026), solution D « hybride », retenue par l'utilisateur, lots 68 et 69 en parallèle. Ce plan est le lot « état de présentation par image ». Les plans 70 (bascule d'Unreal) et 71 (parité) en dépendent.

## Fiche de cadrage

- Symptôme : Godot calcule à chaque image des règles dont Unreal a besoin, et Unreal en recopie 25 : surface de la voiture (saleté, mouillé, lueur des disques, film d'eau), formats et couleurs du HUD, calculs des écrans de bord, dérive des nuages, mirage, intensité de pluie, styles et budgets d'émission, champs d'herbe écrasée et d'ornières, caméras de rejeu et positions capot et arrière. Les valeurs ont déjà divergé : capot Unreal fixé à (60, 0, 120) cm contre 2,75 rayons de roue sous Godot.
- Réussi si : six scénarios « frontière : équivalence » (surface, HUD, écrans, météo de présentation, émissions, caméras) passent ; le client Godot n'a plus ces formules ; « client factice » reste à 0 octet par `Tick` ; banc sans `FAIL`. En jeu sous Godot (Porsche 992 Cup, Imola, sec puis pluie) : HUD, écrans, saleté, disques, nuages, fumée et gerbes identiques à l'œil.
- Priorité : une seule source de règles, puis aucun écart visuel, puis le coût du `Tick` (thread principal, hors boucles 1 000 Hz et 360 Hz), puis la durée.
- Hors périmètre : scène statique (plan 69), bascule du code Unreal (plan 70), abri de pluie sous les passages couverts (dépend des passages du plan 69 : plan 71), shaders.

## Faits établis (inventaire du 6 décembre 2026)

- `GameHost.Tick` (GameHost.Tick.cs ~63) : `FrameViewBuilder.Fill` ~126, `_opponentPublisher.Fill` ~128, `_sprayPublisher.Fill` ~129, `FillCamera` ~130, `FillReplay` ~131, `_weatherPublisher.Fill` ~137, `_windscreen?.Step` ~140. Les publieurs existants ont des signatures propres, sans interface commune.
- Sous-vues : `public struct` en `[StructLayout(LayoutKind.Sequential, Pack = 4)]`, tableaux en `[InlineArray(N)]`, textes `Utf8Text32` (FrameView.Camera.cs ~22), `Utf8Text64` et `Utf8Text128` (HostEvents.cs). `FrameView.CurrentVersion` = 10 (FrameView.cs ~169).
- `rg_frame_view.h` est généré (`--write-native-header`, `NativeHeaderWriter`), vérifié par « natif : en-tête à jour ». Toute nouvelle sous-vue change donc l'ABI : ce plan prend `RG_API_VERSION` 14 et `FrameView` 11. Les vues sont ajoutées en fin de structure : les décalages lus par Unreal ne bougent pas, il suffit de reconstruire Unreal.
- Déjà dans l'hôte : `EmissionParticleBudget` (utilisé par Godot ; Unreal a son propre budget), `KeychainPendulumDynamics`, `WindscreenWater`, `DriverBodyDynamics`, `HoodMountSampler`, `CameraRig` (Frontend).
- Constantes relevées : voir `contrat-cas.md`.

## Décisions

- Interface interne `IFramePublisher` et `FrameContext` : un publieur par domaine, appelé dans un ordre fixe après les publieurs existants. Les publieurs existants ne migrent pas vers l'interface dans ce plan (plan 72 s'il le faut).
- Couleurs du HUD publiées en sRGB 8 bits : le moteur dessine, il ne choisit pas une couleur selon un seuil.
- Textes publiés en UTF-8 dans des tampons fixes, formatés sans allocation (`Utf8Formatter`, `TryFormat`), culture fixée (fr-FR pour les libellés du HUD, invariante pour les nombres d'écran), comme aujourd'hui.
- Champs au sol (herbe écrasée, ornières) : textures R8 dans `HostBuffers` avec révision dans `FrameView`, comme la gomme.
- Caméras de rejeu (TV, poursuite, embarquée) : la logique d'Unreal passe dans l'hôte (`CameraDirector`), activée par `HostOptions.ReplayCameras`. Godot l'obtient sans travail de plus.
- Capot et arrière : le client envoie la boîte de carrosserie (`HostCommands.SetBodyBounds`) et l'hôte applique les règles de Godot. Unreal garde ses ancrages jusqu'au plan 70.

## Options écartées

- Laisser chaque client calculer (solution A sans scène, ou statu quo) : garde 25 doublons.
- Bibliothèque appelée par le client (solution B) : ABI bavarde, frontière à amender.

## Points ouverts

- Question de périmètre du 6 décembre 2026 sans réponse : FMOD Studio sous Unreal, rendu hors ligne sous Godot, shaders communs. Rien de cela dans ce plan.

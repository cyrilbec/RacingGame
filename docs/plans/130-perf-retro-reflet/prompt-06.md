# Prompt 06 — Unreal : rétroviseurs, contenu et ombres

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section E), [contrat-preuves.md](contrat-preuves.md).

- Objectif : `URacingMirrors` capture sur les images dues, masque le petit décor et coupe les ombres dynamiques selon les valeurs décidées par l'hôte. Aucune fenêtre : Unreal plante au démarrage sur cette machine (préexistant) ; preuves limitées à la compilation et aux tests sans rendu.
- Fichiers de départ : dossier `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` : RacingMirrors.h et .cpp (Present, HideInCaptures, ConfigureCapture, Build), RacingRenderSchedule.h (MirrorsDue), RacingRenderSettings.h et .cpp (Decided, cases MIRROR_CONTENT et MIRROR_SHADOWS), Tests/RenderSettingsTest.cpp (modèle d'un test d'automatisation RacingGame.Render.*) ; `src/clients/RacingGame.Client.Unreal/README.md` (ligne du composant de rétroviseurs).
- Test d'abord : `Tests/RacingMirrorPlanTest.cpp`, test `RacingGame.Render.MirrorPlan` : les tables de `ShouldCapture` et `IsSmallDecor` de la section E, valeur par valeur, puis le code. Le rouge est sans objet (fonctions nouvelles).
- Implémenter la section E : `RacingMirrorPlan::ShouldCapture` et `IsSmallDecor` dans `RacingMirrors.h`, boucle de `Present` (sans `UpdateReflection` ni `UpdateScreen` hors capture), classement du petit décor une fois, `SetDynamicShadows`, journal `RG_MIRROR`. Constante lue par `RG_SMALL_SCENERY_METERS` : aucun `10` recopié. Les `case` de `RacingRenderSettings.cpp` pour `MIRROR_CONTENT` et `MIRROR_SHADOWS` : commentaire « lu par RacingMirrors ».
- Vérifier par grep avant de masquer : route, rubans, herbe, bord de piste, végétation ne sont pas des `AStaticMeshActor` (sinon les exclure par classe et le noter dans le README du client Unreal).
- Contrôle : `./tools/unreal/prepare.ps1`, `./tools/unreal/build.ps1` (G6), `./tools/unreal/test.ps1`, puis `./tools/test.ps1 -Palier unit,architecture`. Preuves 8 et 12. Contrôle explicite : « frontière : formules en double » passe (`IsSmallDecor` compare à `RG_SMALL_SCENERY_METERS`, un seuil) ; s'il signale le cas : `Bloqué (échec : formules en double sur IsSmallDecor)`, sans le contourner. Tout `AVERT` d'Unreal est signalé. Aucun Godot.
- Une phrase dans le README du client Unreal (ligne `URacingMirrors`) : cadence, masque et ombres décidés par l'hôte.

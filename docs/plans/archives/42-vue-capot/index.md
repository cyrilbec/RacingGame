# Chantier « vue capot » — index

Orchestrateur : Haiku, thinking low

Objectif : vue capot réaliste pour conduire, calée sur de vraies caméras embarquées, sur les trois voitures : cadrage, tremblement physique du support (route et vibreurs), insectes et gomme. Le rendu du capot est complété après les captures du prompt 01.

## Mode de cette mise à jour (demande de l'utilisateur)

Tous les développements sont faits sans aucun test : pas de build, pas de RG_ONLY, pas de verify-quick, pas de Godot. L'utilisateur teste en fin de plan ; le prompt 10 valide ensuite, après ses retours. Les captures et le calage sur référence sont reportés après cet essai.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 42-vue-capot

## Règles communes

- Le support de caméra est de la présentation : il ne nourrit jamais le solveur, et la physique reste identique au bit sans `visual.hoodCamera.mount`.
- Sans bloc `visual.hoodCamera`, la pose de caméra reste identique au bit à aujourd'hui.
- Images de référence trouvées sur le web : mesures seules, aucune image versée au dépôt.
- `docs/plans/42-vue-capot/constats-rendu.md` (prompt 01) porte les mesures de référence et les défauts de rendu ; les prompts 07 et 09 le lisent.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` à chaque prompt, suite headless complète et Godot au dernier.

## Contrats figés

- [contrat-manifeste-capot.md](contrat-manifeste-capot.md) : bloc `visual.hoodCamera`, types C#, marqueur `HoodCamera`.
- [contrat-support-capot.md](contrat-support-capot.md) : équations du support, API, publication, moyenne d'image, cas de référence.
- [contrat-camera-capot.md](contrat-camera-capot.md) : fournisseur de position, application dans `CameraRig`, FOV capot réglable.
- [contrat-salissures-avant.md](contrat-salissures-avant.md) : loi d'accumulation des insectes et de la gomme, shader.

## Acquis

- Prompt 01 : la vue `capot` est ajoutée à `tools/capture-car-render.ps1` et `tools/capture_car_render.gd` (vue index 1, pose et FOV du jeu, sortie `capot.png`) ; squelette de `constats-rendu.md` posé, aucune mesure de référence encore (recherche web et captures différées).
- Prompt 02 : bloc `visual.hoodCamera` déclaré et validé (`VehicleHoodCameraConfiguration`), `HoodMountSettings` dans `Presentation/HoodMountDynamics.cs`, marqueur `HoodCamera` documenté, scénario « contrat manifeste » ajouté.
- Prompt 03 : squelette du support (`HoodMountDynamics`, `HoodMountSampler`, `ConfigureHoodMount`, sans effet) et scénarios « support de caméra capot » écrits ; ils échouent tous sauf l'égalité au bit, attendu jusqu'au prompt 04.
- Prompt 05 : `CameraRig` reçoit le support (tangage, roulis, ressaut) et le FOV capot (72° par défaut) ; `VehicleView` lit le marqueur `HoodCamera` ; `GameHost` branche le support et publie sa moyenne par image. Sans bloc `hoodCamera`, la pose reste celle d'avant (relecture seule).
- Prompt 06 : FOV capot réglable (10–100°) et mémorisé dans `VehicleUserSettings.HoodFovDegrees`, action `FreeCameraOp.HoodFov` et SpinBox des contrôles ; `controls.md` à jour, scénarios non exécutés.
- Prompt 07 : marqueur `HoodCamera` et bloc `visual.hoodCamera` posés sur les 3 voitures, en repli (milieu du capot, 6°, 72°) faute de référence mesurée ; positions estimées, non capturées.
- Prompt 08 : insectes et gomme sur les surfaces avant (`VehicleSurfaceState`, shader `front_specks`) ; loi d'accumulation calculée à la main, non couverte par un scénario Physics.Headless (le projet ne référence pas le Client).
- Prompt 09 : revue du diff par relecture ; une correction (deux instructions collées dans `VehicleView.cs`, commit 2c0b448), signes et unités vérifiés sur un cas recalculé à la main.
- Prompt 10 : finalisation documentaire (`ARCHITECTURE.md`, README headless) ; aucun test lancé, plan non archivé.
- Prompt 04 : dynamique du support implémentée (`HoodMountDynamics.Step`, `HoodMountSampler`), avancée dans `PhysicsSession` après les essuie-glaces et publiée dans `VehiclePresentation.HoodMount` ; scénarios « vibreur d'Imola » et « zéro allocation » ajoutés, non exécutés.

## Prompts

- [Prompt 01 — Références réelles et captures de la vue capot](prompt-01.md) — Fait — validation différée
- [Prompt 02 — Bloc de manifeste visual.hoodCamera](prompt-02.md) — Fait — validation différée
- [Prompt 03 — Scénarios du support de caméra (tests d'abord)](prompt-03.md) — Fait — validation différée (échecs attendus jusqu'au prompt 04)
- [Prompt 04 — Dynamique du support et pas de la session](prompt-04.md) — Fait — validation différée
- [Prompt 05 — Marqueur, raccordement et application à la caméra](prompt-05.md) — Fait — validation différée
- [Prompt 06 — FOV capot réglable et mémorisé](prompt-06.md) — Fait — validation différée
- [Prompt 07 — Calage des trois voitures sur les références](prompt-07.md) — Fait — validation différée, essai en jeu
- [Prompt 08 — Insectes et gomme sur l'avant](prompt-08.md) — Fait — validation différée, essai en jeu
- [Prompt 09 — Revue du diff](prompt-09.md) — Fait — revue par relecture
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — validé et archivé le 2026-12-04 hors plan : six échecs de la validation complète corrigés (HoodMountSampler interne, HoodFovDegrees dans UserSettingsView, VehicleHoodCameraConfiguration et ControlsScreen.View sortis des fichiers de plus de 500 lignes, attentes de test alignées sur le contrat : roulis autour de l'axe de visée, sommes à l'arrondi float, manifeste sans bloc construit)

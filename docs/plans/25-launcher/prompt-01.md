# Prompt 01 — Essai matériel : premier plan, volant et jonction

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rangement.md](contrat-rangement.md).

- Objectif et périmètre : décider si l'architecture tient avant d'écrire du code. Deux prototypes **jetables, jamais commités** ; arbre propre en fin de prompt (`git status` vide). Préalable : branche `feature/launcher` tirée de `main` à jour.
  - **A. Premier plan et volant.** Hors du dépôt (`%TEMP%\rg-essai-launcher`) : petite application Avalonia (paquets `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`), serveur d'un tube nommé `RacingGame.Essai`, fenêtre cachée, puis plein écran (`WindowState.FullScreen`, `Topmost`, `Activate`) au message `pause` ; bouton « Reprendre » : `AllowSetForegroundWindow(pid de Godot)`, envoi `resume`, fenêtre iconifiée. Retouche temporaire du client Godot : `project.godot` `display/window/size/mode=3` (plein écran sans bordure) ; dans `RacingGameRoot._UnhandledKeyInput` (~227), Échap → `AllowSetForegroundWindow(-1)` puis `pause` sur le tube ; `resume` reçu → `SetForegroundWindow(DisplayServer.WindowGetNativeHandle(…))`. `DllImport` permis dans ce seul prototype.
  - **B. Jonction.** Dans le worktree : `src/RacingGame.Client/vehicles` déplacé vers `content/vehicles`, jonction (`New-Item -ItemType Junction`) à sa place ; import Godot (`--headless --import`, console de `Godot_exe`) puis `tools/verify_vehicle.gd` sur `porsche_992_gt3_cup` ; tout remettre en place ensuite.
- Essai à demander à l'utilisateur (A ; commandes exactes dans le compte rendu) : Porsche 911 GT3 Cup, Imola, Moza R12 ; cinq allers-retours Échap / Reprendre. Attendus : ni clignotement ni changement de résolution ; le launcher passe devant à chaque fois ; couple du volant nul tant que le launcher est devant ; au retour, Godot au premier plan, volant et FFB actifs sans action.
- Sortie : A échoue → `Bloqué (essai : <ce qui échoue>)`, le plan s'arrête ; B échoue → `Fait`, avec la ligne « Acquis » « jonction refusée : copie par sync-assets.ps1 » (le prompt 23 applique ce repli).
- Scénarios d'itération : aucun.
- Critère de sortie : résultats A et B confirmés par l'utilisateur et consignés dans « Acquis » proposé ; arbre propre.

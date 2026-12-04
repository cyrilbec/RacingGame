# Prompt 01 — Essai matériel : premier plan et retour

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : lever avant tout code le seul risque que les scénarios ne voient pas : Windows laisse-t-il le launcher passer devant Godot plein écran puis rendre la main, sans clignotement, et le Moza reprend-il son couple au retour ? Prototype **jetable, jamais commité** ; arbre propre en fin de prompt (`git status` vide). Préalable à vérifier d'abord : `src/RacingGame.Launcher` et `PauseArbiter.cs` existent (plan 25 fusionné) ; sinon `Bloqué (information manquante : plan 25 non fusionné)`.
- Prototype, hors dépôt (`%TEMP%\rg-essai-premier-plan`) : application Avalonia d'une fenêtre, un bouton « Reprendre ». Elle ouvre un tube nommé `RacingGame.Essai` (serveur), y écrit son pid, lance Godot (ligne de commande par défaut de `contrat-session.md` du plan 25, plein écran sans bordure) et n'ouvre **aucun** périphérique.
  - Ligne `paused` reçue : `WindowState.FullScreen`, `Topmost` vrai, `Activate()`.
  - « Reprendre » : `AllowSetForegroundWindow(pid du jeu)`, envoi de `resume`, `Topmost` faux, `WindowState.Minimized`.
- Retouche provisoire de `GameHost` (non commitée, retirée par `git checkout` en fin de prompt) : au démarrage, connexion au tube ; à l'Échap qui met en pause, `AllowSetForegroundWindow(pid lu)` puis ligne `paused` ; ligne `resume` lue dans `Tick` : `SetForegroundWindow(WindowHandle)` puis reprise par le chemin d'Échap (décompte du plan 25).
- Porte d'essai (règle commune) : Moza R12, Porsche 911 GT3 Cup, Imola. Cinq allers-retours Échap / « Reprendre ». À relever par l'utilisateur :
  - le launcher passe devant à chaque fois, sans clignotement ni barre des tâches ; Godot revient devant à chaque fois ;
  - couple nul tant que le launcher est devant ; au retour, volant et couple repris sans action, après le décompte ;
  - launcher tué par le gestionnaire des tâches pendant une pause : Godot reste utilisable.
- Variantes à essayer avant de conclure à l'échec, dans l'ordre : `ShowWindow(SW_RESTORE)` avant `SetForegroundWindow` ; `Minimized` remplacé par `Hide()` ; fenêtre Godot en plein écran exclusif puis en fenêtré maximisé.
- Fichiers de départ : `src/RacingGame.Host/GameHost.cs` (Échap dans `NotifyKeyPress`), `GameHost.Tick.cs`, `src/RacingGame.Controls.DirectInput/WindowsWheelPlatform.cs` (~19), `DirectInputDevices.ForceFeedback.cs` (~13, ~66), `src/RacingGame.Launcher/*.csproj` (version d'Avalonia).
- Scénarios d'itération : aucun.
- Critère de sortie : essai confirmé → `Fait`, avec dans « Acquis » proposé la variante retenue (appels et ordre exacts, mode de fenêtre de Godot) ; les prompts 04 et 05 l'appliquent. Aucune variante ne tient → `Bloqué (échec : premier plan — constats)` : le plan s'arrête et la conception se reprend avec l'utilisateur. Arbre propre dans les deux cas.

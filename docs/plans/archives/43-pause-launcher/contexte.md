# Chantier « Pause dans le launcher » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Deuxième des quatre plans issus du découpage du plan 25 (revue du 2026-12-04) : 25 (hôte et launcher d'avant-partie), **43** (ce plan), 44 (Unreal), 45 (rangement). Il reprend le lien et la pause de l'ancien plan 25, avec une conception différente : le launcher télécommande au lieu de prendre la main.

## Fiche de cadrage

- **Symptôme** : après le plan 25, les réglages ne se changent qu'avant la partie, ou un par un au volant. Régler ABS, cartographie, champ de vision ou tout le mélange FFB en cours de partie demande de quitter.
- **Réussi si** : (1) scénarios « lien : », « pause : », « options : », « frontière : », « architecture » verts ; (2) en jeu, Moza R12, Porsche 911 GT3 Cup, Imola : Échap → launcher plein écran devant le jeu, sans clignotement ; ABS + 1 et gain FFB − 10 % ; Reprendre → Godot au premier plan, décompte, volant repris sans action, ABS et gain appliqués ; bouton « réglages FFB » du volant → page Retour de force ; launcher fermé de force pendant la pause → Échap reprend dans Godot.
- **Priorité** : robustesse du passage de fenêtre avant richesse de la pause.
- **Hors périmètre** : liaisons, profils, calibration et test d'effet en cours de partie ; second écran ; Unreal (plan 44) ; changement de voiture ou de circuit sans relancer le jeu.

## Décisions

- **Télécommande** (2026-12-04) : le jeu garde le verrou, ses magasins et son volant ; le launcher envoie `set` et affiche `state`. Écarté : verrou passé de main en main et volant pris par le launcher (deux copies des profils, passage du Moza entre processus, rechargement à la reprise).
- **Le lien est interne à `Host`** : le launcher ne voit qu'`EngineSession` ; l'ordre des opérations (autoriser le premier plan, envoyer `resume`) est testé en headless.
- **Reprise** : décompte et rampe du plan 25, que la reprise vienne du launcher ou d'Échap.
- **Essai matériel en tête** : seul risque que le code ne peut pas lever (Windows refuse le premier plan, clignotement, volant non repris au retour). Simple : le launcher n'ouvre pas le volant pendant une partie (suspension du plan 25).

## Faits établis

- `DirectInputDevices.ForceFeedback.cs` (~13, ~66) : FFB en `ExclusiveForeground` : le jeu perd le volant quand le launcher est devant et doit le reprendre au retour ; c'est le comportement d'un Alt+Tab aujourd'hui, à confirmer avec le Moza au prompt 01.
- `WindowsWheelPlatform.IsForeground` (~19) utilise déjà `GetForegroundWindow`.
- `ForceFeedbackProcessor.Update` (~101-112) : le gain repart de zéro après toute sortie de l'état `Ready` (pause, focus perdu).
- Aucune trace de `System.IO.Pipes` dans `Host` avant ce plan.

## Pré-mortem

- Windows refuse le premier plan ou l'écran clignote → prompt 01, bloquant.
- Le volant ne revient pas au jeu → prompt 01 (cinq allers-retours).
- Le jeu reste figé si le launcher plante → tube rompu = pause autonome, scénario « lien : rupture ».
- Message traité hors du thread principal, allocation par image → revue (prompt 06), scénarios à 0 octet.
- État du launcher périmé (réglage au volant pendant la partie) → `state` renvoyé à chaque changement de `Revision`.

## Suite

- Second écran ou tablette : `RemoteOptionCatalog` sur un WebSocket local.
- Changement de voiture ou de circuit sans relancer : message `start` avec une nouvelle requête.

# Prompt 19 — Launcher : page Commandes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-launcher.md](contrat-launcher.md), [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : page Commandes sur `HostUserData.Controls`, en quatre volets (contrat-launcher.md) :
  - « Affectations » : groupe `controls` par le lecteur générique ; assistant ; liste des actions par groupe ; détail d'une action (liaisons axe, principale, secondaire ; effacer ; momentané ou cran maintenu ; zones mortes et inversion ; restaurer) ; fenêtre de capture qui affiche `HostCaptureState` (consigne, candidats et leurs jauges, étapes de mesure, conflit avec « Remplacer » et « Abandonner ») ;
  - « Périphériques » : inventaire, valeurs en direct, problèmes d'association (identifier, transférer) ;
  - « Profils » : liste, nouveau, dupliquer, renommer, restaurer ; `Messages` affiché quand une écriture est refusée ;
  - « Aperçu » : barres de direction et de pédales, position de la boîte en H, rapports, diagnostic, confirmation de position.
  - Touches et focus transmis comme un client (`LauncherKeys`, `NotifyKeyPress`, `SetFocused`, `isKeyDown`).
  - Aucune règle dans les modèles de vue : états et résultats de `HostControls` affichés tels quels ; aucune minuterie de capture dans le launcher.
  - Résultat attendu : tout ce que faisait l'écran Godot se fait ici ; un profil modifié ici est celui que Godot charge au lancement suivant.
- Fichiers de départ : `src/RacingGame.Launcher/` (prompt 18), `src/RacingGame.Host/Controls/HostControls.cs`, `HostKeys.cs`, `src/RacingGame.Client/ControlsUi/ControlsScreen*.cs` (disposition et libellés à reprendre, aucune règle), `src/RacingGame.Client/controls.md`.
- 500 lignes par fichier ; aucun jeton interdit.
- Scénarios d'itération : `RG_ONLY=contrôles|frontière|architecture` ; fin de prompt : mêmes scénarios, `dotnet build RacingGame.sln`, launcher lancé une fois.
- Critère de sortie : build vert, page ouverte sans erreur ; essai matériel à la porte du prompt 20.

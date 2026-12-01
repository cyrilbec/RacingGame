# Prompt 04 — Publication par le worker DirectInput

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-axes.md](contrat-axes.md).

- **Objectif et périmètre** : section « Production » du contrat. Le worker publie les axes à chaque lecture ; `ControlsService` compile la carte et la transmet.
- **Fichiers de départ** :
  - `src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs` : `Controller` ~l.15-22, `_controllers` l.27, `Run` ~l.234, `Poll` l.373-399, `ReadAxis` via `entry.Handle!.ReadAxis(code)` ~l.404 ;
  - `src/RacingGame.Host/ControlsService.cs` : `Attach` l.144-163, `Update` l.227-246, `RefreshSamples` ~l.405, `Invalidate` l.458 ; `ControlsService.Driving.cs` : `PublishDriving` l.42.
  - Lire la propriété du service natif utilisée par `RefreshSamples` pour joindre `DirectInputWheelService`.
- Le worker ne prend aucun verrou et n'alloue pas par cycle : résolution des `InstanceId` seulement quand la carte change.
- Le chemin de l'image reste intact : clavier, frein à main, rapports et boutons.
- **Scénarios d'itération** : `RG_ONLY=boucle pilote|axes rapides|runtime DirectInput|architecture|frontière` ; fin de prompt : headless complet, puis `dotnet build src/RacingGame.Client -c Release` (code de retour seul).
- **Critère de sortie** : scénarios verts ; client compilé. Essai en jeu demandé dans le compte rendu : Porsche 992 GT3 R à Imola, volant direct drive, Variante Alta. Gestes fins plus directs, aucune oscillation en ligne droite.

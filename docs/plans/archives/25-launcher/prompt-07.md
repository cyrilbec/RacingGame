# Prompt 07 — Entrées transmises et clavier composé par l'hôte

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : sections « Ce que le client transmet » (sauf la souris, prompt 09) et « Espace des codes » du contrat.
  - `HostKeys` : constantes, éléments du clavier et clavier par défaut composés par l'hôte ; `HostOptions` perd `KeyboardElements`, `DefaultKeyboard`, `EscapeKeyCode`, `GodotEscapeKeyCode` ; `ControlsServiceOptions` garde ces membres, facultatifs (absents → valeurs de `HostKeys`).
  - `GameHost.Compose` (~28-44) et `NativeHost.Create` (~27-36) n'en passent plus ; `NativeKeys.cs` supprimé ; « natif : touches » reste vert sans changer ses valeurs.
  - Client Godot : `Controls/DefaultKeyboardKeys.cs` supprimé (et sa ligne de `frontiere-acces.txt`) ; en partie, `ControlsHost.cs` transmet touches et focus par `GameHost.NotifyKeyPress` et `GameHost.SetFocused` ; hors partie (écran des commandes ouvert depuis le menu, jusqu'au prompt 16), l'appel direct à `ControlsService` reste.
  - Résultat attendu : en jeu, clavier et volant répondent comme avant ; les scripts qui injectent des touches (`Input.parse_input_event`) passent sans changement.
- Fichiers de départ : `src/RacingGame.Host/HostKeys.cs` (surface du prompt 02), `HostOptions.cs` (~55-99), `GameHost.cs` (~250-252), `GameHost.Compose.cs` (~28-44), `ControlsService.cs` (~16-27, ~66-76), `src/RacingGame.Host.Native/NativeKeys.cs` (~6-41), `NativeHost.cs` (~22-59), `src/RacingGame.Client/Controls/ControlsHost.cs` (~17-20, ~58-67, ~91-100), `Controls/DefaultKeyboardKeys.cs`, `src/RacingGame.Controls/ControlProfile.cs` (~139-176).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=frontière|natif|architecture` ; fin de prompt : mêmes scénarios, build du client, `tools/verify_imola_stage.gd` une fois (conduite au clavier injecté).
- Critère de sortie : « frontière : clavier de l'hôte » et « natif : » verts ; script vert.

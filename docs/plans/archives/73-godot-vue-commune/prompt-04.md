# Prompt 04 — Porte-clés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 04).

- Objectif : Godot pose et écrase la peluche d'après `view.Keychain` (`PositionMeters`, `VelocityMps`, `TwistRad`, `Squash`, repère du modèle +X droite, +Y haut, +Z arrière, pivot à l'origine) et ne fait plus tourner son propre `KeychainPendulumDynamics` ; les entrées `Keychain.*` disparaissent des tables.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleKeychain.cs` (14-145 : création, `Dynamics`, pas d'intégration ~115-145), `Vehicle/VehicleView*.cs` (appel de mise à jour), `src/RacingGame.Host/Presentation/KeychainPendulumDynamics.cs` (~87, source de la valeur publiée, lecture seule).
- Si le volume de contact du pendule dépend de maillages que seul Godot connaît et que l'hôte ne publie pas, ou si la valeur publiée diffère de celle que Godot calcule : `Bloqué (contrat : …)` avec les deux valeurs ; ne rien ajouter à l'hôte.
- Ne pas modifier `FrontiereVueCommuneScenarios.cs`, « équivalence simulations » ni leurs seuils ; retirer seulement les entrées du lot de `FrontiereClientScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=équivalence simulations|champs consommés|client factice|architecture` ; build du client Godot. A et B restent rouges pour les autres lots.
- Critère de sortie : `Keychain.*` absent de la liste de A ; plus d'intégration de pendule dans le client ; build et scénarios verts. Essai en jeu à lister : Godot, Porsche 992 Cup à Imola, balancement du porte-clés en virage et au freinage, identique à avant.

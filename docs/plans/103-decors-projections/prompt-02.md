# Prompt 02 — Mesure des projections

Modèle : Sonnet, thinking medium

- Objectif : dire en chiffres ce qui est émis par une roue hors piste.
- Fichiers de départ : `src/RacingGame.Host/Presentation/EffectsPublisher.cs` (styles de sol l.23-30, budget et plafonds l.37 et l.146-157) ; `ParticlePublisher.cs` (`EmitWheel` ~l.143) ; `ParticleLooks.cs` (durée de vie, taille) ; `src/RacingGame.Physics.Headless/Program.cs` (contrôles « émissions : » ~l.750).
- Écrire dans `constats.md`, section « Projections » : un tableau herbe / gravier / sable / terre / boue avec, pour une roue motrice qui patine à 50 km/h et à 120 km/h : particules par seconde par genre, taille, durée de vie, et la limite atteinte (plafond par roue, 48 par image). Valeurs tirées d'un script jetable ou du code, source indiquée ; ne rien ajouter au dépôt.
- Comparer le rendu des deux clients pour ces genres : ce que l'un dessine et pas l'autre (`RacingTireEmissions.cpp`, `Vehicle/VehicleTireEmissions.cs` et `.Grass.cs`).
- Scénarios d'itération : `RG_ONLY=émissions` (état de référence).
- Critère de sortie : la section « Projections » est remplie.

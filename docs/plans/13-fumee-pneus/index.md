# Chantier « fumée des pneus » — index

Orchestrateur : aucun (une session par prompt)

Objectif : le solveur calcule par roue les masses émises (fumée de gomme, vapeur, gerbe d'eau, poussière, projections) selon la surface sous l'empreinte ; le client ne fait que les convertir en particules. Remplace la poussière décidée par le client (`WheelDust`).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/13-fumee-pneus/index.md`, sur la branche `feature/fumee-pneus`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/fumee-pneus` tirée de `main` à jour ; commit en fin de prompt.
- Sortie seulement : l'émission ne modifie aucun effort, aucun état ni l'ordre des opérations du pas existant. `fingerprints/solver.json` reste identique, 0 octet par pas.
- Énumération `SurfaceType` : celle du code au moment du prompt. Si le prompt 01 du plan 03 est déjà fait, appliquer les lignes « plan 03 » de [contrat-modele.md](contrat-modele.md).
- Validation (`./tools/verify-quick.ps1`) seulement au prompt 03, dernier du plan ; les prompts 01 et 02 lancent leurs scénarios ciblés (`RG_ONLY`) et rien de plus.
- Tout prompt qui touche `RacingGame.Client` lance aussi `dotnet build src/RacingGame.Client -c Debug` (`-HeadlessOnly` ne le compile pas).

## Contrats figés

- [contrat-modele.md](contrat-modele.md) : composant `TireEmissionModel`, équations, constantes, table des surfaces, débits en télémétrie (prompt 01).
- [contrat-publication.md](contrat-publication.md) : compteurs cumulés publiés, reset, conversion en particules côté client (prompts 02 et 03).

## Acquis

- Prompt 01 : [`TireEmissionModel`](../../../src/RacingGame.Physics/Simulation/TireEmissionModel.cs), `TireEmissionRates` (`WheelTelemetry.Emission`), scénarios « émissions : … ». Énumération du code (plan 03 déjà fait : herbe, sable, vibreur ; ni glace, boue ni neige). Écarts : `WetTarmacDepthMeters` ajouté à l'entrée, `TireSurface` passé `internal` ; burnout testé pneus à 100 °C et voiture retenue (la température moyenne monte trop lentement).
- Prompt 02 : `TireEmission`/`TireEmissionSet`, `VehiclePresentation.TireEmissions`, scénarios « publication des compteurs » et « transmission à la présentation ». `TireEmissionModel.Read` publie surface dominante et contact. Aucun écart.

- Prompt 03 : [`VehicleTireEmissions`](../../../src/RacingGame.Client/Vehicle/VehicleTireEmissions.cs) (4 émetteurs par roue), [`EmissionParticleBudget`](../../../src/RacingGame.Physics/Presentation/EmissionParticleBudget.cs) (testé en headless), `tools/verify_tire_emissions.gd`. `WheelDust`, `dustWeight`, `VehicleView._track` et le paramètre `track` de `Bind` supprimés. Écart : classe pure placée dans `Physics/Presentation` (le headless ne référence pas le client) ; contrôle Godot non exécuté (Godot indisponible).

## Prompts

- [Prompt 01 — Modèle d'émission dans le solveur](prompt-01.md) — Fait
- [Prompt 02 — Publication des émissions](prompt-02.md) — Fait
- [Prompt 03 — Rendu des émissions dans Godot](prompt-03.md) — Fait — dernier prompt du plan

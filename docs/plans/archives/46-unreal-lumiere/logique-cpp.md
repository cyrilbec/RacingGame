# Logique réécrite en C++ hors FrameView — plan 46

Liste tenue par l'orchestrateur à partir des comptes rendus des prompts. Chaque calcul ici doit être remonté dans l'hôte.

## Par prompt

- Prompt 01 : aucune (repère de route copié tel quel depuis l'hôte).
- Prompt 05 : pose de caméra de capture (RacingCapture::ComputePose, contrat-capture.md) et séquencement des vues du directeur.
- Prompt 10 : formules de météo (Cover, Excess, brouillard, saturation, Heat) réécrites en C++ dans RacingWeather::Step.
- Prompt 12 : RoadZ calculé dans RacingEnvironment::Tick (body.position.z - rayon de roue) et poids du mirage (Heat, MirageAllowed).

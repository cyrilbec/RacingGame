# Prompt 03 — Rayon de roue par essieu : frontière et client

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rayon.md](contrat-rayon.md).

- Objectif : le Host publie le rayon avant, le client fait tourner et place chaque roue avec le rayon de son essieu ; `visual.importedFrontWheelRadiusMeters` est pris en compte.
- Fichiers de départ : section « Frontière et client » du contrat ; `VehiclePackageDefinition.cs` (~l.141, ~l.194-195) pour la clé visuelle ; `VehicleAssembler.cs` ~l.22 (`SetModel`). Le client lit `SessionInfo`/`FrameView` uniquement : ajouter `FrontWheelRadiusMeters` au contrat de frontière (`docs/ARCHITECTURE.md`, « Frontière client »), sans accès direct à `Physics`.
- Échelle de rotation et de taille d'une roue avant = rayon physique avant / rayon importé avant ; arrière inchangé.
- Scénario : compléter `WheelRadiusScenarios.cs` d'un cas « rayon par essieu : frontière » (GT3 R avec rayon avant 0,3175, 1 s à 20 m/s : vitesse angulaire avant publiée dans `FrameView` = v / 0,3175 à 1 % près, `SessionInfo.FrontWheelRadiusMeters` = 0,3175). Ne pas modifier les cas du prompt 02.
- Scénarios d'itération : `RG_ONLY="rayon par essieu|architecture|frontière|Empreinte du solveur"` ; fin de prompt : headless complet.
- Critère de sortie : scénarios verts ; scénario « architecture » vert ; sans les nouvelles clés, comportement visuel inchangé (même calcul qu'avant quand les rayons sont égaux).

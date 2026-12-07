# Prompt 09 — Clients : gerbes par les systèmes natifs

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-particules.md](contrat-particules.md), [contrat-niagara.md](contrat-niagara.md), [contrat-apparences.md](contrat-apparences.md).

- Objectif : les deux clients dessinent `SprayBow` et `SprayJet` depuis les particules de l'hôte, sans calcul de position ni de vitesse ; la brume (`SprayPuffs`) ne change pas.
- Godot (`src/clients/RacingGame.Client.Godot/Gameplay/SprayView.cs`) : `Present` l.137, `EmitCar` l.144-171 et `Emit`/`Jitter` l.173-180 remplacés par une boucle sur les particules de genre gerbe (`host.Buffers.ParticleSpawns`, passé par `RacingGameRoot.cs` comme pour le panneau de télémétrie l.293) ; `AddEmitter` l.88 paramétré par la table (capacité, vie, échelle, courbe, fondu `Fade = 1`, couleur) ; `Bind` l.123 et `WheelContactPosition` ne servent plus à la gerbe (les garder s'ils servent ailleurs). Compteur `EmittedCount` conservé (vérification `RacingGameRoot.Presentation.cs` l.199).
- Unreal (`Source/RacingGame/RacingSpray.cpp/.h`) : proue et jet par `FRacingNiagaraFeed` (émetteurs `E_SprayBow`, `E_SprayJet` déjà produits au prompt 06) ; repli sur les bassins actuels si `Feed.Init` est faux ; brume inchangée ; `RacingRender::MaxSpray` n'est plus lu pour proue et jet (ne pas toucher `RacingRenderQuality.cpp`).
- Champs que les rendus cessent de lire (`Effects.SprayBowSpawns`, `SprayJetSpawns`) : affichés par les panneaux de diagnostic (Godot `FfbTelemetryHud.cs` l.121, Unreal `RacingViewReadout.cpp`) pour « frontière : champs consommés » des deux clients, sans exception.
- Scénarios d'itération : `RG_ONLY=particules :|frontière : champs consommés|frontière : accès|frontière : client Unreal` ; `verify_tire_emissions.gd` (il vérifie aussi la gerbe, `RacingGameRoot.Presentation.cs` l.199) ; `tools/unreal/build.ps1`, `tools/unreal/test.ps1`.
- Critère de sortie : builds Godot et Unreal verts, scénarios et script ciblés verts. Essai en jeu à lister : pluie forte, passage dans une flaque à 100 km/h, voiture adverse devant (Imola).

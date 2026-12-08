# Prompt 08 — Unreal : fumée volumétrique

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-sondes.md](contrat-sondes.md), [contrat-unreal.md](contrat-unreal.md).

- Préalable : S2 positive et `UnrealVolumetricParticles` déclaré au prompt 02 ; sinon le prompt est `Fait` sans changement, avec l'acquis « sonde S2 négative, réglage non déclaré ».
- Objectif : `v` = 1 : la fumée des pneus et la poussière de `NS_RgParticles` (plan 81 : émetteurs de fumée et de poussière, noms dans les acquis du plan 81) sont rendues en volumes hétérogènes (moyen trouvé par S2), mêmes positions, durées de vie et densités que les sprites (données de l'hôte inchangées) ; `v` = 0 : sprites actuels. Un seul des deux rendus actif à la fois.
- Fichiers de départ : `tools/unreal/rg_particles.py` (générateur de `NS_RgParticles`, plan 81 : ajout des émetteurs ou du rendu volumique, paramètre utilisateur `VolumetricSmoke` booléen) ; nouveau `RacingVolumetricSmoke.h`/`.cpp` (`ApplyVolumetricSmoke`, pose le paramètre utilisateur et les variables console de S2) ; `RacingRenderSettings.cpp` (`case` d'une ligne) ; `Tests/RenderSmokeTest.cpp` (`RacingGame.Render.Smoke` : paramètre utilisateur et variables relus pour 0 et 1).
- Ne pas modifier les données publiées par l'hôte ni les scénarios des particules du plan 81.
- Scénarios d'itération : `RG_ONLY=rendu :|particules|frontière : client Unreal` ; `build-materials.ps1` (ou la commande de génération Niagara du plan 81), `build.ps1`, `test.ps1`.
- Critère de sortie : contrôles ci-dessus verts ; `UnrealVolumetricParticles` absent des manques du garde-fou.

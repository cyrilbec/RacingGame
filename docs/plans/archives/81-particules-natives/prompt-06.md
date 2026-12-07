# Prompt 06 — Unreal : production de NS_RgParticles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-niagara.md](contrat-niagara.md), [contrat-apparences.md](contrat-apparences.md).

- Objectif : produire `NS_RgParticles` (émetteurs des genres des pneus : Smoke à Shred, plus SprayBow et SprayJet tout de suite pour ne pas y revenir) par la voie de production du « Verdict » de `contrat-niagara.md`, avec les paramètres utilisateur du contrat et la voie d'alimentation retenue.
- Selon le verdict :
  - Python : `tools/unreal/rg_niagara.py` (sur le modèle de `rg_particles.py`), appelé par `tools/unreal/build_materials.py` ; journal `RG_NIAGARA construit <n> émetteurs`.
  - C++ éditeur : module `Source/RacingGameEditor/` (déclaré dans `RacingGame.uproject`, Type Editor) et `URgBuildNiagaraCommandlet` à partir du prototype du prompt 01 ; lancé par `tools/unreal/build-materials.ps1` après les matériaux (`-run=RgBuildNiagara`) ; `RacingGameEditor.Target.cs` existant ; `check-boundary.ps1` doit accepter le module (frontière : il ne lit que `rg_*.h` s'il lit l'hôte, idéalement rien).
  - Manuel : recette pas à pas dans `src/clients/RacingGame.Client.Unreal/README.md`, section « Niagara : création manuelle » (chaque émetteur, module, paramètre utilisateur, réglage, chemin), exception `.gitignore` `!Content/RacingGame/Niagara/` ; puis compte rendu `Bloqué (attente utilisateur : recette README « Niagara : création manuelle »)` sans attendre : les prompts 07 et 09 se font quand même (repli).
- Émetteurs : renderer et collision selon `Shape`, `Collision`, `Lit` de la table ; matériaux des particules existants (`rg_particles.py` : `M_RgSpray`, `M_RgParticleDebug`) ou nouveaux dans ce fichier (paramètre « Particle Color », fondu de profondeur pour les bouffées) ; texte seul.
- Vérification : script ou commandlet qui recharge le système et liste ses émetteurs et paramètres utilisateur ; tous ceux du contrat présents, sinon échec.
- Scénarios d'itération : aucun headless ; `tools/unreal/build-materials.ps1` puis `tools/unreal/build.ps1` et `tools/unreal/test.ps1`. Ne pas lancer la suite headless pendant un import Unreal.
- Critère de sortie : `NS_RgParticles` construit par l'outillage (ou recette écrite, verdict manuel), liste vérifiée ; aucun code de jeu modifié.

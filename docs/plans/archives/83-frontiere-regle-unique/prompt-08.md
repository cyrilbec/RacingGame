# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Documentation (point 3 et règles nouvelles) :
  - `docs/contrat-client.md`, « Ce qui reste au moteur » : retirer audio FMOD, entrées matériel (DirectInput) et retour de force, tenus par l'hôte (le moteur ne fait que fournir les DLL FMOD voisines) ; « Descriptions de scène » : ajouter `wallGround` (grille d'altitude de la chaussée, plan du sol des tampons, base64 float32) ; « Ajouter un moteur » : constantes de présentation dans `rg_host.h` (`RG_*` de `PresentationConstants`).
  - `docs/ARCHITECTURE.md`, « Frontière client » : le client Godot est soumis au contrôle « frontière : client Godot sans fichier de contenu » ; la grille des murs est calculée par le cœur (`WallGroundGrid`) ; les constantes de règle des deux clients sont dans `PresentationConstants`, vérifiées par « frontière : constantes de présentation ». Modules : ligne `RacingGame.Frontend` (`Scene/` : grille des murs).
  - README touchés seulement si une procédure change (`src/RacingGame.Host/README.md`, ajout d'un champ).
- Validation complète (`AGENTS.md`) : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine ; Unreal absent : `AVERT` signalé. Puis `./tools/unreal/prepare.ps1` (réimport de la grille des murs), qui doit finir sans rien d'absent.
- Correction d'un échec de code délicat : sous-agent `sonnet` demandé explicitement.
- Archivage et essais (`docs/plans/README.md`, fin de plan). Essai en jeu à demander : Long Beach, qualité Haut, Godot puis Unreal : traces à hauteur de roue sur les murs béton (Godot inchangé, Unreal calé sur l'axe de route), HUD (graphe FFB, notice, suspensions, écrans de bord) inchangé.

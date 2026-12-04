# Prompt 07 — Revue du diff

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : revue bornée. D'abord `git diff --stat -M main...HEAD`, puis dossier par dossier : `src/RacingGame.Host.Native`, `tools/native`, `src/RacingGame.Unreal/Source`, `src/RacingGame.Unreal/Config`, `src/RacingGame.Host/Session`, `src/RacingGame.Launcher`.
- Corriger :
  - règle dans `Host.Native` qui devrait être dans `Host` (choix de partie, dossier, verrou, lien recodés) ; chemin du dossier de Godot resté en dur ;
  - structure C et miroir C# désalignés (ordre, taille, `struct_size`) ; export sans conversion d'erreur ; chaîne UTF-8 lue sans contrôle de NULL ; tampon de `rg_session_resolve` écrit au-delà de sa capacité ;
  - verrou non rendu quand `rg_host_create` échoue après l'avoir pris, ou quand `rg_host_destroy` suit une erreur ;
  - décision dans le client Unreal : sens donné à une touche ou à un geste de souris, pause ou sortie décidée hors d'un événement de l'hôte, borne ou texte de réglage recopié ;
  - code virtuel supposé au lieu du code de balayage ; table recalculée à chaque image ; allocation par image dans `Tick` (clavier, souris, HUD) ;
  - pointeur de l'hôte utilisé après `DestroyHost` (changement de carte, sortie) ; `OpenLevel` en boucle quand la carte manque ;
  - constante de `rg_host.h` écrite en nombre dans le client ; process ou P/Invoke dans le launcher.
- Ne pas modifier les valeurs ni les seuils des scénarios ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=natif :|lien :|options :|frontière|architecture` ; fin de prompt : mêmes scénarios, `./tools/native/publish-host.ps1`, `./tools/native/run-bench.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : corrections commitées ou écarts listés dans le compte rendu.

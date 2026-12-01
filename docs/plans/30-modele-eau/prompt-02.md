# Prompt 02 — Loi λ(h, v) graduée

Modèle : Sonnet, thinking high (choix de forme de loi et calage de constante).

Contrats à lire : [contrat-modele.md](contrat-modele.md).

- Objectif et périmètre : remplacer la saturation à 0,3 mm par la fonction continue `f(h)` du contrat, calée pour que le scénario du prompt 01 passe. Ne touche pas au sec ni aux autres lois du pneu.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/Aquaplaning.cs` (`Lift`, `FullLiftDepthMeters`) ; `src/RacingGame.Physics/README.md` ligne ~111 (constantes) à mettre à jour.
- Scénarios d'itération : `RG_ONLY="aquaplanage"` ; fin de prompt : headless complet.
- Règles : ne change aucun seuil de scénario existant. Si un scénario existant d'aquaplanage échoue à cause de la nouvelle forme, le signaler sans le changer (le prompt 03 traite le calage). Le sec reste identique au bit (scénarios sec inchangés).
- Critère de sortie : scénario du prompt 01 vert ; headless sans régression hors scénarios d'aquaplanage signalés ; commit `feat(plan 30): loi λ graduée par l'épaisseur`.

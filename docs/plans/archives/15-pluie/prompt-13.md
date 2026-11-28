# Prompt 13 — Validation complète et cohérence

Modèle : Haiku, thinking low

**But.** Valider le chantier et la documentation, puis clore le plan.

**Travail.**
1. `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si des ressources restent à importer). Échec : vérifier s'il est préexistant (`git stash`) et le signaler sans le corriger ; sinon le corriger, avec un sous-agent `sonnet` si le code est délicat.
2. Cohérence : `docs/ARCHITECTURE.md` (modules touchés, chemin de présentation de l'eau, couplage pare-brise/essuie-glaces), `docs/PHYSICS.md`, `docs/tire-model.md`, `docs/replay.md`, README physique, audio, client, IA. Liens valides ; aucune mention de « mouillé binaire » restante.
3. Scénario « architecture » vert (aucune nouvelle référence de projet non déclarée).
4. Fin de plan selon `docs/plans/README.md` (archivage, commit).
5. Compte rendu : résultats et échecs ; essais en jeu restants à lister pour l'utilisateur, avec la manière de lancer la branche :
   - averse passagère ×20 à Imola : apparition puis disparition des flaques, trajectoire qui sèche ;
   - freinage et virage rapide en slick sous I 50, puis en pneus pluie ;
   - aquaplanage dans la flaque la plus profonde : allègement du volant (Moza R12) ;
   - pare-brise et balais (effacement synchronisé, silence sur vitre mouillée, broutement sur vitre sèche) ;
   - lisibilité sous I 100 (brouillard, gerbes), coût GPU ;
   - feu de pluie, HUD.

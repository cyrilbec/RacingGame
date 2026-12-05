# Prompt 11 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-profil.md](contrat-profil.md).

- Objectif : relire `git diff main...HEAD`, corriger les erreurs ou les signaler.
- Points à vérifier : signe de la normale inclinée (monter une dent freine, ne pousse pas) ; signe de `d` et convention gauche ; continuité de la hauteur aux coudes, aux bouts et au bord latéral à 1 ms de déplacement (22 m/s) ; roue inclinée ou cap dégénéré ; `sinc` négatif (cap en travers) ; identité au bit sans `kerbs.json` ; 0 allocation ; rejeu refusé sous l'ancienne révision ; concordance de phase entre `build_kerbs.py`, le GLB généré et `KerbTeethField` (même `s` au même point du monde).
- Python : `-I` sur tout ce qui lit des fichiers téléchargés ; licences de `content/trackside/SOURCES.md` toutes CC0.
- Ne pas modifier les scénarios « dents : » ni leurs seuils ; en ajouter est permis.
- Contrôles : `RG_ONLY=dents :|pneu|empreinte|frontière|architecture` ; tests Python de `tools/content/trackside/`.
- Critère de sortie : constats listés avec leur sort (corrigé, signalé), contrôles verts.

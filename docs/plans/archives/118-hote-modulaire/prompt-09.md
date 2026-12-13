# Prompt 09 — Revue du diff

Modèle : Sonnet, thinking high (ordre du Tick et égalité au bit)

Contrats à lire : [contrat-interface.md](contrat-interface.md), [contrat-reference.md](contrat-reference.md).

- Objectif et périmètre : lire `git diff main...HEAD`. Vérifier : ordre des modules identique à l'ordre d'origine (sauf déplacements d'écriture justifiés au prompt 04) ; aucune lecture d'un bloc avant son écriture ; sources croisées résolues à la composition, aucun délégué ni allocation dans `Tick` ; aucune méthode vide obligatoire ; `Dispose` des modules dans `DisposeCore` ; référence, masque et séquence inchangés depuis le prompt 01 (`git log` du fichier) ; aucun changement de `Host.Contract`, de `FrameView` ni de l'API C.
- Corriger les erreurs trouvées, ou les signaler si la correction dépasse la revue. Ne modifier aucun fichier de scénario du plan ni la référence.
- Scénarios d'itération : `RG_ONLY=hôte : vue rejouée identique|frontière : écrivain unique|fonctionnalités|ContratHote` si du code change.
- Critère de sortie : Acquis : corrections faites (fichier, nature) ou « aucune ».

# Prompt 05 — Revue du diff

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-processeur.md](contrat-processeur.md), [contrat-materiel.md](contrat-materiel.md).

- Objectif et périmètre : relire `git diff main...HEAD` et corriger les écarts au contrat, ou les signaler s'ils dépassent une retouche. Points à vérifier :
  1. Traitement par défaut identique au bit : `ForceFeedbackProcessor` inchangé hors déclaration d'interface ; aucun changement d'ordre dans `Tick`, `Preview`, `FinishTest`.
  2. Threads : le worker DirectInput reste seul propriétaire du périphérique ; `WaitForPhysics` affecté après le constructeur comme avant ; `_processor`, `_lastOutput` touchés par le seul thread de `Tick` ; aucun verrou ajouté.
  3. Aucune allocation nouvelle par `Tick` (fermetures créées au constructeur seulement).
  4. Recréation du processeur au changement de descripteur ; `Stop` de l'ancien appelé avant.
  5. `CadenceTimer` identique à l'ancien (constantes, repli).
  6. JSON : profil sans clé relu sans migration ; identifiant inconnu conservé.
- Ne pas modifier les scénarios ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=processeur|runtime DirectInput|traitement, rejeu et cycle de vie|garde de pureté|architecture` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : écarts corrigés ou listés dans le compte rendu ; scénarios verts.

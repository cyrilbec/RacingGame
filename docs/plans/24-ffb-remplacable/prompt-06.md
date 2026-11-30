# Prompt 06 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : documentation, validation complète, archivage. Pas de nouvelle fonctionnalité ; une correction de code délicate est confiée à un sous-agent `sonnet`.
- Documentation (sections ciblées, pas de réécriture) :
  - `docs/ARCHITECTURE.md` : tableau des projets (rôle de `Controls` : runtime FFB et matériel injecté ; `Controls.DirectInput` : pile matérielle et implémentation d'`IForceFeedbackHardware`) ; ligne `RacingGame.Host` : corriger « Ne référence ni Audio.Fmod ni Controls.DirectInput » (la référence à `Controls.DirectInput` reste jusqu'au plan 23) ; « Points d'extension » : nouvelle puce « Autre traitement FFB » (`IForceFeedbackProcessor`, `ForceFeedbackProcessorCatalog.Register`, `HostOptions.ForceFeedbackProcessors`, choix F8 enregistré dans `ProfileFfb.Processor`) ; tableau « Threads », ligne « Retour de force ».
  - `docs/force-feedback.md`, section « Du contact à la base » (~l.47) : processeur et matériel remplaçables, en deux phrases.
  - `src/RacingGame.Controls/README.md` et `src/RacingGame.Controls.DirectInput/README.md` : emplacement du runtime.
- Validation : `./tools/verify-quick.ps1` complet depuis la racine ; échec → correction (escalade du skill `launch-plan`).
- Archivage : `git mv docs/plans/24-ffb-remplacable docs/plans/archives/`, liens corrigés, commit.
- Critère de sortie : validation complète verte. Essai en jeu à demander : Porsche, circuit par défaut, Moza R12 V2 ; F8 affiche « Traitement : Physique » (liste désactivée) et les curseurs ; ressenti identique à `main` ; essai du menu (bouton d'essai F8) ; perte de focus et reset coupent la force.

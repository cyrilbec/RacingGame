# Prompt 02 — Barrières fixes amortissantes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-realisations.md](contrat-realisations.md).

- Précondition : prompt 01 Fait et contrat complet pour au moins un segment de barrière pilote. Sinon, `Bloqué` sans coder.
- Charger les obstacles rigides et segments amortissants du manifeste. Conserver les collisions rigides existantes et éviter leur double activation devant une couche de pneus. Pour une entrée invalide, signaler la cause et conserver la collision d'origine.
- Intégrer la compression et le retour amorti des pneus dans le cœur. Le segment garde sa pose, sa butée et son état intact. Publier la compression physique à chaque pas pour le rendu. Le travail de contact dissipe de l'énergie sur un cycle sans force de traction ni traversée.
- Fichiers de départ : `StageCollisionQuery`, `VehicleSimulator.AdvanceChassis`, `StagePackage.Load`, `StageSetup` et `PhysicsSession`, cités dans `contrat-realisations.md`. Retrouver ces symboles et leurs scénarios headless ciblés avec une recherche bornée. Le prototype `TracksideStudy*.cs` sert uniquement de référence d'essai et ne doit pas être promu tel quel.
- Écrire d'abord les scénarios : mur témoin, choc lent et rapide, choc oblique, contacts simultanés et jonction de segments, compression et retour sans rupture, butée, rebond et réinitialisation. Vérifier l'empreinte sans configuration.
- Ne pas modifier les seuils ou scénarios existants de physique ; un conflit est `Bloqué (échec : …)`. Ne pas recopier le solveur synthétique de l'étude ni introduire un effet sans unité ou calibration.
- Scénarios d'itération : `RG_ONLY=<fragments du diff>` ; fin de prompt : headless ciblé via `./tools/rg-only-from-diff.ps1`.
- Critère de sortie : tous les scénarios passent, aucune traversée, mesure cohérente au contrat, aucun changement par défaut hors segment configuré.

# Prompt 06 — Validation, documentation, archivage

Modèle : Haiku, thinking low (finalisation et validation).

- `./tools/verify-quick.ps1` complet. Échec : vérifier s'il est préexistant (`git stash`) et le signaler sans le corriger ; sinon le corriger, avec un sous-agent `sonnet` si le code est délicat.
- Documentation : README physique, `src/RacingGame.Client/vehicles/README.md` (champs `kinematics`), [force-feedback.md](../../force-feedback.md) (couple par travaux virtuels), README du headless (scénarios ajoutés).
- Mercedes (déjà fusionnée, plan 04 archivé) : signaler à l'utilisateur que ses points d'ancrage restent à fournir (aucune valeur inventée ici) ; elle garde le comportement actuel.
- Liste des essais Moza restants ; archivage du plan avec `git mv`, liens corrigés.

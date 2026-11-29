# Prompt 06 — Validation, documentation, archivage

Modèle : Haiku, thinking low (finalisation et validation).

- `./tools/verify-quick.ps1` complet. Échec : vérifier s'il est préexistant (`git stash`) et le signaler sans le corriger ; sinon le corriger, avec un sous-agent `sonnet` si le code est délicat.
- Documentation : README physique, `src/RacingGame.Client/vehicles/README.md` (champs `kinematics`), [force-feedback.md](../../../force-feedback.md) (couple par travaux virtuels), README du headless (scénarios ajoutés).
- Documenter le Hub (prompt 07) dans le README du client.
- Vérifier que la Mercedes a bien reçu `kinematics` (prompt 05) ; documenter les deux voitures.
- Liste des essais Moza restants ; archivage du plan avec `git mv`, liens corrigés.

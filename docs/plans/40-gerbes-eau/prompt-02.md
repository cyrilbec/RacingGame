# Prompt 02 — Implémenter le panache

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-panache.md](contrat-panache.md).

- Objectif : implémenter `SprayPlume` (`src/RacingGame.Host/Presentation/SprayPlume.cs`) selon les formules et l'ordre du `Step` du contrat, pour faire passer les scénarios « gerbe : » écrits au prompt 01.
- Ne pas modifier `src/RacingGame.Physics.Headless/SprayPlumeScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)` avec la valeur mesurée et le calcul attendu.
- État : par voiture, anneau de `PuffsPerCar` bouffées stockant `c0`, `u0`, `m0` et l'âge (pas la position courante : `Puff(car, k)` évalue les formules analytiques) ; accumulateurs `masse` et `depuis` ; `Rates` du dernier pas. Tableaux alloués au constructeur ; ni LINQ, ni fermeture, ni interface dans `Step`, `Concentration`, `WindscreenIntake`.
- Calcul en `float` ; `MathF` ; entrées non finies (position, vitesse, débit, `dt`) → ignorées comme dans `WindscreenDrops.Step` (~125).
- `Reset()` vide anneaux et accumulateurs.
- Fichier sous 500 lignes.
- Itération : `RG_ONLY="gerbe :"`.
- Critère de sortie : les quatre « gerbe : » passent ; headless complet vert.

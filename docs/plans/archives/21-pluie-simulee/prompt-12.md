# Prompt 12 — Revue

Modèle : Sonnet, thinking high

- Objectif : relire `git diff main...HEAD` (hors `docs/plans/`) contre les contrats du plan (lus seulement pour vérifier) : signes du repère vitre (x = −Y caisse, y vers le haut de la pente, normale `(sinθ, 0, cosθ)`), unités (m, m³, mm de `TerminalVelocityMps`, µm de la texture du film), conservation du volume, absence d'allocation dans `Step` et dans `Present`, `WindscreenWater` sans Godot et ancien constructeur identique au bit près.
- Corriger les erreurs de signe ou d'unité trouvées ; signaler sans corriger ce qui changerait un contrat.
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = le signaler dans le compte rendu.
- Validation : `./tools/verify-quick.ps1` complet depuis la racine (Godot compris), en lieu et place du dernier prompt, qui ne valide pas (demande de l'utilisateur) ; un échec se corrige ici (escalade du skill `launch-plan`).
- Critère de sortie : `verify-quick` complet passé, chiffres clés rapportés (temps CPU du scénario `budget`, surcoût GPU de `verify_rain_render.gd`, nombre de gouttes).

# Prompt 09 — Revue du diff

Modèle : Sonnet, thinking high

- Objectif et périmètre : lire `git diff main...HEAD` (C#, Python, lots ; les `trackside_physics.json` générés seulement par sondage). Vérifier : signes et unités (compression positive vers l'intérieur, force selon `Normal`, ISO 8855, SI) ; passivité de l'hystérésis (énergie restituée ≤ η × énergie de charge) ; chemin sans `unloadEnergyFraction` inchangé ; option coupée qui ne touche ni objets `mobile` ni `rigid` ; zéro allocation dans `Step` ; aucun état statique dans le transport d'option ; aucun nom de circuit en dur dans le code.
- Corriger les erreurs trouvées, ou les signaler dans le compte rendu si la correction dépasse la revue.
- Ne pas modifier `ChocPneusScenarios.cs`, `TireBarrierScenarios.cs`, `TireBarrierHysteresisScenarios.cs`, `TireBarrierOptionScenarios.cs` ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=TireBarrier|ChocPneus|Options` si du code change.
- Critère de sortie : Acquis : corrections faites (fichier, nature) ou « aucune ».

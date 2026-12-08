# Chantier « saisons, Road Atlanta » — index

Orchestrateur : Haiku, thinking low

Objectif : végétation, herbe, brume, limpidité, air chaud, météo et température proposées selon la date et le climat de chaque circuit ; données et moteurs pour les cinq circuits, contenu saisonnier (arbres nus, palettes d'automne) pour Road Atlanta, validé en jeu avant le plan 92. Étape 4 de 4, première partie.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 91-saisons-road-atlanta

## Règles communes

- Plan écrit le 2026-12-07, mis à jour le 2026-12-08 : le prompt 01 vérifie ses hypothèses et fusionne `main` ; s'il est `Bloqué`, mettre le plan à jour par `/write-plan 91` avant tout autre prompt.
- La température choisie ou proposée alimente aussi la physique (évaporation de l'eau, décision du 2026-12-08) ; sans `HostConditions.AirTemperatureC`, physique identique au bit. « Actuel », ou saison « Feuillage actuel » : végétation d'aujourd'hui.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt, suite complète et banc headless au prompt 14, banc GPU au prompt 11, suite complète et Godot au prompt 12.

## Contrats figés

- [contrat-climat.md](contrat-climat.md) : normales mensuelles dans `site.json`, proposition météo, brume, limpidité, air chaud, cas.
- [contrat-phenologie.md](contrat-phenologie.md) : `phenology.json`, herbe, modèle de saison, cas.
- [contrat-vue-saisons.md](contrat-vue-saisons.md) : bloc `SeasonView`, options, réglage F+22.
- [contrat-contenu-saisons.md](contrat-contenu-saisons.md) : variantes nues, palettes d'automne, application dans les deux moteurs.
- [contrat-temperature-physique.md](contrat-temperature-physique.md) : température de l'option jusqu'à l'évaporation, `WeatherPresets.Create(..., dryAirC)`, `HostConditions.AirTemperatureC`, cas calculés à la main.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Vérification au démarrage](prompt-01.md) — Fait (sans tests, décision utilisateur)
- [Prompt 02 — Normales climatiques des cinq circuits](prompt-02.md) — Fait (sans tests ; nuages, brouillard, turbidité estimés, normales d'Imola non téléchargées) — dépend de 01 — vague 1, parallélisable avec 03, 07 et 13
- [Prompt 03 — Phénologie des essences et herbe](prompt-03.md) — Fait (sans tests ; dates estimées à confirmer) — dépend de 01 — vague 1, parallélisable
- [Prompt 07 — Arbres nus et palettes d'automne de Road Atlanta](prompt-07.md) — Fait (sans tests ; cuisson Blender des GLB nus NON faite, à lancer avant 08 et 09) — dépend de 01 — vague 1, parallélisable
- [Prompt 13 — Scénarios physiques de la température saisonnière](prompt-13.md) — Fait (sans tests, décision utilisateur) — dépend de 01 — vague 1, parallélisable (seul de la vague à compiler)
- [Prompt 04 — Scénarios saisons et climat](prompt-04.md) — Fait (sans tests ; contrat-climat : cas « 13,33 » à corriger, scénario suit la formule) — dépend de 02, 03, 13
- [Prompt 05 — Modèles de saison et de climat](prompt-05.md) — Fait (sans tests ; cas du 31 décembre corrigé à 16/31 selon la définition) — dépend de 04
- [Prompt 06 — Vue, options et proposition météo](prompt-06.md) — Fait (sans tests, `--check` non lancé, en-tête à régénérer) — dépend de 05
- [Prompt 14 — Température saisonnière dans la physique](prompt-14.md) — Fait (sans tests ; défaut 20 °C : préréglages pluvieux évaporent ~15 % plus vite) — dépend de 06, 13
- [Prompt 10 — Brume, limpidité et air chaud](prompt-10.md) — Fait (sans tests) — dépend de 14
- [Prompt 08 — Godot : végétation et herbe selon la saison](prompt-08.md) — Fait (sans tests ; floraison inerte, cartes AC sans saison, imposteur nu à vérifier) — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Unreal : végétation et herbe selon la saison](prompt-09.md) — Fait (sans compilation ni essai ; build-materials.ps1 puis prepare.ps1 à lancer par l'utilisateur) — dépend de 08 — essai en jeu
- [Prompt 11 — Mesure des coûts des saisons](prompt-11.md) — Fait (banc écrit, mesure non faite) — dépend de 09, 10
- [Prompt 15 — Revue du diff physique](prompt-15.md) — Fait (revue sans constat ; défaut 20 °C pour les parties hôte, voulu) — dépend de 11
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 15

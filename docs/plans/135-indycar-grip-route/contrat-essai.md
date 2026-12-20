# Contrat — essai en jeu, pilote seul

Lu par les prompts 05 et 06. Un seul pilote : la conclusion est une impression individuelle, jamais une preuve de fidélité.

- Conditions : IndyCar Road, Long Beach, sec, alternés chauds, 20 L, 540°, mêmes réglages de base FFB et de gain global dans les deux jeux, consignés (base, micrologiciel, gain, filtres, cadence).
- Versions : A = `main` ; B = branche du chantier. Si l'option `physicsModel.roadProfile` est active sur l'IndyCar dans B, A et B diffèrent aussi par elle seule.
- Égalisation : régler le gain global pour que l'effort ressenti dans la longue courbe soit le même dans A, B et rF2, avant les tours notés, puis ne plus y toucher.
- Déroulé : 3 tours par version dans l'ordre A, B, rF2, B, A. Sur chaque tour, noter de 1 à 5 : « je sens l'avant partir avant qu'il ne pousse » (grip) et « je reconnais raccords, bosses et vibreurs les yeux sur la piste » (route). Noter aussi les à-coups, oscillations ou saturation du volant.
- Feuille : section « Essai 135 » de `docs/force-feedback.md`, tableau tours × version × deux notes, plus remarques.
- Verdict par axe : meilleur, équivalent ou moins bon que A, et que rF2. Un à-coup, une oscillation ou une saturation absente de A suffit à refuser B, quelles que soient les notes.

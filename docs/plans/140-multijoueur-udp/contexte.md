# Contexte — multijoueur unifié, plan 4 : UDP, programmes et vérification des tours

Source de la conception : [fiche de cadrage](../etudes/cadrage-multijoueur-unifie.md), statut « décidé (C) », sections « Multijoueur en réseau » (architecture, découpage, plan 4), « Compléments, points 2 et 4 » (déterminisme entre machines, jeton de session) et « Réussi si » (critères réseau). Phase A : plans [136](../archives/136-multijoueur-unifie/index.md), [137](../archives/137-multijoueur-directeur/index.md), [138](../archives/138-multijoueur-reseau-simule/index.md) et [139](../archives/139-multijoueur-reseau-robuste/index.md) ; la conception HMAC et le code de connexion viennent du [contrat des participants du 139](../archives/139-multijoueur-reseau-robuste/contrat-participants.md), § 2.

## Branche empilée

Ce plan part de `feature/multijoueur-reseau-robuste` (plan 3b), non fusionné. La revue compare à cette branche. Fusion dans l'ordre : plans 1, 2, 3a, 3b, puis ce plan.

## Décisions de découpage

- **Le réseau passe toujours par le « mode réseau » du plan 3b** : piste du serveur, effets et classement sérialisés, poignée de main. Les messages à créneau de pool (`TrackEffectsMessage`, `StandingsMessage`) ne traversent jamais le fil : l'encodeur les refuse.
- **Un fil, deux canaux** : les états des voitures en non fiable, tout le reste en fiable ordonné (la même répartition que `SimulatedNetwork`). Les messages fiables sont signés (HMAC tronqué) une fois la poignée de main faite.
- **Le pas de simulation ne touche jamais un socket** : un thread réseau par extrémité, des anneaux d'octets à un producteur et un consommateur entre le pas et ce thread. Le pas encode et décode, sans allocation.
- **Conditions injectées côté émetteur, en pas** : le banc en boucle locale UDP rejoue les conditions de référence (100 ms ± 20 ms, 2 % de pertes) avec de vrais paquets ; les seuils sont ceux des plans 3a et 3b, sans égalité au bit (l'ordonnancement des threads n'est pas reproductible).
- **Héberger = serveur dans le processus du jeu**, avancé par le thread de la session comme aujourd'hui ; le joueur de l'hôte s'y connecte en UDP sur 127.0.0.1, par le même code qu'un client distant. **Rejoindre** = session sans serveur ni IA, horloge réglée sur le serveur par `RealtimePhysicsLoop.TimeScale = 1 + ClockSync.Rate`.
- **Même contenu des deux côtés** : le client choisit le même circuit, les mêmes conditions et une voiture que le serveur possède ; la poignée de main compare les empreintes et refuse avec la raison. Une session imposée par le serveur (circuit et météo reçus) relève du plan 5.
- **Serveur dédié** : programme console qui lit le dossier `content/` complet (question ouverte 3 tranchée : pas de paquet réduit au plan 4) et un fichier `server.json`. Il se compile pour `linux-x64` ; l'essai sous Linux reste à l'utilisateur.
- **Vérification des tours en fin de course** : le client envoie son replay hybride après l'arrivée ; le serveur le re-simule dans un thread de fond et compare au bit près aux états reçus (même mode de calcul) ou avec la tolérance documentée (mode de calcul différent). La mesure 5 sous Linux n'est pas faite : le mode exact se vérifie entre deux processus Windows, la tolérance est conçue mais son seuil reste à confirmer par l'utilisateur.
- **Bande passante relevée, pas encore tenue** : au plan 3b, les journaux de piste pèsent environ 730 ko/s par client avec 6 voitures ; le budget de la fiche (moins de 1 Mbit/s par client avec 32 voitures) demande de les compacter et de réduire la fréquence des voitures lointaines. Le plan 4 mesure par type de message ; la réduction est le travail du plan 5 (« réglage des fréquences d'envoi et de la quantification d'après les mesures réelles »). Le réseau local de l'essai (2 humains, 14 IA) supporte le débit mesuré.
- **Failles laissées par le 3b** (`docs/ARCHITECTURE.md`, « Multijoueur réseau ») : corrigées ici, avant l'ouverture à un vrai réseau.

## Critère de sortie du plan

- Sans mode multijoueur, rien ne change : `CourseConforme`, `Determinisme` et `HoteReference` passent sans régénération.
- Encodage : aller-retour au bit près de chaque message ; version et empreintes vérifiées à la poignée de main.
- Boucle locale UDP, conditions de référence : prédiction sous 0,5 m, contacts conservés et appliqués une fois (ΔV relevés), piste sous les seuils du 3b, arrivée et reconnexion ; débit relevé par type de message.
- Un client héberge et un autre rejoint dans deux sessions headless reliées en UDP ; le serveur dédié tient une course seul.
- Le serveur vérifie les tours d'un client honnête au bit près et annule ceux d'un client qui falsifie ses états.
- **Essai en jeu** (utilisateur, deux PC) : Sebring, 2 humains et 14 IA, 10 tours ; contact roue contre roue cohérent sur les deux écrans ; déconnexion puis reconnexion sans bloquer la course ; refait avec le serveur dédié et avec l'hébergement depuis le launcher.

## Contact sous gigue (révision du 2026-12-21)

- Le prompt 03 a trouvé `ContactsDansLaPorte(LateralInCorner)` hors de ±20 % en UDP. Le prompt 11 a montré que les rollbacks étalés répétés sont exacts (`RollbacksEtalesRepetesTests` : mêmes corrections en un ou plusieurs lots, même état final).
- Mesure de la session principale : le même scénario en **réseau simulé**, avec d'autres graines que celle de `NetworkConditions.Reference` (100 ms, gigue 20 ms, 2 % de pertes) :
  - contact latéral, graines 1 à 8 : ΔV B de 0,47 à 3,02 m/s (référence symétrique 1,456), impulsion A de 3 787 à 6 081 N·s (référence 5 580) ;
  - choc arrière, graines 1 à 6 : ΔV B de 5,55 à 8,95 m/s (référence 6,97 ; +28 % pour la graine 2), interpénétration jusqu'à 303 mm (référence 4,4 mm).
- La porte ±20 % du 3a ne tient donc que pour une graine. Le défaut vient de la sensibilité du contact asymétrique à la gigue ; il existe depuis le plan 138 et ne vient pas de l'UDP. Ce plan ne le corrige pas : le choix de conception (tampon de gigue des fantômes, résolution par le serveur, porte statistique sur N graines) revient à l'utilisateur, au plan 5.
- En UDP, la porte vérifie ce que le transport garantit (conservation, application unique, rien de perdu) et relève les ΔV. Les cas en réseau simulé à graine fixe gardent leur porte ±20 %.

## Pré-mortem propre au plan

| Cause | Contre-mesure |
|---|---|
| Le socket bloque ou alloue dans le pas. | Thread réseau, anneaux SPSC ; relevé d'allocation du banc en boucle locale. |
| LiteNetLib refuse la compilation AOT ou émet des avertissements de découpage. | Prompt 02 : compilation de l'hôte AOT vérifiée ; sinon arrêt avec les avertissements. |
| Le pare-feu Windows bloque l'écoute pendant un test. | Tests sur 127.0.0.1 seulement ; l'écoute sur toutes les interfaces n'existe qu'en jeu et dans le serveur dédié (essai de l'utilisateur). |
| Deux PC n'ont pas le même contenu ou les mêmes conditions. | Empreintes à la poignée de main, refus avec la raison affichée. |
| L'horloge du client distant saute. | `TimeScale` borné à 1 ± 0,005 par `ClockSync`, jamais de saut de pas. |
| Un message falsifié passe. | HMAC sur les messages fiables, `From` écrit par le transport, états liés à la connexion ; cas unitaires de falsification. |
| La vérification des tours bloque le serveur. | Re-simulation dans un thread de fond, résultat en fin de course. |

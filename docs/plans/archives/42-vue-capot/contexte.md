# Chantier « vue capot » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-04)

- **Symptôme** : la vue capot est trop rigide (aucune vibration de la route ni des vibreurs) et le capot est peu crédible. Le cadrage n'est pas la plainte principale, mais il est faux par construction (voir faits).
- **Réussi si** : (1) pour chaque voiture dont une image de référence a été trouvée, la capture « capot » reproduit à ±3 % de la hauteur ou de la largeur d'image la part du capot, la hauteur d'horizon et la largeur du capot ; (2) sur le vibreur d'Imola, crête de tangage du support entre 0,05° et 2°, sans repliement à la cadence d'image ; (3) physique identique au bit sans le bloc `visual.hoodCamera.mount` ; (4) essai en jeu : tour de Sebring en 911 Cup, vue capot, à côté d'une vidéo embarquée.
- **Priorité** : fidélité à la caméra réelle avant la lisibilité, la durée et le coût GPU.
- **Hors périmètre** : effets d'objectif (flou de mouvement réglé en obturateur, exposition, aberration, gouttes sur l'objectif, profondeur de champ), son de micro capot.

## Faits établis (2026-12-04)

- Position actuelle : `VehicleView.CalculateHoodCameraPosition` (~l.297) prend le sommet de toutes les boîtes englobantes moins 10 cm, donc presque la hauteur du toit, à 12 % de l'empattement derrière l'essieu avant. Inclinaison fixe 6° (`CameraRig.HoodTilt`, l.35), FOV fixe 72° (l.194). Aucune vibration.
- L'œil intérieur vient d'un `Marker3D` `DriverEye` de `model.tscn` : même convention retenue pour `HoodCamera`.
- Précédent pour un point du modèle utilisé par la session : `HostOptions.WiperGeometryProvider` (client) appelé dans `GameHost.Start` (~l.115) avant le démarrage de la boucle, puis `PhysicsSession.ConfigureWipers`. Les essuie-glaces avancent à chaque pas (`PhysicsSession.AdvanceWipers`, ~l.428, force spécifique par différence de vitesse) et sont publiés par `VehiclePresentation.Wipers`.
- `CabinVibration` : forces de suspension passe-haut à la cadence physique, file SPSC consommée par l'audio ; passe-haut Porsche 70 Hz. Non réutilisable telle quelle (un seul consommateur, bande trop haute pour l'image).
- Rendu existant : peinture avec vernis (`CarSurface.gdshaderinc`), sonde de carrosserie `Always` (`VehicleView.Cockpit.cs` ~l.277), SSR hors préréglage Bas, SSAO, soleil 4 cascades (0,06/0,2/0,5, distance max 325 m en Haut), plan proche par défaut, saleté hors-piste (`VehicleSurfaceState`, uniformes `dirt_*`). Absents : insectes, gomme.
- Outil de capture `tools/capture-car-render.ps1` : vues `34avant`, `profil`, `34arriere`, `roue`, `poursuite`, `cockpit` ; états `propre`, `sale`, `pluie`, `degats`.

## Options étudiées (vibrations)

| Option | Verdict |
|---|---|
| Bruit aléatoire dosé par vitesse et surface | Écartée : sans lien avec la voiture, contraire à la priorité de fidélité. |
| Demande telle quelle : moteur (ordres du régime), vent, route | Écartée pour le moteur et le vent. Le flat-six excite surtout l'ordre 3 : 75 Hz à 1 500 tr/min, 400 Hz à 8 000. Un écran à 60–144 images/s ne montre pas de mouvement au-delà de 30–72 Hz, sauf en flou (exclu). Le vent n'est pas modélisé : il faudrait l'inventer. |
| **Support physique (retenue)** | Le support de caméra est un oscillateur du 2e ordre excité par la base (Rao, *Mechanical Vibrations*, réponse à une excitation de la base). Sa base suit la caisse rigide au point de fixation, calculée à chaque pas physique ; la réponse est moyennée sur l'intervalle d'image (échantillonnage correct, pas un effet d'objectif). |

Une translation de quelques millimètres ne déplace pas une scène lointaine ; une rotation de 0,1° déplace l'horizon d'environ 1,5 px à 1080 lignes et 72°. Le modèle porte donc surtout le tangage et le roulis du support ; la translation verticale est gardée pour le capot proche.

Valeurs par défaut (18/22/30 Hz, amortissement 0,08, bras 0,12 m) : estimations d'ingénierie pour un support rigide léger, à caler sur la référence au prompt 07. La crête de vibreur d'Imola donne l'ordre de grandeur mesurable.

## Décisions

- 2026-12-04 : vibrations par support physique, route et vibreurs seulement ; ni moteur ni vent (raisons ci-dessus).
- 2026-12-04 : rendu du capot par captures d'abord (prompt 01, `constats-rendu.md`) ; les corrections de rendu s'ajoutent ensuite par `/write-plan 42`, avant la revue. Insectes et gomme prévus d'emblée (absents du code).
- 2026-12-04 : références cherchées sur le web par le prompt 01 (miniatures de vidéos embarquées) ; mesures seules, aucune image versée au dépôt.
- 2026-12-04 : FOV capot réglable et mémorisé par véhicule, comme le FOV intérieur ; défaut tiré du manifeste.
- 2026-12-04 : les trois voitures (`porsche_992_gt3_cup`, `2024_porsche_992_gt3_r`, `mercedes_amg_gt3`) reçoivent le marqueur et le bloc.

## Pré-mortem

- Vibration invisible ou écœurante : scénario de crête au vibreur (bornes 0,05°–2°), paramètres dans le manifeste, calage au prompt 07, essai en jeu.
- Saccades par repliement : sommes cumulées publiées par la session, moyenne exacte entre deux images (scénario dédié).
- Physique modifiée par mégarde : le support ne renvoie rien au solveur ; scénario d'égalité au bit avec et sans support.
- Allocation dans la boucle temps réel : `RealtimeAllocationScenarios` étendu.
- Référence introuvable : calage à l'œil, signalé dans `constats-rendu.md` et au compte rendu final.

# Simulateur son

Conduire, écouter et voir les voitures du jeu qui ont un bloc `audio.pipeEngine`, et régler leurs conduits. C#/.NET 10 WinForms, sans paquet externe.

Double-cliquer sur [`tools/simulateur-son.cmd`](../simulateur-son.cmd) compile puis ouvre le simulateur. En ligne de commande :

```powershell
dotnet run --project tools/engine_sound -c Release                                         # simulateur
dotnet run --project tools/engine_sound -c Release -- --sim-check <png> <wav> [véhicule]   # conduite scriptée, sans audio
```

## Ce qui vient du jeu

- La physique : le solveur du jeu (`Sim/GameCar.cs`), à 1 000 Hz sur une route plate, sèche et propre, pneus au milieu de leur fenêtre de température. Régime, couple, ralenti, embrayage, arbres, passages, coupures et retours de flamme en viennent. Le simulateur n'ajoute que les pédales, le maintien en ligne et la boîte automatique.
- Le son : les voix du moteur audio du jeu (`PipeEngineVoice` et `CarSynth`), montées avec le profil audio que l'hôte construit ; chocs, raclement et pluie ont aussi les synthèses du jeu.
- Le moteur dessiné : cylindres, bancs et ordre d'allumage de `audio.pipeEngine.firing` ; angle du V de `audio.pipeEngine.bankAngleDeg` (90° à défaut), qui ne sert qu'à la vue.

## Conduire

`Z`/`W`/`↑` accélérateur (ou glisser la souris sur la jauge « gaz »), `S`/`↓` frein, `A`/`Q`/`←` et `E`/`→` rapports, `Espace` embrayage, `Entrée` relance un moteur calé, `G` boîte automatique.

`C` habitacle ou extérieur, `B` détonation, `R` enregistrement WAV (dans `artifacts/engine_sound/<véhicule>/captures/`), `N` moteur seul ou avec la voiture et les chocs, `J` compléments au moteur, `Tab` panneau de réglages, `F1` liste des touches.

Manette XInput : gâchettes gaz et frein, `RB`/`LB` rapports, `X` embrayage, `A` relance, `B` détonation (jamais essayée sur une vraie manette).

## Route, pneus et chocs à l'essai

Maintenir `V` : vibreur sous les roues droites ; `X` : glisse ; `F` : roues bloquées ; `U` : carrosserie qui racle. Touches `1` à `7` : mur, glissière, pneus, grillage, plancher, réception de saut, coup de vibreur.

Le panneau choisit le sol sous chaque côté, la glisse, le méplat, les dents du vibreur, les freins, les bosses, l'eau, la pluie et la force des chocs. « Vitesse d'essai » fait entendre ces bruits voiture arrêtée. Rien n'est enregistré.

## Régler les conduits

Les curseurs modifient les réglages de `audio.pipeEngine` ; les voix sont remontées quand le curseur se repose. « Enregistrer dans le jeu » réécrit ce bloc de `content/vehicles/<véhicule>/vehicle.json` en n'y changeant que les réglages modifiés, pris au prochain lancement du jeu ; « Revenir au fichier » les abandonne.

Ralenti, couple, inertie, rapports et embrayage n'ont pas de curseur : ils se règlent dans le bloc `physics` du véhicule. Les compléments (`J`), la place d'écoute (angle et distance à l'extérieur) et le volume (1 : niveau du jeu) ne sont jamais enregistrés.

## La vue

Moteur en volume au ralenti visuel, au milieu d'un compte-tours en arc : glisser la souris le tourne, la molette zoome, un double-clic revient à la vue d'origine. Autour : allumages des 500 dernières ms, ordre et écarts, vilebrequin, état, pédales, spectre et forme d'onde du son joué, droites des rapports. Quand la place manque, les instruments secondaires disparaissent.

En Bureau à distance, la réserve audio est agrandie (au moins 140 ms) et grandit encore à chaque coupure ; la latence et les coupures sont affichées.

## Contrôle sans audio

`--sim-check` conduit la voiture par ses touches, écrit le son dans le WAV demandé, des images de la fenêtre à côté du PNG demandé (habitacle, extérieur, taille minimale avec et sans panneau, liste des touches), et affiche cylindres, régime, vitesse, rapport et niveaux. Sans véhicule : la Porsche 911 GT3 Cup.

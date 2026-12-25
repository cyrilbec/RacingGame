# Simulateur son

Conduire, écouter et voir les voitures du jeu qui ont un bloc `audio.pipeEngine`, et régler leur son. C#/.NET 10 WinForms, sans paquet externe.

Double-cliquer sur [`tools/simulateur-son.cmd`](../simulateur-son.cmd) compile puis ouvre le simulateur. En ligne de commande :

```powershell
dotnet run --project tools/engine_sound -c Release                                         # simulateur
dotnet run --project tools/engine_sound -c Release -- --sim-check <png> <wav> [véhicule]   # conduite scriptée, sans audio
dotnet run --project tools/engine_sound -c Release -- --contacts <dossier> [véhicule]      # trois WAV par essai de contact : dehors, dedans, bord de piste
```

## Ce qui vient du jeu

- La physique : le solveur du jeu (`Sim/GameCar.cs`), à 1 000 Hz sur une route plate, sèche et propre, pneus au milieu de leur fenêtre de température. Régime, couple, ralenti, embrayage, arbres, passages, coupures et retours de flamme en viennent. Le simulateur n'ajoute que les pédales, le maintien en ligne et la boîte automatique.
- Le son : les voix du moteur audio du jeu (`PipeEngineVoice` et `CarSynth`), montées avec le profil audio que l'hôte construit ; chocs, raclement et pluie ont aussi les synthèses du jeu.
- Le moteur dessiné : cylindres, bancs et ordre d'allumage de `audio.pipeEngine.firing` ; angle du V de `audio.pipeEngine.bankAngleDeg` (90° à défaut), qui ne sert qu'à la vue.

## Conduire

`Z`/`W`/`↑` accélérateur (ou glisser la souris sur la jauge « gaz »), `S`/`↓` frein, `A`/`Q`/`←` et `E`/`→` rapports, `Espace` embrayage, `Entrée` relance un moteur calé, `G` boîte automatique.

`C` habitacle, extérieur ou bord de piste (la voiture passe devant l'auditeur, puis revient), `K` casque ou haut-parleurs, `B` détonation, `R` enregistrement WAV (dans `artifacts/engine_sound/<véhicule>/captures/`), `N` moteur seul ou avec la voiture et les chocs, `J` compléments au moteur, `Tab` panneau de réglages, `F1` liste des touches.

Manette XInput : gâchettes gaz et frein, `RB`/`LB` rapports, `X` embrayage, `A` relance, `B` détonation (jamais essayée sur une vraie manette).

## Contacts calculés

Pneus et carrosserie ne sont ni enregistrés ni déclenchés : `ContactVoice` les calcule depuis les efforts que la physique publie à chaque pas ([modèle](../../src/RacingGame.Audio/README.md#contacts-calculés)). Ce sont ceux du jeu ; `H` bascule entre eux et les anciens sons.

La voiture conduite fait entendre ses propres contacts : patinage au départ, blocage au freinage, sol choisi sous chaque côté. Dix essais lancent en plus une seconde voiture dans le solveur du jeu (`Sim/ContactBench.cs`), à la vitesse que règle « Vitesse des essais » : `1` mur de face, `2` mur en biais, `3` glissière, `4` autre voiture dans la portière, `5` saut, `6` roues bloquées, `7` dérive, `8` patinage, `9` vibreur, `0` gravier. Maintenir `V` (vibreur), `X` (dérive), `F` (roues bloquées) ou `U` (glissière) joue l'essai jusqu'au relâchement.

Dehors, chaque roue et chaque côté de la caisse s'entend de sa place, avec le reflet du sol et, pendant un essai, l'écho du mur que la voiture longe.

Les curseurs de la page « Contacts calculés » règlent niveaux et matériaux ; ils ne sont pas enregistrés. `--contacts` écrit chaque essai à mi-vitesse et affiche niveau, crête et temps de calcul ; `CONTACTS_TRACE=1` ajoute un CSV des efforts. Les WAV sont au casque, sauf avec `CONTACTS_SPEAKERS=1`.

## Anciens sons de route, pneus et chocs

Touche `H` pour les entendre. Maintenir `V` : vibreur sous les roues droites ; `X` : glisse ; `F` : roues bloquées ; `U` : carrosserie qui racle. Touches `1` à `7` : mur, glissière, pneus, grillage, plancher, réception de saut, coup de vibreur.

Le panneau choisit le sol sous chaque côté, la glisse, le méplat, les dents du vibreur, les freins, les bosses, l'eau, la pluie et la force des chocs. « Vitesse d'essai » fait entendre ces bruits voiture arrêtée. Rien n'est enregistré.

## Régler le son

Le panneau (`Tab`) range les réglages par source de bruit : échappement, détonations, turbo, sifflement de la boîte, passages, pneus, air et caisse, prise de son, vue extérieure. Chaque fiche dit ce que le réglage représente, ce que l'on entend à chaque bout du curseur et dans quelle situation. Le trait gris marque la valeur du fichier.

**Repérer un son.** Le bouton « Repérer » d'une fiche oppose, en roulant, la valeur réglée à une valeur contraire (0 pour un niveau, le bout le plus éloigné sinon) :

- *avec / sans, en alternance* : les deux sons se succèdent toutes les 0,7 s ;
- *ce son seul* : leur différence, amplifiée jusqu'à 12 fois si elle est faible. Pour un niveau, c'est le bruit lui-même ; pour une longueur ou une saturation, tout ce que le réglage change.

Le spectre montre cette différence en orange, et le panneau sa hauteur principale. `Échap` arrête.

« Enregistrer dans le jeu » réécrit `audio.pipeEngine` et `audio.carSynth` de `content/vehicles/<véhicule>/vehicle.json` en n'y changeant que les réglages modifiés, pris au prochain lancement du jeu ; « Revenir au fichier » les abandonne. Compléments (`J`), route d'essai, chocs, place d'écoute et volume ne sont jamais enregistrés.

Sans curseur : ralenti, couple, inertie, rapports et embrayage, qui se règlent dans le bloc `physics` ; l'ordre d'allumage ; les pignons de `carSynth`, muets quand le moteur à tubes joue les siens. La hauteur du sifflement reste proportionnelle au régime de l'arbre : elle se règle par les dents.

## La vue

Moteur en volume au ralenti visuel, au milieu d'un compte-tours en arc : glisser la souris le tourne, la molette zoome, un double-clic revient à la vue d'origine. Autour : allumages des 500 dernières ms, ordre et écarts, vilebrequin, état, pédales, spectre et forme d'onde du son joué, droites des rapports. Quand la place manque, les instruments secondaires disparaissent.

En Bureau à distance, la réserve audio est agrandie (au moins 140 ms) et grandit encore à chaque coupure ; la latence et les coupures sont affichées.

## Contrôle sans audio

`--sim-check` conduit la voiture par ses touches, écrit le son dans le WAV demandé, des images de la fenêtre à côté du PNG demandé (habitacle, extérieur, taille minimale avec et sans panneau, liste des touches), et affiche cylindres, régime, vitesse, rapport et niveaux. Il dessine aussi chaque page du panneau, repère chaque réglage à pleins gaz et liste les clés sans réglage. Sans véhicule : la Porsche 911 GT3 Cup.

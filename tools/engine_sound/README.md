# Simulateur et atelier son

Conduire, écouter, voir et régler la voiture synthétisée du jeu : moteur, boîte, pneus, air et caisse. C#/.NET 10 WinForms, sans paquet externe.

Double-cliquer sur [`tools/simulateur-son.cmd`](../simulateur-son.cmd) compile puis ouvre le simulateur. En ligne de commande :

```powershell
dotnet run --project tools/engine_sound -c Release                      # simulateur
dotnet run --project tools/engine_sound -c Release -- --sim-check <png> <wav> [véhicule]   # conduite scriptée, sans audio
dotnet run --project tools/engine_sound -c Release -- --export all      # WAV et scripts FMOD, sans interface
dotnet run --project tools/engine_sound -c Release -- --fit <véhicule> <wav>… [--save]   # calage, écrit avec --save
```

## Simulateur

Choisir le véhicule, démarrer avec Entrée, conduire : `Z`/`↑` accélérateur (ou glisser la souris sur la jauge « gaz »), `S`/`↓` frein, `A`/`←` et `E`/`→` rapports, `Espace` embrayage, `L` maintenu : départ arrêté, `C` vue (habitacle, autour de la voiture, passage devant un micro, anneau), `T` tunnel, `B` détonation, `R` enregistrement WAV (dans `artifacts/engine_sound/<véhicule>/captures/`), `G` boîte automatique, `H` embrayage automatique, `K` embrayage simulé ou comme dans le jeu, `P` antipatinage, `M` limiteur doux.

Manette XInput : gâchettes gaz et frein, `RB`/`LB` rapports, `X` embrayage, `Y` départ, `A` démarrage, `B` détonation (jamais essayée sur une vraie manette).

Le groupe « Moteur et voiture » change l'architecture (1 à 16 cylindres, en ligne, en V ou à plat, vilebrequin régulier, à manetons partagés ou croisé), le régime maximal, le ralenti, le couple, l'inertie, la masse et le pont. Rien de cela n'est enregistré, sauf l'architecture, qui fait partie du moteur entendu.

La vue montre le moteur en volume au ralenti visuel, au milieu d'un compte-tours en arc : bancs et angle du V, pistons, bielles, soupapes, allumages dans l'ordre du véhicule, bouffées dans l'échappement, turbo ou compresseur. Le moteur bascule avec le couple de l'arbre et tremble avec le régime et la charge, davantage quand l'allumage est coupé. Glisser la souris tourne le moteur, la molette zoome, un double-clic revient à la vue d'origine. Autour : allumages des 500 dernières ms au vrai régime, ordre et écarts, position du vilebrequin, état, pédales, spectre et forme d'onde du son joué, droites des rapports (régime × vitesse). La ligne « dét. » note les détonations commandées par le simulateur (limiteur, montée de rapport, `B`), pas celles que le synthétiseur tire en décélération. `Tab` masque le panneau de réglages, `F1` liste les touches ; quand la place manque, les instruments secondaires disparaissent.

La mécanique (couple, rapports, masse, limiteur) vient du bloc `physics` du véhicule ; elle reste simplifiée et n'est pas la physique du jeu. Le régime est calculé à chaque échantillon.

### Embrayage simulé

Propre au simulateur, actif au lancement. Le disque glisse tant que l'effort dépasse le couple qu'il peut passer, puis colle ; derrière lui, l'arbre se tord et la transmission a du jeu. Le saut de régime au passage, le rebond, la secousse au lâcher et à la remise des gaz viennent de là, sans effet ajouté.

- Au passage, l'assistance (`H`) ouvre l'embrayage, coupe les gaz ou donne un coup de gaz en rétrogradant, puis le referme gaz remis. Sans elle, `Espace` est la pédale : relâchée d'un coup, elle patine ou cale le moteur.
- L'état affiche « ouvert », « glisse » avec l'écart en tr/min, ou « collé ».
- Le groupe « Embrayage simulé » règle le couple transmissible, l'ouverture, la reprise et le retour de la pédale. Rien n'est enregistré.
- Raideur, amortissement et jeu viennent du groupe « Transmission » ; « mordant de l'embrayage » et « temps libre » n'agissent que sans embrayage simulé.

Le jeu n'a pas ce modèle : `K` revient à son passage de rapport. **Couper l'embrayage simulé avant de régler « Transmission » pour le jeu.**

`--sim-check` écrit, à côté de l'image demandée, la vue pour plusieurs architectures (1400×800 et 760×560), le moteur tourné, la fenêtre à sa taille minimale, et affiche la durée de dessin d'une image.

En Bureau à distance, la réserve audio est agrandie (au moins 140 ms) et grandit encore à chaque coupure ; la latence et les coupures sont affichées.

### Voiture de référence « (site) »

Les fichiers de `presets/` sont joués par `PipeEngine`, transposition du simulateur keir.is/revving avec l'accord de son auteur : même son à l'échantillon près. Rien n'est écrit dans le jeu. Dans cette voiture, `L` arme ou désarme le départ, `C` suit les trois vues du site, `H` et `K` sont sans effet.

- `N` coupe pneus, freins, chocs et pluie : il ne reste que le site.
- `J` ajoute au moteur les effets du groupe « Au-delà du site ». Hors service au lancement ; l'appui répété compare les deux.

### Route, pneus et chocs à l'essai

Pour toutes les voitures, avec les synthèses du jeu. Maintenir `V` : vibreur sous les roues droites ; `X` : glisse ; `F` : roues bloquées ; `U` : carrosserie qui racle. Touches `1` à `7` : mur, glissière, pneus, grillage, plancher, réception de saut, coup de vibreur.

Le panneau choisit le sol sous chaque côté (route, vibreur, herbe, gravier, sable), la glisse, le méplat, les dents du vibreur, les freins, les bosses (panneaux et coups de caisse), l'eau, la pluie et la force des chocs. « Vitesse d'essai » fait entendre ces bruits voiture arrêtée. Rien n'est enregistré, sauf les niveaux « Pneus » et « Caisse » des voitures du jeu.

## Régler le moteur du jeu

Le simulateur compile les sources du jeu (`EngineSynth*.cs`, `EngineCabin.cs`, `CarSoundCore.cs`, `SpatialSource.cs`…, dans `src/RacingGame.Audio/`) : le timbre, l'habitacle, la place des sources et les échos sont ceux du jeu.

- « Vie du moteur » : température, allumages sautés par l'antipatinage, rallumage au passage de rapport, vibration du vilebrequin. « Ralenti irrégulier » (Échappement) : 0 pour un ralenti lisse, plus haut pour un V8 qui glougloute. « Habitacle » : part de l'échappement et part transmise par la caisse.
- « Transmission » : rebond du régime après un passage de rapport, un lever de pied ou une remise brusque des gaz (raideur, amortissement, jeu qui se rattrape d'un choc, mordant de l'embrayage, temps libre) et secousse de la caisse. Le compte-tours montre le régime entendu. Raideur à 0 : passage sans rebond.
- « Boîte », « Pneus », « Air », « Caisse », « Place des sources » : section `audio.carSynth`.
- Situation d'écoute, jamais enregistrée : angle et distance du micro, mur à gauche et à droite, tunnel, température, saturation du micro, pièce et volume. Pour juger un écho, vue autour de la voiture avec un mur à 5 m ; pour la boîte, vue habitacle.

Chaque véhicule a ses réglages. Ceux de la Cup sont calés sur un enregistrement de référence (keir.is/revving, « Porsche 911 GT3 Cup (992) ») : même régime et même charge, puis comparaison des deux voies harmonique par harmonique et par bande de fréquence, de la largeur stéréo, du bruit, des crêtes, de l'irrégularité et du niveau pied levé. Ces réglages n'emploient pas le modèle du site, réservé à la voiture de référence. Les trois autres sont calées de la même façon sur le moteur le plus proche proposé par ce site, qui n'a pas le leur : GT3 R sur la Porsche 911 GT3 (992), Mercedes sur un V8 croisé Mustang 5.0 Coyote, IndyCar sur le V6 turbo hybride F1 2026 (régime rapporté au régime maximal). Leur vue habitacle, leurs détonations et le turbo de l'IndyCar restent réglés sans référence, comme la vie du moteur et toute la section `carSynth`.

« Enregistrer dans le jeu » réécrit les sections `audio.engineSynth` et `audio.carSynth` de `content/vehicles/<véhicule>/vehicle.json`, prise au prochain lancement. Ralenti et régime maximal viennent du bloc physique.

« Charger une référence » joue un WAV réel et superpose son spectre, pour comparer à l'oreille et à l'œil.

## Caler sur des enregistrements

« Caler sur des WAV… » cherche les réglages les plus proches d'un ou plusieurs enregistrements, puis les applique sur demande (« Annuler le calage » revient en arrière). Rien n'est écrit avant « Enregistrer dans le jeu ».

- Un fichier par régime **stable**, 2 à 4 s, moteur seul (ni vent, ni pneus, ni musique) ; 10 s au plus sont lues. Plusieurs régimes, avec et sans charge, contraignent mieux qu'un seul fichier.
- Nommé `ext_on_4000.wav` (vue, charge, régime), rien n'est deviné. `…6000rpm…` donne le seul régime. Sinon le régime est estimé, en extérieur et en charge : **corriger la grille** avant de lancer. L'estimation se trompe parfois de moitié, de double ou de triple ; « aussi possible » signale un doute, son absence ne garantit rien, surtout à vide et dans l'habitacle.
- L'ordre d'allumage et le nombre de cylindres restent ceux du véhicule. Le niveau absolu, le gain, les détonations et la vie du moteur ne sont pas calés ; l'habitacle ne l'est qu'avec un fichier `int`, le niveau à vide qu'avec un fichier `off`.
- L'« écart » mesure le timbre (bandes, ordres moteur, part de bruit), pas le réalisme : juger à l'oreille.
- N'utiliser que des enregistrements dont on a les droits.

## Comparer avec la banque

Le jeu n'ouvre plus de banque. Pour comparer, désactiver l'option « Sons de la voiture synthétisés » (sorties), effective au prochain départ : toute la voiture revient alors à sa banque FMOD, si elle est présente.

## Exporter une bank (facultatif)

« Boucles de la bank » fait entendre les boucles avec les lois de volume et de hauteur du script FMOD. L'export écrit dans `artifacts/engine_sound/<véhicule>/` : boucles, `build_bank.js`, `audio_moteur_seul.json`, `audio_complet.json`. Une bank à boucles perd la variation d'un cycle à l'autre : elle sert surtout à de vrais enregistrements.

Enregistrements, dans `artifacts/engine_sound/<véhicule>/recordings/` (non versionné) :

- `ext_on_4000.wav` : vue (`ext`, `int`), charge (`on`, `off`), régime en tr/min ; régime stable, 2 à 4 s ;
- `ext_pop.wav`, `int_pop.wav` : retour de flamme.

Construction :

1. Installer FMOD Studio **2.04** (fmod.com) : le jeu ne lit pas les banques d'une version plus récente.
2. Créer un projet vide (File > New, Save), puis fermer Studio.
3. « 1. Exporter », puis « 2. Construire la .bank… » avec ce `.fspro`.
4. Copier `bank/*.bank` dans `content/vehicles/<véhicule>/audio/`, remplacer le bloc `audio` de `vehicle.json` par l'un des deux JSON, et y retirer `engineSynth`.

**Non vérifié** : la construction n'a jamais été exécutée (FMOD Studio absent) et le script suit une référence d'API de seconde main. À contrôler au premier essai : automation `pitch` en demi-tons, `addSound` sur la feuille de paramètre, deux banques Master chargées ensemble, portée du spatialiseur.

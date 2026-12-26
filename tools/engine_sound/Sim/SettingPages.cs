using RacingGame.Audio;
using RacingGame.Physics.Contracts;

namespace EngineSound.Sim;

/// <summary>Tous les réglages que l'on entend, rangés par source de bruit.</summary>
public static class SettingPages
{
    /// <summary>
    /// Clés de <c>pipeEngine</c> sans curseur : architecture et physique du véhicule, identité, et ce que le jeu coupe (le vent vient de
    /// <c>carSynth</c>) ; <c>inputTeethDefault</c> se règle par rapport.
    /// </summary>
    private static readonly string[] PipesLeftOut = ["name", "firing", "banks", "bankAngleDeg", "cycleDeg", "idleRpm", "redlineRpm", "peakTorqueNm", "gears", "finalDrive",
        "wind", "openAir", "inputTeethDefault", "realism"];
    /// <summary>Clés de <c>carSynth</c> muettes : le moteur à tubes joue déjà les pignons.</summary>
    private static readonly string[] CarLeftOut = ["gearWhine", "gearStraight", "gearTeeth", "finalWhine", "finalTeeth", "gearRattle"];

    private const string Rolling = "en roulant, rapport engagé", Lift = "au lever de pied à haut régime (ou touche B)", Outside = "en vue extérieure (touche C)", Inside = "dans l'habitacle (touche C)";

    public static SettingPage[] Build(GameVehicle car, SimulatorAudio sim, Action dosed)
    {
        PipeEngineSpec fitted = car.Tuned.Pipes;
        return
        [
            new("Échappement", "Le cœur du son du moteur : les gaz jaillissent des cylindres et résonnent dans les tuyaux. Un tuyau plus long résonne plus grave.", Exhaust()),
            new("Détonations", "Claquements de l'essence qui brûle dans l'échappement au lever de pied. À écouter : montez en régime puis lâchez les gaz, ou touche B.", Pops()),
            new("Turbo et hybride", "Sifflements et souffles de la suralimentation. Sans effet sur une voiture atmosphérique, sauf le moteur électrique.", Boost()),
            new("Sifflement de la boîte", "Le sifflement qui monte avec la vitesse : les dents des pignons qui s'engrènent. Deux notes : celle du pont suit la vitesse, celle de la boîte suit le régime.", Whine(car, fitted)),
            new("Passages de rapport", "Chocs et souffle de la boîte à chaque changement de rapport (A et E, ou G pour la boîte automatique).", Shifts()),
            new("Freins", "Ce que les freins font entendre. Les pneus sont à la page « Contacts calculés ».", Brakes()),
            new("Air et caisse", "Vent sur la carrosserie, roulement des pneus, panneaux et suspension. Sans effet sur le moteur.", Body()),
            new("Prise de son", "Le micro et l'habitacle : ils ne créent aucun bruit, ils colorent tout le son du moteur entendu à bord.", Recording()),
            new("Vue extérieure", "D'où sortent les bruits quand on écoute hors de la voiture (touche C).", Places()),
            new("Compléments", "Effets à l'essai, ajoutés au moteur par la touche J. Jamais enregistrés : le jeu ne les joue pas. Pour juger un effet : « Rien », puis montez son seul curseur.", Extras(car, dosed)),
            new("Contacts calculés", "Pneus et carrosserie calculés depuis les efforts de la physique, comme dans le jeu. Réglages jamais enregistrés.", Contacts(car, sim)),
            new("Route d'essai", "Commandes du simulateur, pour faire entendre pneus, freins et pluie. Jamais enregistrées. Le sol agit sur la physique ; la vitesse d'essai n'y agit pas.", Road(sim.Road)),
            new("Écoute", "Place d'écoute et volume. Jamais enregistrés.", Bench(sim))
        ];
    }

    /// <summary>Clés des deux blocs qui n'ont ni réglage ni raison d'en manquer ; un réglage est reconnu à ce qu'il change.</summary>
    public static string[] Missing(GameVehicle car, SettingPage[] pages)
    {
        HashSet<string> moved = [];
        Setting[] all = [.. pages.SelectMany(p => p.Settings).Where(s => s.Kind == SettingKind.Vehicle)];
        foreach (Setting s in all)
        {
            Tuned before = car.Tuned.Copy(), after = car.Tuned.Copy();
            s.Set(after, s.Opposite(s.Get(after)));
            var (pipes, body) = GameVehicle.Changes(before, after);
            foreach (string key in pipes.Select(p => p.Key)) moved.Add("pipeEngine." + key);
            foreach (string key in body.Select(p => p.Key)) moved.Add("carSynth." + key);
        }
        IEnumerable<string> known = GameVehicle.PipeKeys(car.Tuned.Pipes).Except(PipesLeftOut).Select(k => "pipeEngine." + k)
            .Concat(CarSynthSpec.Fields.Select(f => f.Key).Except(CarLeftOut).Select(k => "carSynth." + k));
        return [.. known.Where(k => !moved.Contains(k))];
    }

    private static Setting Pipe(string name, string what, string low, string high, double min, double max, Func<PipeEngineSpec, double> get, Action<PipeEngineSpec, double> set) =>
        new(name, what, low, high, min, max, t => get(t.Pipes), (t, v) => set(t.Pipes, v));

    /// <summary>Réglage de <c>carSynth</c> : bornes et accès viennent de sa table.</summary>
    private static Setting Car(string key, string name, string what, string low, string high, string when = "")
    {
        CarSynthField f = Array.Find(CarSynthSpec.Fields, f => f.Key == key)!;
        return new Setting(name, what, low, high, f.Min, f.Max, t => f.Get(t.Car), (t, v) => f.Set(t.Car, v)) { When = when };
    }

    private static Setting Command(string name, string what, string low, string high, double min, double max, Func<double> get, Action<double> set) =>
        new(name, what, low, high, min, max, _ => get(), (_, v) => set(v)) { Kind = SettingKind.Bench };

    private static Setting[] Exhaust() =>
    [
        Pipe("Tubes primaires", "Longueur des tubes entre chaque cylindre et le collecteur. Ils donnent la note propre de chaque explosion.", "aigu, nerveux", "grave, rond", .1, 1.6, p => p.HeaderMeters, (p, v) => p.HeaderMeters = v) with { Unit = "m" },
        Pipe("Collecteur", "Longueur du tuyau où les tubes se rejoignent. Il fixe la résonance principale de la ligne.", "aigu, sec", "grave, profond", .1, 3, p => p.CollectorMeters, (p, v) => p.CollectorMeters = v) with { Unit = "m" },
        Pipe("Sortie", "Longueur du tuyau après le silencieux, le dernier à colorer le son.", "aigu, ouvert", "grave, caverneux", .1, 4, p => p.TailMeters, (p, v) => p.TailMeters = v) with { Unit = "m" },
        Pipe("Silencieux", "Étouffe l'échappement : il retire les aigus et baisse le niveau.", "ligne libre, criard", "sourd, feutré", 0, 1, p => p.Muffler, (p, v) => p.Muffler = v) with { Without = 1 },
        Pipe("Chambre du silencieux", "Longueur de la chambre où les gaz rebondissent. Elle place une bosse dans le son.", "bosse aiguë", "bosse grave", .05, 1.5, p => p.ChamberMeters, (p, v) => p.ChamberMeters = v) with { Unit = "m" },
        Pipe("Résonance de la chambre", "Force de cette bosse.", "son net", "son creux, qui résonne", 0, 1.2, p => p.ChamberGain, (p, v) => p.ChamberGain = v),
        Pipe("Raideur de la bouffée", "Vitesse à laquelle le gaz jaillit quand la soupape s'ouvre, en charge.", "explosions douces", "explosions sèches, rageuses", 0, 3, p => p.BlowdownSharp, (p, v) => p.BlowdownSharp = v) with { When = "à pleins gaz" },
        Pipe("Écart entre les deux bancs", "Fait dominer les cylindres d'un côté du moteur. Au milieu, les deux côtés sont égaux.", "banc 2 devant", "banc 1 devant", -1, 1, p => p.BankBalance, (p, v) => p.BankBalance = v) with { Without = 0 },
        Pipe("Admission", "Longueur du conduit d'air du moteur : la note du souffle aspiré, côté moteur.", "souffle aigu", "souffle grave", .05, 1, p => p.IntakeMeters, (p, v) => p.IntakeMeters = v) with { Unit = "m", When = "surtout avec le micro près du moteur (Prise de son)" },
        Pipe("Came haute", "Régime où le moteur passe sur des cames plus agressives : le timbre change d'un coup au-dessus. 0 : pas de seconde came.", "aucune", "bascule tardive", 0, 9000, p => p.HighCamRpm, (p, v) => p.HighCamRpm = v) with { Unit = "tr/min", Decimals = 0, Without = 0, When = "au-dessus de ce régime, gaz ouverts" },
        Pipe("Clapet d'échappement", "Un clapet fermé fait passer les gaz par le silencieux : le son devient sourd.", "", "", 0, 2, p => (int)p.Valve, (p, v) => p.Valve = (PipeValve)(int)v) with { Choices = ["toujours ouvert", "toujours fermé", "selon le régime"] },
        Pipe("Ouverture du clapet", "Régime où le clapet s'ouvre et libère le son.", "s'ouvre tôt", "s'ouvre tard", 1000, 9000, p => p.ValveRpm, (p, v) => p.ValveRpm = v) with { Unit = "tr/min", Decimals = 0, When = "clapet « selon le régime »" },
        Pipe("Clapet ouvert à froid", "Durée pendant laquelle le clapet reste ouvert après le démarrage : départ bruyant, puis plus calme.", "aucune", "longtemps bruyant", 0, 30, p => p.ValveColdSeconds, (p, v) => p.ValveColdSeconds = v) with { Unit = "s", Decimals = 1, When = "clapet « selon le régime », juste après le démarrage" }
    ];

    private static Setting[] Pops() =>
    [
        Pipe("Quantité", "Combien de détonations partent quand on lâche les gaz.", "aucune", "en rafale", 0, 1, p => p.Pops, (p, v) => p.Pops = v) with { When = Lift },
        Pipe("Fréquence", "Multiplie les chances de détonation, sans changer leur force.", "rares", "crépitement serré", 0, 4, p => p.PopRate, (p, v) => p.PopRate = v) with { When = Lift },
        Pipe("Coups de canon", "Ajoute de grosses détonations, plus espacées.", "crépitements seuls", "grosses explosions", 0, 1, p => p.PopBang, (p, v) => p.PopBang = v) with { When = Lift },
        Pipe("Force", "Volume des détonations par rapport au moteur.", "discrètes", "violentes", 0, 3, p => p.PopThump, (p, v) => p.PopThump = v) with { When = Lift },
        Pipe("Hauteur", "Hauteur de chaque claquement.", "grave, « boum »", "aigu, « clac »", .3, 3, p => p.PopPitch, (p, v) => p.PopPitch = v) with { When = Lift },
        Pipe("Sécheresse", "Raideur de l'attaque de chaque claquement.", "mou", "coup de fouet", 0, 3, p => p.PopCrack, (p, v) => p.PopCrack = v) with { When = Lift },
        Pipe("Souffle", "Bruit d'air qui accompagne chaque claquement.", "propre", "sifflant, crachotant", 0, 3, p => p.PopBright, (p, v) => p.PopBright = v) with { When = Lift },
        Pipe("Note", "Penche les détonations vers le grave ou l'aigu, sans changer leur durée.", "plus sombres", "plus brillantes", -1, 1, p => p.PopTone, (p, v) => p.PopTone = v) with { Without = 0, When = Lift },
        Pipe("Coup sourd", "Coup ressenti dans la caisse avec chaque détonation.", "aucun", "coup dans le dos", 0, 2, p => p.PopWhump, (p, v) => p.PopWhump = v) with { When = Lift },
        Pipe("Claquements par détonation", "Une détonation est faite de plusieurs claquements collés.", "un seul", "une salve", 1, 6, p => p.PopSub, (p, v) => p.PopSub = v) with { Decimals = 0, When = Lift },
        Pipe("Étalement", "Temps sur lequel ces claquements se répartissent.", "groupés, un seul coup", "étalés, crépitement", 1, 60, p => p.PopSpreadMs, (p, v) => p.PopSpreadMs = v) with { Unit = "ms", Decimals = 0, When = Lift }
    ];

    private static Setting[] Boost()
    {
        const string Loaded = "voiture suralimentée, gaz ouverts", Closing = "voiture à turbo, au lever de pied", Surge = "décharge « pompage », au lever de pied";
        return
        [
            Pipe("Suralimentation", "Un turbo lisse aussi l'échappement, qui devient plus sourd. Le compresseur siffle avec le régime.", "", "", 0, 2, p => (int)p.Induction, (p, v) => p.Induction = (PipeInduction)(int)v) with { Choices = ["atmosphérique", "turbo", "compresseur"] },
            Pipe("Pression de référence", "Pression à laquelle les bruits du turbo sont à leur maximum. La vraie pression vient de la physique.", "bruits vite au maximum", "turbo plus discret", .1, 3, p => p.Boost, (p, v) => p.Boost = v) with { Unit = "bar", When = Loaded },
            Pipe("Sifflement", "Niveau du sifflement de la turbine ou du compresseur.", "aucun", "perçant", 0, 2, p => p.Whine, (p, v) => p.Whine = v) with { When = Loaded },
            Pipe("Hauteur du sifflement", "Multiplie sa fréquence.", "plus grave", "plus aigu", .3, 2, p => p.WhinePitch, (p, v) => p.WhinePitch = v) with { When = Loaded },
            Pipe("Décharge", "Ce que fait l'air comprimé quand on lâche les gaz : rien, un « pschitt », ou un battement « tu-tu-tu ».", "", "", 0, 2, p => (int)p.BlowOff, (p, v) => p.BlowOff = (PipeBlowOff)(int)v) with { Choices = ["aucune", "franche", "pompage"], When = Closing },
            Pipe("Niveau de la décharge", "Volume de ce bruit.", "muet", "très présent", 0, 2, p => p.BlowOffLevel, (p, v) => p.BlowOffLevel = v) with { When = Closing },
            Pipe("Pompage : vitesse", "Nombre de battements par seconde.", "lents", "rapides", 4, 40, p => p.FlutterHz, (p, v) => p.FlutterHz = v) with { Unit = "Hz", Decimals = 0, When = Surge },
            Pipe("Pompage : hauteur", "Hauteur de chaque battement.", "grave", "aigu", 200, 2000, p => p.FlutterPitchHz, (p, v) => p.FlutterPitchHz = v) with { Unit = "Hz", Decimals = 0, When = Surge },
            Pipe("Pompage : coup sourd", "Hauteur du coup grave qui accompagne chaque battement.", "très grave", "plus haut", 40, 400, p => p.FlutterPitchEndHz, (p, v) => p.FlutterPitchEndHz = v) with { Unit = "Hz", Decimals = 0, When = Surge },
            Pipe("Pompage : souffle", "Part d'air dans les battements.", "net", "soufflé", 0, 2, p => p.FlutterHiss, (p, v) => p.FlutterHiss = v) with { When = Surge },
            Pipe("Moteur électrique", "Sifflement de la machine hybride : sa hauteur suit le régime, son niveau suit le couple calculé.", "aucun", "bien audible", 0, 1, p => p.ElectricWhine, (p, v) => p.ElectricWhine = v) with { When = "quand l'hybride pousse ou récupère" }
        ];
    }

    private static Setting[] Whine(GameVehicle car, PipeEngineSpec fitted)
    {
        // Vitesse de la voiture pour un tour par seconde de l'arbre de sortie.
        double kmh = 2 * Math.PI * car.Specs.WheelRadiusMeters * 3.6 / fitted.FinalDrive;
        // À 0 exactement, le jeu ferait chanter la boîte de carSynth à la place.
        List<Setting> list =
        [
            Pipe("Niveau général", "Volume de tout le sifflement de la boîte. À 0 il disparaît, le moteur ne change pas.", "aucun sifflement", "couvre le moteur", 0, 3, p => p.GearWhine, (p, v) => p.GearWhine = Math.Max(.001, v)),
            Pipe("Note du pont", "Volume de la note qui suit la vitesse de la voiture, la même sur tous les rapports.", "absente", "dominante", 0, 3, p => p.GearWhineFinal, (p, v) => p.GearWhineFinal = v),
            Pipe("Hauteur du pont", "Dents du pignon du pont. Fréquence = tours de l'arbre × dents : elle monte toujours avec la vitesse, ce réglage dit jusqu'où.", "sifflement grave", "sifflement aigu", 4, 60, p => p.FinalTeeth, (p, v) => p.FinalTeeth = v) with { Unit = "dents", Decimals = 0 },
            Pipe("Seconde note du pont", "Une note un peu plus haute (× 1,12) qui frotte contre la première.", "note simple", "dissonant, mécanique", 0, 2, p => p.GearWhineSecond, (p, v) => p.GearWhineSecond = v),
            Pipe("Note de la boîte", "Volume de la note qui suit le régime : elle retombe à chaque passage de rapport.", "absente", "dominante", 0, 3, p => p.GearWhineInput, (p, v) => p.GearWhineInput = v),
            Pipe("Souffle des dents", "Frottement du métal autour de la note du pont.", "note propre", "râpeux, soufflé", 0, 5, p => p.GearWhineBreath, (p, v) => p.GearWhineBreath = v),
            new("Vitesse du plein sifflement", "Vitesse où le sifflement atteint son niveau normal.", "siffle dès le départ", "seulement à grande vitesse", 30, 400, t => t.Pipes.GearWhineFullRps * kmh, (t, v) => t.Pipes.GearWhineFullRps = Math.Clamp(Math.Round(v / kmh, 2), 5, 300)) { Unit = "km/h", Decimals = 0 },
            Pipe("Montée avec la vitesse", "Façon dont le volume grandit jusqu'à cette vitesse. 0 : même volume à toute vitesse.", "volume constant", "monte d'un coup", 0, 6, p => p.GearWhineRise, (p, v) => p.GearWhineRise = v) with { When = "en roulant, sous cette vitesse" },
            Pipe("Plafond à haute vitesse", "Volume que le sifflement ne dépasse pas au-delà de cette vitesse.", "reste discret", "grandit toujours", .1, 5, p => p.GearWhineCeiling, (p, v) => p.GearWhineCeiling = v) with { When = "en roulant, au-dessus de cette vitesse" },
            new("Sifflement sans couple", "Volume gardé quand les dents ne forcent pas, en part du volume à pleins gaz.", "disparaît sans gaz", "aussi fort sans gaz", 0, 100, t => t.Pipes.GearWhineFree / .39 * 100, (t, v) => t.Pipes.GearWhineFree = Math.Round(v * .0039, 4)) { Unit = "%", Decimals = 0, When = "en roulant, gaz lâchés" },
            Pipe("Sifflement au frein moteur", "Volume quand la voiture entraîne le moteur, par rapport à l'accélération.", "se tait au lâcher", "plus fort au lâcher", 0, 2, p => p.GearWhineOverrun, (p, v) => p.GearWhineOverrun = v) with { When = "en roulant, gaz lâchés" },
            Pipe("Harmoniques", "Notes plus aiguës empilées sur celle du pont, surtout à basse vitesse.", "note pure, flûtée", "riche, métallique", 0, 3, p => p.GearWhineHarmonics, (p, v) => p.GearWhineHarmonics = v),
            Pipe("Tremblement", "Irrégularité des pignons : le volume et la hauteur ondulent.", "note fixe, électronique", "vibrant, usé", 0, 2, p => p.GearWhineWobble, (p, v) => p.GearWhineWobble = v),
            Pipe("Résonances du carter", "Le carter amplifie le sifflement quand il passe vers 800 et 1 650 Hz.", "régulier, sec", "enfle par endroits", 0, 3, p => p.GearWhineCase, (p, v) => p.GearWhineCase = v),
            Pipe("Part entendue dehors", "Volume du sifflement hors de la voiture.", "muet dehors", "siffle au passage", 0, 2, p => p.GearWhineOutside, (p, v) => p.GearWhineOutside = v) with { When = Outside }
        ];
        for (int i = 0; i < list.Count; i++) if (list[i].When.Length == 0) list[i] = list[i] with { When = Rolling };
        for (int gear = 0; gear < fitted.Gears.Length; gear++)
        {
            int g = gear;
            list.Add(Pipe($"Hauteur de la boîte, rapport {g + 1}", g == 0 ? "Dents du pignon d'entrée de chaque rapport : la hauteur de la note qui suit le régime." : "", "grave", "aigu", 4, 60,
                p => g < p.InputTeeth.Length ? p.InputTeeth[g] : p.InputTeethDefault, (p, v) =>
                {
                    if (p.InputTeeth.Length == 0) p.InputTeeth = [.. Enumerable.Repeat(p.InputTeethDefault, p.Gears.Length)];
                    p.InputTeeth[g] = v;
                }) with { Unit = "dents", Decimals = 0, When = $"rapport {g + 1} engagé" });
        }
        return [.. list];
    }

    private static Setting[] Shifts() =>
    [
        Car("shiftLevel", "Claquement des crabots", "Choc métallique des pignons qui s'enclenchent.", "muet", "« clac » franc", "au passage d'un rapport"),
        Car("shiftAir", "Souffle du passage", "Jet d'air du vérin qui déplace la boîte.", "aucun", "« pschitt » net", "au passage d'un rapport"),
        Car("shiftJolt", "Secousse de la transmission", "Coup sourd ajouté quand le couple tombe puis revient. À zéro par défaut : le régime rebondit déjà avec l'arbre.", "aucun", "coup lourd", "au passage d'un rapport, aux coups de gaz")
    ];

    private static Setting[] Brakes() =>
    [
        Car("brakes", "Freins", "Frottement des plaquettes sur les disques.", "muet", "grinçant", "au freinage")
    ];

    private static Setting[] Body() =>
    [
        // À 0 exactement, le jeu jouerait le vent du moteur à tubes à la place.
        Car("wind", "Vent", "Souffle de l'air sur la carrosserie, qui grandit vite avec la vitesse.", "aucun", "tempête", "à haute vitesse") with { Set = (t, v) => t.Car.Wind = Math.Max(.001, v) },
        Car("windHz", "Hauteur du vent", "Couleur de ce souffle ; il devient aussi plus aigu avec la vitesse.", "grondement", "chuintement aigu", "à haute vitesse") with { Unit = "Hz", Decimals = 0 },
        Car("whistle", "Sifflement de l'air", "Filet d'air qui siffle dans les joints, plus aigu et plus fort avec la vitesse. À ne pas confondre avec la boîte.", "aucun", "sifflant", "à haute vitesse, surtout voiture en travers (dans le jeu)"),
        Car("openCockpit", "Habitacle ouvert", "Laisse entrer le vent et les pneus sans filtre.", "fermé, étouffé", "ouvert, plein vent", Inside),
        Car("tireRoll", "Roulement des pneus", "Souffle grave des pneus qui roulent. 1 : le niveau calculé par la physique.", "muet", "deux fois plus fort", "en roulant"),
        Car("rattle", "Vibrations de la caisse", "Cliquetis des panneaux quand la suspension travaille.", "caisse neuve", "tout vibre", "sur les bosses (Route d'essai)"),
        Car("thump", "Coups de suspension", "Choc sourd sur une bosse franche.", "aucun", "lourd", "sur les bosses (Route d'essai)"),
        Car("gain", "Niveau général hors moteur", "Volume de tout ce qui n'est pas le moteur ni le sifflement de la boîte : pneus, vent, caisse, passages.", "moteur seul", "couvre le moteur")
    ];

    private static Setting[] Recording() =>
    [
        Pipe("Place du micro", "Rapproche le micro des sorties d'échappement ou du moteur.", "près de l'échappement", "près du moteur", 0, 1, p => p.Mic, (p, v) => p.Mic = v),
        Pipe("Grondement", "Graves du moteur qui passent par la caisse.", "maigre, sans basses", "ventre, basses lourdes", 0, 5, p => p.Body, (p, v) => p.Body = v),
        Pipe("Résonances de l'habitacle", "La cabine fermée renforce le grave et le médium et retient les aigus.", "à l'air libre", "enfermé, étouffé", 0, 1, p => p.Cabin, (p, v) => p.Cabin = v),
        Pipe("Pièce", "Réverbération de l'habitacle.", "sec", "large, réverbéré", 0, 1.5, p => p.Room, (p, v) => p.Room = v),
        Pipe("Saturation du micro", "Écrête les crêtes, comme une caméra embarquée poussée trop fort.", "propre", "écrasé, caméra embarquée", 0, .9, p => p.Clip, (p, v) => p.Clip = v),
        Pipe("Poussée du micro", "Pousse le son dans la saturation. Le volume est recalé ensuite : c'est la densité qui change.", "doux, dynamique", "dense, agressif", .1, 5, p => p.Master, (p, v) => p.Master = v)
    ];

    private static Setting[] Places() =>
    [
        Car("exhaustX", "Échappement, avant-arrière", "Place de la sortie le long de la voiture.", "à l'arrière", "à l'avant", Outside) with { Unit = "m" },
        Car("exhaustZ", "Échappement, hauteur", "Hauteur de la sortie au-dessus du sol.", "au ras du sol", "haut", Outside) with { Unit = "m" },
        Car("intakeX", "Moteur, avant-arrière", "Place du compartiment moteur, d'où viennent admission et sifflements.", "à l'arrière", "à l'avant", Outside) with { Unit = "m" },
        Car("intakeZ", "Moteur, hauteur", "Hauteur du compartiment moteur.", "au ras du sol", "haut", Outside) with { Unit = "m" },
        Car("gearboxX", "Boîte et caisse, avant-arrière", "Place des bruits hors moteur : pneus, boîte, caisse.", "à l'arrière", "à l'avant", Outside) with { Unit = "m" },
        Car("directivity", "Effet de l'angle d'écoute", "Rend l'échappement plus sourd quand on est devant la voiture.", "pareil partout", "sourd devant", Outside + ", devant la voiture"),
        Car("echo", "Échos des murs", "Renvoi de l'échappement par les murs et les ponts.", "aucun", "très réverbérant", "dans le jeu : le simulateur n'a pas de mur")
    ];

    private static Setting[] Extras(GameVehicle car, Action dosed)
    {
        const string InPhysics = " Calculé par la physique : le couple change aussi.";
        void Dose(double others, double defects)
        {
            PipeRealism r = car.Tuned.Extra;
            r.Shock = r.Heat = r.Uneven = r.Mechanics = r.Jet = r.Trim = r.Width = others;
            r.Buzz = r.Microphone = defects;
            EngineIrregularitySpecs d = car.Tuned.Defects;
            d.Burn = d.Drift = d.Transients = (float)defects;
            dosed();
        }
        static Setting Defect(string name, string what, string high, Func<EngineIrregularitySpecs, float> get, Action<EngineIrregularitySpecs, float> set, string when = "") =>
            new(name, what + InPhysics, "sans", high, 0, 3, t => get(t.Defects), (t, v) => set(t.Defects, (float)v)) { Kind = SettingKind.Defect, When = when };
        static Setting Extra(string name, string what, string high, Func<PipeRealism, double> get, Action<PipeRealism, double> set, string when = "") =>
            new(name, what, "sans", high, 0, 2, t => get(t.Extra), (t, v) => set(t.Extra, v)) { Kind = SettingKind.Extra, When = when };
        return
        [
            Command("Dosage", "Règle tous les curseurs de la page d'un coup, et met les compléments en service. J : les couper et les remettre.", "", "", 0, 1, () => 0, _ => { }) with
            {
                Actions = [("Rien", () => Dose(0, 0)), ("Imperfections seules", () => Dose(0, 1)), ("Tout", () => Dose(1, 1))]
            },
            Defect("Explosions inégales", "Chaque combustion est plus ou moins rapide : l'une sèche, la suivante molle.", "irrégulier", d => d.Burn, (d, v) => d.Burn = v),
            Defect("Écarts qui durent", "Un cylindre faiblit une demi-seconde, puis revient.", "moteur qui vit, boiteux", d => d.Drift, (d, v) => d.Drift = v),
            Defect("Transitions sales", "Quelques explosions partent mal à la remise des gaz et après une coupure.", "hésite, bafouille", d => d.Transients, (d, v) => d.Transients = v, "à la remise des gaz, au rupteur et aux passages de rapport"),
            Extra("Échappement qui grésille", "Brides et tôles qui vibrent par moments, sur les plus fortes bouffées.", "métallique, grésille", r => r.Buzz, (r, v) => r.Buzz = v, "à pleins gaz"),
            Extra("Micro qui se tasse", "La prise de son plie sur les coups forts puis revient, comme une caméra embarquée.", "écrasé, qui pompe", r => r.Microphone, (r, v) => r.Microphone = v, Inside),
            Extra("Ondes raidies", "Les fortes bouffées se déforment dans les tuyaux.", "rauque", r => r.Shock, (r, v) => r.Shock = v, "à pleins gaz"),
            Extra("Gaz chauds", "Les gaz plus chauds en charge font monter la note des tuyaux.", "note qui monte", r => r.Heat, (r, v) => r.Heat = v, "à pleins gaz"),
            Extra("Cylindres inégaux", "De petits écarts entre cylindres ajoutent un grondement irrégulier.", "bourru, vivant", r => r.Uneven, (r, v) => r.Uneven = v),
            Extra("Mécanique", "Soupapes, injecteurs et chaîne.", "cliquetis serré", r => r.Mechanics, (r, v) => r.Mechanics = v),
            Extra("Souffle à la sortie", "Turbulence des gaz qui sortent, au rythme des explosions.", "soufflé, déchiré", r => r.Jet, (r, v) => r.Jet = v, "à pleins gaz"),
            Extra("Garnitures qui vibrent", "Habillages de l'habitacle secoués par les graves.", "bourdonne, grésille", r => r.Trim, (r, v) => r.Trim = v, Inside),
            Extra("Largeur", "Retard entre les oreilles : les deux sorties s'écartent.", "large, au casque", r => r.Width, (r, v) => r.Width = v, Inside)
        ];
    }

    /// <summary>Niveaux et matériaux des sons de contact : 1 est le niveau que le calcul donne.</summary>
    private static Setting[] Contacts(GameVehicle car, SimulatorAudio sim)
    {
        ContactSoundSpec c = car.Contacts;
        ContactPlayer p = sim.Contacts;
        static Setting Level(string name, string what, Func<double> get, Action<double> set) => Command(name, what, "muet", "3 fois plus fort", 0, 3, get, set);
        return
        [
            Command("Lancer un essai", "Une seconde voiture, lancée par le solveur du jeu. Aussi aux touches 1 à 9 et 0.", "", "", 0, 1, () => 0, _ => { }) with { Actions = [.. ContactBench.Names.Select((x, i) => ($"{(i + 1) % 10} {x}", (Action)(() => sim.Try(i))))] },
            Command("Vitesse des essais", "Vitesse d'arrivée, donc violence du choc ou de la glisse.", "lente", "très rapide", 0, 1, () => p.Strength, v => p.Strength = v),
            Command("Volume des contacts", "Tous les sons de contact ensemble.", "muets", "forts", 0, 2, () => p.Volume, v => p.Volume = v),
            Level("Crissement", "Gomme qui accroche et glisse. Sa hauteur vient de sa raideur et de son épaisseur.", () => c.Squeal, v => c.Squeal = v),
            Command("Épaisseur de gomme", "Une gomme mince crisse plus aigu.", "aigu", "grave", 2, 10, () => c.TreadMm, v => c.TreadMm = v) with { Unit = "mm", Decimals = 1 },
            Command("Pertes de la gomme", "Une gomme molle amortit : le crissement devient un râle.", "crie", "souffle", .04, .5, () => c.TreadLoss, v => c.TreadLoss = v),
            Level("Frottement des pneus", "Souffle râpeux de la gomme qui glisse.", () => c.Scrub, v => c.Scrub = v),
            Level("Vibreurs et bosses", "Coups de la charge sur le pneu et la jante.", () => c.Bumps, v => c.Bumps = v),
            Command("Vibration de l'habitacle", car.CabinVibration is null ? "Cette voiture n'en a pas dans le jeu (audio.cabinVibration absent)." : "Coups des roues transmis par la suspension : l'essentiel d'un vibreur dans le jeu.", "muette", "3 fois plus forte", 0, 3, () => p.Shake, v => p.Shake = v),
            Level("Sol meuble", "Herbe, gravier, sable.", () => c.Loose, v => c.Loose = v),
            Level("Écrasement", "Choc, tôle qui plie, composite qui éclate, pièces qui cliquettent.", () => c.Crush, v => c.Crush = v),
            Command("Finesse des ruptures", "Longueur écrasée entre deux ruptures.", "crépite", "claque, coup par coup", 1, 20, () => c.RuptureMm, v => c.RuptureMm = v) with { Unit = "mm", Decimals = 1 },
            Level("Raclement", "Carrosserie qui frotte.", () => c.Scrape, v => c.Scrape = v),
            Level("Débris", "Morceaux qui retombent et rebondissent.", () => c.Debris, v => c.Debris = v)
        ];
    }

    private static Setting[] Road(RoadEffects road)
    {
        string[] grounds = ["route", "vibreur", "herbe", "gravier", "sable"];
        return
        [
            Command("Sous les roues gauches", "Sol sous ce côté de la voiture.", "", "", 0, 4, () => (int)road.Left, v => road.Left = (Ground)(int)v) with { Choices = grounds },
            Command("Sous les roues droites", "Sol sous ce côté de la voiture.", "", "", 0, 4, () => (int)road.Right, v => road.Right = (Ground)(int)v) with { Choices = grounds },
            Command("Vitesse d'essai", "Fait entendre vent et pluie voiture arrêtée. 0 : vitesse de la voiture. Sans effet sur le moteur, la boîte ni les pneus.", "celle de la voiture", "300 km/h", 0, 300, () => road.TestKmh, v => road.TestKmh = v) with { Unit = "km/h", Decimals = 0 },
            Command("Pas des dents du vibreur", "Distance entre deux dents.", "vibration aiguë", "coups espacés", .1, 1, () => road.KerbPitch, v => road.KerbPitch = v) with { Unit = "m" },
            Command("Hauteur des dents", "Relief du vibreur.", "léger", "violent", 2, 25, () => road.KerbHeightMm, v => road.KerbHeightMm = v) with { Unit = "mm", Decimals = 0 },
            Command("Frottement des freins", "Force du freinage entendue.", "aucun", "fort", 0, 1, () => road.BrakeRub, v => road.BrakeRub = v),
            Command("Bosses de la route", "Secoue la suspension et la caisse.", "lisse", "défoncée", 0, 1, () => road.Bumps, v => road.Bumps = v),
            Command("Route mouillée", "Eau sous les pneus.", "sèche", "détrempée", 0, 1, () => road.Wet, v => road.Wet = v),
            Command("Pluie", "Gouttes sur la voiture.", "aucune", "averse", 0, 1, () => road.Rain, v => road.Rain = v)
        ];
    }

    private static Setting[] Bench(SimulatorAudio sim)
    {
        RoadEffects road = sim.Road;
        Listening l = sim.Listening;
        return
        [
            Command("Volume de la pluie", "Niveau de la pluie.", "muette", "forte", 0, 2, () => road.Volume, v => road.Volume = v),
            Command("Tour de la voiture", "Place d'écoute à l'extérieur : 0° derrière, 180° devant.", "", "", -180, 180, () => l.Angle, v => l.Angle = v) with { Unit = "°", Decimals = 0, When = Outside },
            Command("Distance", "Éloignement de la voiture.", "tout près", "au loin", 3, 80, () => l.Radius, v => l.Radius = v) with { Unit = "m", Decimals = 0, When = Outside },
            Command("Écart au bord de la piste", "Distance entre l'auditeur et la trajectoire, voiture qui passe (touche C).", "contre le rail", "en tribune", 3, 60, () => l.PostMeters, v => l.PostMeters = v) with { Unit = "m", Decimals = 0 },
            Command("Volume", "Volume d'écoute du simulateur. 1 : le niveau du jeu.", "muet", "niveau du jeu", 0, 1, () => sim.Volume, v => sim.Volume = v)
        ];
    }
}

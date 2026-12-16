using System.IO.Compression;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Contrôles du noyau d'enregistrement et de rejeu (<c>RacingGame.Session.Replay</c>) et des deux options
/// <c>--ai-lap … --record</c> / <c>--replay-info</c>. Un replay ne contient que des commandes : le rejeu re-simule.
/// </summary>
internal static class ReplayScenarios
{
    public const float AiPace = .85f;

    // ---- Aller-retour d'écriture et de lecture ----

    public static void RoundTrip()
    {
        // Garde-fou : un champ ajouté à DriverInputs ou CockpitSelection doit être ajouté au codec avant de passer ici.
        Require(typeof(DriverInputs).GetFields(BindingFlags.Public | BindingFlags.Instance).Length == 20 &&
                typeof(CockpitSelection).GetFields(BindingFlags.Public | BindingFlags.Instance).Length == 5,
            "DriverInputs ou CockpitSelection a changé de champs : étendre ReplayCommand (codec) et ce contrôle");

        Random random = new(12345);
        DriverInputs[] commands = new DriverInputs[6000];
        for (int i = 0; i < commands.Length; i++)
            commands[i] = i > 0 && random.Next(3) == 0 ? commands[i - 1] : RandomCommand(random);
        // Valeurs limites : bits exacts attendus (NaN avec charge utile, -0, dénormalisé, infini, extrêmes entiers).
        commands[10] = commands[10] with
        {
            SteeringWheelAngleRad = BitConverter.UInt32BitsToSingle(0x7FC12345), Throttle = -0f, Brake = float.Epsilon,
            Handbrake = float.NegativeInfinity, Clutch = float.MaxValue, RequestedGear = int.MinValue,
            Cockpit = new CockpitSelection { AbsLevel = int.MaxValue, TcLevel = 0, BrakeBiasOffsetPercent = -0f, ThrottleLevel = int.MinValue, EngineMap = 0 }
        };
        commands[11] = default;
        commands[12] = commands[12] with { Cockpit = new CockpitSelection { AbsLevel = 0 } };
        commands[13] = commands[12] with { Cockpit = default };

        ReplayHeader header = new()
        {
            VehicleId = "essai_véhicule", StageId = "essai_circuit", PhysicsHz = 400, Origin = ReplayOrigin.VirtualDriver, LiveryId = "5_pato_o_ward_arrow",
            VehicleConfigSha256 = ReplayHash.Sha256Hex("véhicule"), StageConfigSha256 = ReplayHash.Sha256Hex("circuit"),
            DriverParameters = new Dictionary<string, string> { ["pace"] = "0.85", ["pilote"] = "IA é✓" },
            Integrity = new ReplayIntegrity(70.125, 4, new Vector3(1.5f, -2.25f, .125f), Quaternion.Normalize(new Quaternion(.1f, .2f, .3f, .9f)))
        };
        VehicleSpawn spawn = new(new Vector3(12.5f, -3.25f, .75f), Quaternion.Normalize(new Quaternion(.01f, .02f, .7f, .7f)), 2);
        ReplayFile original = new(header, spawn, commands);
        ReplayFile read = ReadBack(original, out byte[] bytes);

        Require(read.StepCount == commands.Length, $"{read.StepCount} pas relus au lieu de {commands.Length}");
        for (int i = 0; i < commands.Length; i++)
            Require(FieldsEqual(commands[i], read.Commands[i]), $"la commande du pas {i + 1} a changé à l'aller-retour");
        Require(Enumerable.Range(0, commands.Length).All(i => ReplayCommand.AreIdentical(commands[i], read.Commands[i])) &&
                !ReplayCommand.AreIdentical(commands[12], commands[13]),
            "AreIdentical doit distinguer un champ du cockpit à zéro d'un champ absent");
        ReplayHeader h = read.Header;
        Require(h.FormatVersion == 6 && h.PhysicsModelSignature == "legacy" && h.LiveryId == header.LiveryId && h.VehicleId == header.VehicleId && h.StageId == header.StageId &&
                h.VehicleConfigSha256 == header.VehicleConfigSha256 && h.StageConfigSha256 == header.StageConfigSha256 &&
                h.SolverVersion == header.SolverVersion && h.PhysicsHz == 400 && h.Origin == ReplayOrigin.VirtualDriver,
            "l'en-tête a changé à l'aller-retour");
        Require(h.DriverParameters.Count == 2 && h.DriverParameters["pace"] == "0.85" && h.DriverParameters["pilote"] == "IA é✓",
            "les paramètres du pilote ont changé à l'aller-retour");
        Require(h.Integrity == header.Integrity, "le résultat d'intégrité a changé à l'aller-retour");
        Require(read.Spawn == spawn, "l'état initial a changé à l'aller-retour");
        // Le même replay s'écrit toujours avec les mêmes octets (paramètres triés, aucun horodatage).
        using (MemoryStream again = new())
        {
            original.Write(again);
            Require(again.ToArray().AsSpan().SequenceEqual(bytes), "l'écriture n'est pas reproductible octet pour octet");
        }
        Console.WriteLine($"  Replay aller-retour : {commands.Length} commandes identiques au bit près, {bytes.Length} octets");

        ReplayFile empty = ReadBack(new ReplayFile(header with { Integrity = null }, spawn, []), out _);
        Require(empty.StepCount == 0 && empty.Header.Integrity is null, "un replay vide sans intégrité doit rester tel quel");
    }

    public static void SizeBound()
    {
        const int steps = 160_000;
        DriverInputs[] smooth = new DriverInputs[steps], noisy = new DriverInputs[steps];
        Random random = new(7);
        CockpitSelection cockpit = new() { AbsLevel = 3, TcLevel = 2, BrakeBiasOffsetPercent = 1.5f, ThrottleLevel = 1, EngineMap = 0 };
        for (int i = 0; i < steps; i++)
        {
            double t = i / 400d;
            // Un pilote qui change à chaque pas : sinusoïdes lentes en float32.
            smooth[i] = new DriverInputs
            {
                SteeringWheelAngleRad = (float)(3 * Math.Sin(t * .7) + .05 * Math.Sin(t * 9.1)),
                Throttle = (float)Math.Clamp(.5 + .6 * Math.Sin(t * .3), 0, 1), Brake = (float)Math.Clamp(-.7 * Math.Sin(t * .3), 0, 1),
                Clutch = (float)Math.Clamp(.5 + .5 * Math.Sin(t * 5), 0, 1), RequestedGear = 1 + (i / 4000) % 6,
                ManualClutch = true, Cockpit = cockpit
            };
            // Pire cas : valeurs flottantes quelconques à chaque pas.
            noisy[i] = new DriverInputs
            {
                SteeringWheelAngleRad = random.NextSingle() * 6 - 3, Throttle = random.NextSingle(), Brake = random.NextSingle(),
                Handbrake = random.NextSingle(), Clutch = random.NextSingle(), RequestedGear = random.Next(-1, 8),
                AntiLagEnabled = random.Next(2) == 0, Cockpit = cockpit
            };
        }
        ReplayHeader header = new() { VehicleId = "v", StageId = "s", PhysicsHz = 400 };
        long smoothBytes = SizeOf(new ReplayFile(header, default, smooth)), noisyBytes = SizeOf(new ReplayFile(header, default, noisy));
        const long limit = 4_000_000;
        Require(smoothBytes < limit && noisyBytes < limit,
            $"un flux de {steps} pas variables doit rester sous {limit} octets (lisse {smoothBytes}, aléatoire {noisyBytes})");
        Console.WriteLine($"  Replay de {steps} pas qui varient à chaque pas : {smoothBytes / 1e6:F2} Mo avec des signaux lisses ({smoothBytes / (double)steps:F1} o/pas), {noisyBytes / 1e6:F2} Mo avec des flottants aléatoires (pire cas, {noisyBytes / (double)steps:F1} o/pas)");
    }

    // ---- Transparence du décorateur ----

    public static void RecorderIsTransparent(string vehicleId, VehicleSpecs specs)
    {
        StageSetup oval = SyntheticStage.Oval();
        VehicleSpawn spawn = oval.GetSpawn(in specs, out _);
        DriverInputs[] script = ScriptedLap(3000);
        List<PublishedStep> plain = RunSteps(oval, specs, new ScriptedDriver(script), spawn, script.Length);
        ReplayRecorder recorder = new(new ScriptedDriver(script), script.Length);
        List<PublishedStep> recorded = RunSteps(oval, specs, recorder, spawn, script.Length);
        Require(plain.Count == recorded.Count, "même nombre de publications attendu avec et sans enregistreur");
        for (int i = 0; i < plain.Count; i++)
            Require(SameStep(plain[i], recorded[i]), $"l'enregistreur a modifié la publication du pas {i}");
        ReplayFile file = recorder.ToFile(new ReplayHeader { VehicleId = vehicleId, StageId = "oval", PhysicsHz = 400 }, spawn);
        Require(file.StepCount == script.Length && Enumerable.Range(0, script.Length).All(i => FieldsEqual(script[i], file.Commands[i])),
            "l'enregistreur doit mémoriser exactement les commandes servies");

        // Relais des propriétés de la source enveloppée, et reset = nouvel enregistrement.
        Probe probe = new() { Assist = true, Excess = .75f };
        ReplayRecorder wrapped = new(probe);
        Require(wrapped.UsesTarmacAssist && wrapped.SteeringLockExcessRadians == .75f, "UsesTarmacAssist et SteeringLockExcessRadians doivent être relayés");
        DriverObservation observation = new(1f, 1000f, 1f);
        wrapped.GetCommand(new DriverStep(1, .0025f), observation);
        wrapped.GetCommand(new DriverStep(2, .0025f), observation);
        wrapped.Reset();
        Require(probe.Resets == 1 && wrapped.Count == 0, "Reset doit être relayé et démarrer un nouvel enregistrement");
        wrapped.GetCommand(new DriverStep(1, .0025f), observation);
        Require(wrapped.Count == 1, "le second enregistrement ne doit contenir que ses propres pas");
        bool refused = false;
        try { wrapped.GetCommand(new DriverStep(5, .0025f), observation); } catch (InvalidOperationException) { refused = true; }
        Require(refused, "un pas qui saute des commandes doit être refusé plutôt que de produire un replay faux");

        // La source de replay : commandes du pas 1 à N, puis frein léger, reset au pas 1.
        ReplaySource source = new(file);
        Require(!source.IsFinished && FieldsEqual(source.GetCommand(new DriverStep(1, .0025f), observation), script[0]),
            "la source doit servir la première commande au pas 1");
        source.GetCommand(new DriverStep(script.Length, .0025f), observation);
        Require(source.IsFinished, "la source doit signaler la fin après la dernière commande");
        DriverInputs after = source.GetCommand(new DriverStep(script.Length + 1, .0025f), observation);
        Require(after.Brake == ReplaySource.NeutralBrake && after.Throttle == 0 && after.SteeringWheelAngleRad == 0,
            "après la dernière commande, la source doit rendre un frein léger sans gaz ni braquage");
        source.Reset();
        Require(!source.IsFinished && FieldsEqual(source.GetCommand(new DriverStep(1, .0025f), observation), script[0]),
            "Reset doit repartir du pas 1");
        Console.WriteLine($"  Enregistreur transparent : {plain.Count} publications identiques avec et sans enregistreur");
    }

    // ---- Aller-retour déterministe d'un tour ----

    public static void DeterministicLap(string vehicleId, VehicleSpecs specs)
    {
        StageSetup oval = SyntheticStage.Oval();
        LapRecording lap = RecordLap(oval, "ovale_synthetique", vehicleId, specs, "", "", AiPace);
        Require(lap.Finished && lap.File.Header.Integrity is { CheckpointsPassed: 4 },
            $"l'IA doit boucler l'ovale pour enregistrer le tour (fini {lap.Finished})");

        ReplayFile read = ReadBack(lap.File, out byte[] bytes);
        Require(read.StepCount == lap.File.StepCount &&
                Enumerable.Range(0, read.StepCount).All(i => FieldsEqual(lap.File.Commands[i], read.Commands[i])),
            "les commandes du tour doivent survivre à l'écriture et à la lecture");

        // Rejeu dans une session neuve, à partir du seul fichier relu : aucun état de la première session n'est réutilisé.
        VehicleSimulator simulator = new(new SimulationSetup(specs, oval.Terrain, oval.Terrain));
        ReplaySource source = new(read);
        PhysicsSession session = new(simulator, source, oval.Course, oval.Terrain, new SimulationRate(read.Header.PhysicsHz));
        session.Reset(read.Spawn);
        int different = 0, firstDifferent = -1;
        float worstPosition = 0, worstSpeed = 0;
        PublishedStep last = default;
        for (int i = 0; i < read.StepCount; i++)
        {
            last = session.Advance();
            VehicleState expected = lap.States[i], actual = last.Vehicle.State;
            if (expected != actual || lap.Stages[i] != last.Stage)
            {
                different++;
                if (firstDifferent < 0) firstDifferent = i + 1;
                worstPosition = MathF.Max(worstPosition, (expected.PositionMeters - actual.PositionMeters).Length());
                worstSpeed = MathF.Max(worstSpeed, (expected.LinearVelocityMps - actual.LinearVelocityMps).Length());
            }
        }
        ReplayIntegrity replayed = ReplayIntegrity.FromStep(in last);
        Require(source.IsFinished && last.Stage.IsFinished, "le rejeu doit s'achever à la ligne d'arrivée, à la dernière commande");
        Require(different == 0,
            $"le rejeu diverge au pas {firstDifferent} ({different} pas sur {read.StepCount} ; écart maximal {worstPosition:E2} m et {worstSpeed:E2} m/s)");
        Require(replayed == read.Header.Integrity, "pose finale, chrono ou portes du rejeu différents du résultat enregistré (égalité exacte attendue)");
        Console.WriteLine($"  Replay d'un tour d'ovale : {read.StepCount} pas ({read.DurationSeconds:F1} s), {bytes.Length} octets ({bytes.Length / (double)read.StepCount:F2} o/pas), rejeu identique au bit près sur chaque pas (chrono {replayed.ElapsedSeconds:F3} s, {replayed.CheckpointsPassed} portes)");
    }

    // ---- Fichiers invalides ----

    public static void InvalidFiles()
    {
        DriverInputs[] commands = [.. Enumerable.Repeat(new DriverInputs { Throttle = .5f, RequestedGear = 2 }, 10)];
        ReplayHeader header = new() { VehicleId = "v", StageId = "s", PhysicsHz = 400, Integrity = new ReplayIntegrity(1, 1, Vector3.One, Quaternion.Identity) };
        ReplayFile valid = new(header, new VehicleSpawn(new Vector3(1, 2, 3), Quaternion.Identity), commands);
        byte[] bytes = ToBytes(valid);
        ReadBack(valid, out _);

        // Tronqué à chaque longueur possible.
        for (int length = 0; length < bytes.Length; length++)
            ExpectInvalid(bytes[..length], $"fichier tronqué à {length} octets sur {bytes.Length}");
        // Signature, version, compression.
        byte[] wrongMagic = (byte[])bytes.Clone();
        wrongMagic[0] = (byte)'X';
        ExpectInvalid(wrongMagic, "signature fausse", "RGRP");
        foreach (ushort version in new ushort[] { 0, 7, 999, ushort.MaxValue })
        {
            byte[] wrongVersion = (byte[])bytes.Clone();
            BitConverter.TryWriteBytes(wrongVersion.AsSpan(4), version);
            ExpectInvalid(wrongVersion, $"version {version}", "version");
        }
        // Le format 1 n'est plus lu : refus explicite, qui demande de régénérer le replay.
        byte[] oldVersion = (byte[])bytes.Clone();
        BitConverter.TryWriteBytes(oldVersion.AsSpan(4), (ushort)1);
        ExpectInvalid(oldVersion, "ancien format version 1", "version 1");
        ExpectInvalid(oldVersion, "ancien format version 1 (consigne)", "Régénérez");
        BitConverter.TryWriteBytes(oldVersion.AsSpan(4), (ushort)2);
        ExpectInvalid(oldVersion, "ancien format version 2 (consigne)", "Régénérez");
        byte[] wrongCompression = (byte[])bytes.Clone();
        wrongCompression[6] = 9;
        ExpectInvalid(wrongCompression, "compression inconnue", "compression");
        // Octets en trop, altération de chaque octet des données.
        ExpectInvalid([.. bytes, 0], "octet en trop", "octets en trop");
        int harmless = 0;
        for (int i = 16; i < bytes.Length; i++)
        {
            byte[] damaged = (byte[])bytes.Clone();
            damaged[i] ^= 0x5A;
            // Un bit inutilisé du flux Brotli peut être sans effet : le fichier est alors lu à l'identique, ce qui est correct
            // (la somme de contrôle porte sur le contenu). Tout autre résultat doit être un refus.
            ReplayFile? accepted = null;
            try { accepted = Read(damaged); } catch (InvalidDataException) { }
            catch (Exception ex) { throw new InvalidOperationException($"octet {i} altéré : {ex.GetType().Name} au lieu de InvalidDataException"); }
            if (accepted is not null)
            {
                Require(ToBytes(accepted).AsSpan().SequenceEqual(bytes), $"octet {i} altéré : fichier accepté mais différent de l'original");
                harmless++;
            }
        }
        // Tailles annoncées incohérentes.
        byte[] hugePayload = (byte[])bytes.Clone();
        BitConverter.TryWriteBytes(hugePayload.AsSpan(8), uint.MaxValue);
        ExpectInvalid(hugePayload, "taille de contenu énorme", "incohérente");
        byte[] shortPayload = (byte[])bytes.Clone();
        BitConverter.TryWriteBytes(shortPayload.AsSpan(8), 5u);
        ExpectInvalid(shortPayload, "taille de contenu trop courte");

        // Comptes incohérents : la charge utile est modifiée puis ré-emballée avec une somme de contrôle valide, pour atteindre
        // les contrôles de structure (pas annoncés = 10, plages = 1 : motif repérable à la fin de l'en-tête des commandes).
        byte[] payload = Unwrap(bytes);
        byte[] pattern = [.. BitConverter.GetBytes(10), .. BitConverter.GetBytes(1)];
        int at = payload.AsSpan().IndexOf(pattern);
        Require(at > 0, "motif des comptes introuvable dans la charge utile");
        Require(Read(Wrap(payload)).StepCount == 10, "la charge utile ré-emballée sans modification doit rester lisible");
        void Patch(string what, int steps, int runs, string? expected = null)
        {
            byte[] patched = (byte[])payload.Clone();
            BitConverter.TryWriteBytes(patched.AsSpan(at), steps);
            BitConverter.TryWriteBytes(patched.AsSpan(at + 4), runs);
            ExpectInvalid(Wrap(patched), what, expected);
        }
        Patch("plus de pas que de plages ne le couvrent", 11, 1, "plages");
        Patch("moins de pas que de plages ne le couvrent", 9, 1, "plages");
        Patch("plus de plages que de pas", 10, 11, "plages");
        Patch("pas sans plage", 10, 0, "plages");
        Patch("nombre de pas négatif", -1, 1, "hors bornes");
        Patch("nombre de pas excessif", ReplayFile.MaxSteps + 1, 1, "hors bornes");
        Patch("deux plages annoncées pour une seule présente", 10, 2);
        byte[] zeroLength = (byte[])payload.Clone();
        zeroLength[at + 8] = 0; // longueur de la première plage
        ExpectInvalid(Wrap(zeroLength), "plage de longueur nulle", "longueur nulle");
        byte[] extra = [.. payload, 1, 2, 3];
        ExpectInvalid(Wrap(extra), "octets en trop dans la charge utile", "en trop");
        ExpectInvalid(Wrap(payload[..^3]), "charge utile amputée de trois octets");
        // Drapeaux inconnus : les bits 18 à 23 (3e plan, après les longueurs sur 1 octet et les deux premiers plans) sont réservés.
        byte[] badFlags = (byte[])payload.Clone();
        badFlags[at + 8 + 1 + 2] = 0xF0;
        ExpectInvalid(Wrap(badFlags), "drapeaux inconnus", "drapeaux");

        // Écriture refusée avant d'atteindre le disque.
        foreach ((string what, Func<ReplayHeader> make) in new (string, Func<ReplayHeader>)[]
        {
            ("fréquence nulle", () => header with { PhysicsHz = 0 }),
            ("empreinte mal formée", () => header with { VehicleConfigSha256 = "xyz" }),
            ("identifiant de véhicule vide", () => header with { VehicleId = "" }),
        })
        {
            bool refused = false;
            try { _ = new ReplayFile(make(), default, commands); } catch (ArgumentException) { refused = true; }
            Require(refused, $"un en-tête invalide doit être refusé à la construction ({what})");
        }
        Console.WriteLine($"  Replay invalides : {bytes.Length} troncatures, signature, versions, compression, {bytes.Length - 16} altérations d'octet (dont {harmless} sans effet sur le contenu), tailles et comptes incohérents : tout est refusé par InvalidDataException, sauf les altérations sans effet");

        static void ExpectInvalid(byte[] data, string what, string? expected = null)
        {
            try { Read(data); }
            catch (InvalidDataException ex)
            {
                Require(ex.Message.Length > 10 && !ex.Message.Contains("Exception"), $"{what} : message peu clair « {ex.Message} »");
                if (expected is not null)
                    Require(ex.Message.Contains(expected, StringComparison.OrdinalIgnoreCase),
                        $"{what} : le message devrait mentionner « {expected} » (reçu : « {ex.Message} »)");
                return;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"{what} : {ex.GetType().Name} au lieu de InvalidDataException ({ex.Message})");
            }
            throw new InvalidOperationException($"{what} : le fichier invalide a été accepté");
        }
    }

    // ---- Compatibilité ----

    public static void Compatibility()
    {
        string vehicleSha = ReplayHash.Sha256Hex("vehicule"), stageSha = ReplayHash.Sha256Hex("circuit");
        ReplayHeader header = new()
        {
            VehicleId = "porsche", StageId = "sebring", PhysicsHz = 400, VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha
        };
        ReplayEnvironment same = ReplayEnvironment.Current("porsche", "sebring", vehicleSha, stageSha, 400);
        ReplayVerdict exact = ReplayCompatibility.Check(header, same);
        Require(exact.Kind == ReplayVerdictKind.Exact && exact.CanReplay && exact.Message.Length == 0, "même état : verdict Exact attendu");

        ReplayVerdict vehicle = ReplayCompatibility.Check(header, same with { VehicleId = "mercedes" });
        ReplayVerdict stage = ReplayCompatibility.Check(header, same with { StageId = "oval" });
        ReplayVerdict rate = ReplayCompatibility.Check(header, same with { PhysicsHz = 1000 });
        Require(vehicle.Kind == ReplayVerdictKind.Refus && !vehicle.CanReplay && vehicle.Message.Contains("porsche") && vehicle.Message.Contains("mercedes"),
            $"un autre véhicule doit être refusé en le nommant ({vehicle.Message})");
        Require(stage.Kind == ReplayVerdictKind.Refus && stage.Message.Contains("sebring") && stage.Message.Contains("oval"),
            $"un autre circuit doit être refusé en le nommant ({stage.Message})");
        Require(rate.Kind == ReplayVerdictKind.Refus && rate.Message.Contains("1000"), $"une autre fréquence doit être refusée ({rate.Message})");
        ReplayVerdict both = ReplayCompatibility.Check(header, same with { VehicleId = "x", StageId = "y", VehicleConfigSha256 = "" });
        Require(both.Kind == ReplayVerdictKind.Refus && both.Message.Contains('x') && both.Message.Contains('y'),
            "un refus doit l'emporter sur un avertissement et citer toutes ses causes");

        ReplayVerdict vehicleChanged = ReplayCompatibility.Check(header, same with { VehicleConfigSha256 = ReplayHash.Sha256Hex("autre") });
        ReplayVerdict stageChanged = ReplayCompatibility.Check(header, same with { StageConfigSha256 = ReplayHash.Sha256Hex("autre") });
        ReplayVerdict solver = ReplayCompatibility.Check(header, same with { SolverVersion = "99.0.0.0" });
        ReplayVerdict unknown = ReplayCompatibility.Check(header with { VehicleConfigSha256 = "" }, same);
        Require(solver.Kind == ReplayVerdictKind.Refus && !solver.CanReplay && solver.Message.Contains("99.0.0.0") && solver.Message.Contains("révision"),
            $"une autre révision du solveur doit être refusée en la nommant ({solver.Kind} : {solver.Message})");
        foreach ((string what, ReplayVerdict verdict, string expected) in new[]
        {
            ("empreinte du véhicule", vehicleChanged, "véhicule"), ("empreinte du circuit", stageChanged, "circuit"),
            ("empreinte absente", unknown, "non vérifiable")
        })
            Require(verdict.Kind == ReplayVerdictKind.Avertissement && verdict.CanReplay && verdict.Message.Contains(expected),
                $"{what} : avertissement attendu mentionnant « {expected} » ({verdict.Kind} : {verdict.Message})");
        Require(ReplayHash.Sha256Hex("") == "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855" &&
                ReplayHash.Sha256Hex(new MemoryStream("abc"u8.ToArray())) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            "empreintes SHA-256 de référence incorrectes");
        Console.WriteLine($"  Compatibilité : Exact, 4 refus (véhicule, circuit, fréquence, solveur), 3 avertissements (empreintes véhicule et circuit, empreinte absente) ; exemple : {solver.Message}");
    }

    // ---- Options de ligne de commande ----

    /// <summary>Fait piloter un tour par l'IA, l'enregistre et écrit le replay ; rend le code de sortie du programme.</summary>
    public static int RecordAiLap(string vehicleId, VehicleSpecs specs, string vehicleJson, string stageId, StageSetup stage,
        string stageJson, string path)
    {
        LapRecording lap = RecordLap(stage, stageId, vehicleId, specs, ReplayHash.OfFile(vehicleJson), ReplayHash.OfFile(stageJson), AiPace);
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        lap.File.Save(path);
        ReplayIntegrity result = lap.File.Header.Integrity!.Value;
        Console.WriteLine($"Replay écrit : {path} ({new FileInfo(path).Length} octets, {lap.File.StepCount} pas, {lap.File.DurationSeconds:F1} s simulées)");
        Console.WriteLine($"Tour de l'IA : {(lap.Finished ? "terminé" : "NON terminé")} en {result.ElapsedSeconds:F3} s, {result.CheckpointsPassed} porte(s) franchie(s)");
        return lap.Finished ? 0 : 1;
    }

    /// <summary>
    /// Cherche le chrono optimal du pilote (<see cref="OptimalLapSearch"/>) et enregistre le tour retenu. Le replay contient
    /// les tours d'échauffement puis le tour lancé : le chrono de la session, lui, s'arrête à la première arrivée, donc
    /// <c>Integrity.ElapsedSeconds</c> porte le temps du tour lancé mesuré par la recherche, pas celui de la session.
    /// </summary>
    public static int RecordOptimalLap(string vehicleId, VehicleSpecs specs, string vehicleJson, string stageId, StageSetup stage,
        string stageJson, string path)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        OptimalLapResult result = OptimalLapSearch.Run(stage, in specs, capability);
        Console.WriteLine($"Chrono optimal : {result.LapSeconds:F3} s contre {result.RegularSeconds:F3} s au tour régulier " +
            $"({result.Iterations} itérations, {result.Evaluations} tours simulés en {result.ElapsedSeconds:F0} s, arrêt « {result.StopReason} »)");
        if (!result.Valid)
        {
            Console.Error.WriteLine("Aucun tour valide : le replay n'est pas écrit.");
            return 1;
        }

        ReplayRecorder? recorder = null;
        LapRun run = result.Replay(stage, in specs, driver => recorder = new ReplayRecorder(driver, 60_000));
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        ReplayHeader header = new()
        {
            VehicleId = vehicleId, StageId = stageId, VehicleConfigSha256 = ReplayHash.OfFile(vehicleJson),
            StageConfigSha256 = ReplayHash.OfFile(stageJson), PhysicsHz = PhysicsSession.ReferenceFrequencyHz,
            Origin = ReplayOrigin.VirtualDriver,
            DriverParameters = new Dictionary<string, string>
            {
                ["driver"] = nameof(AiDriver), ["mode"] = "optimal",
                ["pace"] = result.Pace.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                ["warmupLaps"] = result.WarmupLaps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["lapSeconds"] = run.Seconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                ["regularSeconds"] = result.RegularSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            }
        };
        // Le résultat d'intégrité vient d'une re-simulation du fichier : elle donne la pose finale réelle.
        ReplayFile draft = recorder!.ToFile(header, in spawn);
        PublishedStep last = RunSteps(stage, specs, new ReplaySource(draft), spawn, draft.StepCount)[^1];
        ReplayFile file = recorder.ToFile(header with
        {
            Integrity = new ReplayIntegrity(run.Seconds, stage.Course.CheckpointStations.Length,
                last.Vehicle.State.PositionMeters, last.Vehicle.State.Orientation)
        }, in spawn);
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        file.Save(path);
        Console.WriteLine($"Replay écrit : {path} ({new FileInfo(path).Length} octets, {file.StepCount} pas, {file.DurationSeconds:F1} s simulées, " +
            $"dont {result.WarmupLaps} tour(s) d'échauffement)");
        Console.WriteLine($"Tour lancé : {run.Seconds:F3} s, {stage.Course.CheckpointStations.Length} porte(s), limites {(run.LimitsRespected ? "respectées" : "NON respectées")}");
        return run.Valid ? 0 : 1;
    }

    public static int Info(string path)
    {
        ReplayFile file;
        try { file = ReplayFile.Load(path); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Replay illisible « {path} » : {ex.Message}");
            return 2;
        }
        ReplayHeader h = file.Header;
        Console.WriteLine($"Replay {path} ({new FileInfo(path).Length} octets)");
        Console.WriteLine($"  format {h.FormatVersion}, origine {h.Origin}, solveur {h.SolverVersion}");
        Console.WriteLine($"  véhicule {h.VehicleId} (empreinte {Fingerprint(h.VehicleConfigSha256)})");
        Console.WriteLine($"  circuit {h.StageId} (empreinte {Fingerprint(h.StageConfigSha256)})");
        Console.WriteLine($"  durée {file.DurationSeconds:F3} s : {file.StepCount} pas à {h.PhysicsHz} Hz");
        foreach ((string key, string value) in h.DriverParameters.OrderBy(p => p.Key, StringComparer.Ordinal))
            Console.WriteLine($"  paramètre du pilote {key} = {value}");
        VehicleSpawn s = file.Spawn;
        Console.WriteLine($"  départ : position ({s.PositionMeters.X:F2}, {s.PositionMeters.Y:F2}, {s.PositionMeters.Z:F2}) m, rapport {s.InitialGear}");
        if (h.Integrity is { } r)
            Console.WriteLine($"  résultat enregistré : {r.ElapsedSeconds:F3} s, {r.CheckpointsPassed} porte(s), arrivée ({r.FinalPosition.X:F2}, {r.FinalPosition.Y:F2}, {r.FinalPosition.Z:F2}) m");
        else
            Console.WriteLine("  résultat enregistré : aucun");
        return 0;

        static string Fingerprint(string sha) => sha.Length == 0 ? "non fournie" : sha[..12] + "…";
    }

    // ---- Outils ----

    internal sealed class LapRecording(ReplayFile file, bool finished, List<VehicleState> states, List<StageStatus> stages)
    {
        public ReplayFile File { get; } = file;
        public bool Finished { get; } = finished;
        public List<VehicleState> States { get; } = states;
        public List<StageStatus> Stages { get; } = stages;
    }

    /// <summary>Un tour piloté par l'IA enregistré par un <see cref="ReplayRecorder"/>, avec l'état publié à chaque pas.</summary>
    internal static LapRecording RecordLap(StageSetup stage, string stageId, string vehicleId, VehicleSpecs specs,
        string vehicleSha, string stageSha, float pace, float maxSeconds = 600f, RubberGrid? initialRubber = null)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        ReplayRecorder recorder = new(new AiDriver(in specs, line, capability, pace), 30_000);
        TrackRubberState? rubber = initialRubber is null ? null : new(stage.Course.Road, initialRubber,
            new RubberSettings { DepositPerJoule = 1e-9f, MarblesPerJoule = 1e-9f });
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Rubber: rubber));
        PhysicsSession session = new(simulator, recorder, stage.Course, stage.Terrain);
        if (rubber is not null) session.ConfigureTrackRubber(rubber);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);
        List<VehicleState> states = [];
        List<StageStatus> stages = [];
        PublishedStep step = default;
        int limit = (int)(maxSeconds * session.Rate.FrequencyHz);
        while (states.Count < limit && !step.Stage.IsFinished)
        {
            step = session.Advance();
            states.Add(step.Vehicle.State);
            stages.Add(step.Stage);
        }
        ReplayHeader header = new()
        {
            VehicleId = vehicleId, StageId = stageId, VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha,
            PhysicsHz = session.Rate.FrequencyHz, Origin = ReplayOrigin.VirtualDriver,
            DriverParameters = new Dictionary<string, string>
            {
                ["driver"] = nameof(AiDriver), ["pace"] = pace.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
            },
            Integrity = ReplayIntegrity.FromStep(in step)
        };
        return new LapRecording(recorder.ToFile(header, spawn, session.AttemptRubber, initialRubber is null ? 0f : 1f), step.Stage.IsFinished, states, stages);
    }

    private static List<PublishedStep> RunSteps(StageSetup stage, VehicleSpecs specs, IDriverCommandSource source, VehicleSpawn spawn, int steps)
    {
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, source, stage.Course, stage.Terrain);
        session.Reset(in spawn);
        List<PublishedStep> published = new(steps);
        for (int i = 0; i < steps; i++) published.Add(session.Advance());
        return published;
    }

    private static bool SameStep(in PublishedStep a, in PublishedStep b) =>
        a.Attempt == b.Attempt && a.Tick == b.Tick && a.SimulationTimeSeconds == b.SimulationTimeSeconds &&
        a.Vehicle.State == b.Vehicle.State && a.Stage == b.Stage && a.Throttle01 == b.Throttle01 &&
        BitConverter.SingleToInt32Bits(a.SteeringWheelAngleRad) == BitConverter.SingleToInt32Bits(b.SteeringWheelAngleRad) &&
        Equals(a.Vehicle.ForceFeedback, b.Vehicle.ForceFeedback) &&
        a.Vehicle.Presentation.WheelSpeedsRadPerSec == b.Vehicle.Presentation.WheelSpeedsRadPerSec &&
        a.Vehicle.Presentation.TireTemperatureC == b.Vehicle.Presentation.TireTemperatureC;

    /// <summary>Accélération puis virage et freinage, avec un champ qui change presque à chaque pas.</summary>
    private static DriverInputs[] ScriptedLap(int steps)
    {
        DriverInputs[] script = new DriverInputs[steps];
        for (int i = 0; i < steps; i++)
        {
            double t = i / 400d;
            script[i] = new DriverInputs
            {
                Throttle = i < 2000 ? Math.Min(1f, i / 600f) : 0f, Brake = i >= 2200 ? .6f : 0f,
                SteeringWheelAngleRad = (float)(.4 * Math.Sin(t * 1.3)), RequestedGear = 1 + i / 700, ManualClutch = true,
                Cockpit = new CockpitSelection { AbsLevel = i < 1500 ? null : 2 }
            };
        }
        return script;
    }

    private static DriverInputs RandomCommand(Random r) => new()
    {
        SteeringWheelAngleRad = r.NextSingle() * 20 - 10, Throttle = r.NextSingle(), Brake = r.NextSingle(),
        Handbrake = r.NextSingle(), Clutch = r.NextSingle(),
        AntiLagEnabled = r.Next(2) == 0, RestartEngine = r.Next(2) == 0, PitLimiter = r.Next(2) == 0,
        ActiveAeroRequested = r.Next(2) == 0, DigitalClutch = r.Next(2) == 0, ManualClutch = r.Next(2) == 0, ManualGate = r.Next(2) == 0,
        RequestedGear = r.Next(-1, 9),
        Wipers = (RacingGame.Physics.Presentation.WiperMode)r.Next(4), WiperSweep = r.Next(2) == 0,
        RainLight = r.Next(2) == 0,
        PushToPass = r.Next(2) == 0, HybridDeploy = r.Next(2) == 0, HybridRegen = r.NextSingle(),
        Cockpit = new CockpitSelection
        {
            AbsLevel = r.Next(2) == 0 ? r.Next(0, 12) : null, TcLevel = r.Next(2) == 0 ? r.Next(0, 12) : null,
            BrakeBiasOffsetPercent = r.Next(2) == 0 ? r.NextSingle() * 10 - 5 : null,
            ThrottleLevel = r.Next(2) == 0 ? r.Next(0, 5) : null, EngineMap = r.Next(2) == 0 ? r.Next(0, 8) : null
        }
    };

    /// <summary>Comparaison champ par champ, indépendante du codec, sur les bits exacts des flottants.</summary>
    private static bool FieldsEqual(in DriverInputs a, in DriverInputs b)
    {
        static bool F(float x, float y) => BitConverter.SingleToInt32Bits(x) == BitConverter.SingleToInt32Bits(y);
        static bool N(float? x, float? y) => x.HasValue == y.HasValue && (!x.HasValue || F(x.Value, y!.Value));
        return F(a.SteeringWheelAngleRad, b.SteeringWheelAngleRad) && F(a.Throttle, b.Throttle) && F(a.Brake, b.Brake) &&
               F(a.Handbrake, b.Handbrake) && F(a.Clutch, b.Clutch) && a.AntiLagEnabled == b.AntiLagEnabled &&
               a.RestartEngine == b.RestartEngine && a.PitLimiter == b.PitLimiter && a.ActiveAeroRequested == b.ActiveAeroRequested &&
               a.DigitalClutch == b.DigitalClutch && a.ManualClutch == b.ManualClutch && a.ManualGate == b.ManualGate &&
               a.RequestedGear == b.RequestedGear && a.Wipers == b.Wipers && a.WiperSweep == b.WiperSweep && a.RainLight == b.RainLight &&
               a.PushToPass == b.PushToPass && a.HybridDeploy == b.HybridDeploy && F(a.HybridRegen, b.HybridRegen) && a.Cockpit.AbsLevel == b.Cockpit.AbsLevel && a.Cockpit.TcLevel == b.Cockpit.TcLevel &&
               N(a.Cockpit.BrakeBiasOffsetPercent, b.Cockpit.BrakeBiasOffsetPercent) &&
               a.Cockpit.ThrottleLevel == b.Cockpit.ThrottleLevel && a.Cockpit.EngineMap == b.Cockpit.EngineMap;
    }

    private static byte[] ToBytes(ReplayFile file)
    {
        using MemoryStream stream = new();
        file.Write(stream);
        return stream.ToArray();
    }

    private static ReplayFile Read(byte[] bytes) => ReplayFile.Read(new MemoryStream(bytes));

    private static ReplayFile ReadBack(ReplayFile file, out byte[] bytes)
    {
        bytes = ToBytes(file);
        return Read(bytes);
    }

    private static long SizeOf(ReplayFile file) => ToBytes(file).LongLength;

    /// <summary>Décompresse la charge utile d'un conteneur (disposition décrite dans docs/replay.md).</summary>
    private static byte[] Unwrap(byte[] container)
    {
        using BrotliStream brotli = new(new MemoryStream(container, 48, container.Length - 48), CompressionMode.Decompress);
        using MemoryStream payload = new();
        brotli.CopyTo(payload);
        return payload.ToArray();
    }

    /// <summary>Emballe une charge utile dans un conteneur valide (taille, Brotli, SHA-256).</summary>
    private static byte[] Wrap(byte[] payload)
    {
        using MemoryStream packed = new();
        using (BrotliStream brotli = new(packed, CompressionLevel.Fastest, leaveOpen: true)) brotli.Write(payload);
        byte[] compressed = packed.ToArray();
        byte[] container = new byte[48 + compressed.Length];
        "RGRP"u8.CopyTo(container);
        BitConverter.TryWriteBytes(container.AsSpan(4), (ushort)ReplayFile.CurrentFormatVersion);
        BitConverter.TryWriteBytes(container.AsSpan(6), (ushort)1);
        BitConverter.TryWriteBytes(container.AsSpan(8), (uint)payload.Length);
        BitConverter.TryWriteBytes(container.AsSpan(12), (uint)compressed.Length);
        SHA256.HashData(payload).CopyTo(container.AsSpan(16));
        compressed.CopyTo(container.AsSpan(48));
        return container;
    }

    private sealed class Probe : IDriverCommandSource
    {
        public bool Assist { get; init; }
        public float Excess { get; init; }
        public int Resets { get; private set; }
        public bool UsesTarmacAssist => Assist;
        public float SteeringLockExcessRadians => Excess;
        public void Reset() => Resets++;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new() { Throttle = step.StepNumber * .01f };
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

using System.Collections.Concurrent;
using System.Globalization;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

public static partial class AiLimitGenerator
{
    private static readonly LimitRefineOptions Coarse = new();

    /// <summary>Rapport minimal du meilleur tour sous la pluie à son meilleur tour sec (L8).</summary>
    private const float WetSlowerThan = 1.02f;

    /// <summary>
    /// Parts essayées quand le réglage affiné perd son relais de validation : il est réglé sur <see cref="AiLimitOptions.FineLaps"/> tours, au ras de la limite, et peut
    /// déborder plus tard. Un peu de marge garde l'essentiel de son temps, la ligne optimisée en rend plusieurs secondes.
    /// </summary>
    private static readonly float[] RefinedMargins = [.985f, .97f];

    /// <summary>Un couple en cours : un seul fil l'anime ; il ne lance de calcul parallèle que par <see cref="ForAll"/>, qui rend la main une fois tous les corps finis.</summary>
    private sealed class Pair
    {
        private readonly AiLimitJob _job;
        private readonly IAiLimitStore _store;
        private readonly Action<string>? _log;
        private readonly CancellationToken _cancel;
        private readonly TaskScheduler? _scheduler;
        private readonly IAiLimitEngine _engine;
        private readonly AiLimitOptions _o;
        private readonly VehicleSpecs _specs;
        private readonly string _name, _envelopeHash;
        private readonly ConcurrentDictionary<LimitCorridor, DrivableCorridor> _corridors = [];
        private AiLimitState _state = null!;
        private string _lastWhy = "";

        public Pair(AiLimitJob job, IAiLimitStore store, Action<string>? log, CancellationToken cancel, TaskScheduler? scheduler)
        {
            (_job, _store, _log, _cancel, _scheduler, _o, _specs) = (job, store, log, cancel, scheduler, job.Options, job.Specs);
            _engine = job.Engine ?? new AiLimitEngine(job, scheduler);
            _envelopeHash = LimitFingerprint.Envelope(job.Envelope.Data);
            _name = $"{job.StageId} {job.VehicleId}";
        }

        private void Log(string text) { _log?.Invoke($"{_name} : {text}"); _job.Trace?.Journal(text); _state = _state with { Journal = [.. _state.Journal, text] }; }

        private DrivableCorridor Corridor(LimitCorridor c) => _corridors.GetOrAdd(c, key => new DrivableCorridor(_job.Stage, key.ToOptions(_specs)));

        private void Save()
        {
            _store.SaveState(_job, _state);
            _cancel.ThrowIfCancellationRequested();
        }

        private void ForAll(int count, Action<int> body) => AiLimitGenerator.ForAll(count, _o.Threads, _scheduler, body);

        private AiLimitState Fresh() => new()
        {
            Revisions = LimitRevisions.Current, PhysicsHash = _job.PhysicsHash, ModelSignature = _job.ModelSignature, EnvelopeHash = _envelopeHash,
            CourseHash = FreeCourse(_job), OptionsKey = _o.Key,
            // Une voiture à hybride part de la recharge entière d'un tour ; l'étape 1 la garde si le relais est valide et plus rapide qu'à 0.
            HybridKilojoules = _specs.Hybrid is not null ? LimitLine.DefaultHybridKilojoules : 0f,
        };

        /// <summary>Un état est repris s'il porte les révisions, les empreintes et les réglages courants ; sinon le couple repart de zéro.</summary>
        private AiLimitState? Resumable(AiLimitState? state)
        {
            if (state is null) return null;
            string? why = state.SchemaVersion != AiLimitState.CurrentSchemaVersion ? "schéma"
                : state.Revisions != LimitRevisions.Current ? "révisions"
                : state.PhysicsHash != _job.PhysicsHash || state.ModelSignature != _job.ModelSignature ? "physique"
                : state.EnvelopeHash != _envelopeHash ? "enveloppe"
                : state.CourseHash != FreeCourse(_job) ? "circuit"
                : state.OptionsKey != _o.Key ? "réglages"
                : state.WarmStart && _o.FromScratch ? "départ à chaud écarté par --from-scratch" : null;
            if (why is not null) { _log?.Invoke($"{_name} : état ignoré ({why} différent), le couple repart de zéro"); return null; }
            return state;
        }

        public (LearnedLine Line, bool Delivered, string Reason) Run()
        {
            AiLimitState? resumed = Resumable(_store.LoadState(_job));
            _state = resumed ?? Fresh();
            _job.Trace?.Begin(resumed);
            if (_state.Step > 0) _log?.Invoke($"{_name} : reprise après l'étape {_state.Step}{(_state.Refine is { } r ? $", génération {r.Generation}" : "")}");
            bool imported = _job.Import is not null;
            if (_state.Step < 1) { Step1(); Save(); }
            if (_state.Tuning is not null)
            {
                if (!imported && !_state.WarmStart && _state.Step < 2) { Refine(_o.CoarseGenerations, _o.CoarseLaps, Coarse.LineSpreadMeters, Coarse.SpeedSpread, Coarse.BrakeSpread, 0, hot: true, step: 2); }
                if (!imported && _state.Step < 3) { Parts(); }
                if (_state.Step < 3) { _state = _state with { Step = 3, PreFine = _state.Tuning, PreFineUse = _state.Use }; Save(); }
                for (int attempt = _state.Attempt; attempt <= 1; attempt++)
                {
                    if (_state.Step < 4) Refine(_o.FineGenerations, _o.FineLaps, _o.FineLineSpreadMeters, _o.FineSpeedSpread, _o.FineBrakeSpread, attempt, hot: false, step: 4);
                    if (Validated(_state.Tuning!, _state.Use, LimitKind.Refined) is { } delivered) return delivered;
                    foreach (float margin in RefinedMargins)
                    {
                        Log(string.Create(CultureInfo.InvariantCulture, $"ligne affinée reprise à {margin:P1} des parts"));
                        if (Validated(_state.Tuning!, _state.Use with { Lateral = _state.Use.Lateral * margin, Brake = _state.Use.Brake * margin, Trail = _state.Use.Trail * margin }, LimitKind.Refined) is { } calmer) return calmer;
                    }
                    if (_state.PreFine is { } before && !ReferenceEquals(before, _state.Tuning) && Validated(before, _state.PreFineUse, LimitKind.Refined) is { } fallback) return fallback;
                    _state = _state with { Step = 3, Attempt = attempt + 1, Refine = null, Tuning = _state.PreFine, Use = _state.PreFineUse };
                    Save();
                }
            }
            return Cran2();
        }

        /// <summary>Annonce des relais qui courent ensemble. Une étape prend une part fixe de l'avancement du couple, relevée sur les calculs passés.</summary>
        private void Announce(string activity, int step, params AiLimitLiveCar[] cars)
        {
            (double from, double to) = Share(step);
            _job.Live?.Begin(activity, step, from, to, cars);
        }

        private (double From, double To) Share(int step) => _state.WarmStart || _job.Import is not null
            ? step switch { 1 => (0, .02), 3 => (.02, .15), 4 => (.15, .9), _ => (.9, 1) }
            : step switch { 1 => (0, .01), 2 => (.01, .55), 3 => (.55, .62), 4 => (.62, .95), _ => (.95, 1) };

        /// <summary>Un relais ; sans demande contraire, le réglage hybride de l'état et l'annulation du calcul. <paramref name="car"/> : son rang dans les relais annoncés.</summary>
        private AiLimitRelay Drive(LimitCorridor drive, LimitTuning tuning, LimitUse use, float slip, int laps, AiLimitRelayKind kind = AiLimitRelayKind.Dry, float? hybrid = null, CancellationToken? cancel = null, Action? onFault = null, int car = 0) =>
            _engine.Drive(new AiLimitRelayRequest { Kind = kind, Tuning = tuning, Use = use, SlipTarget = slip, HybridKilojoules = hybrid ?? _state.HybridKilojoules, Laps = laps, Cancel = cancel ?? _cancel, OnFault = onFault, Car = car, Live = _job.Live is { } live ? live.Sample : null }, Corridor(drive));

        // Étape 1 : couloir, ligne optimisée et premier relais (ou import, ou départ à chaud).
        private void Step1()
        {
            if (_job.Import is { } import)
            {
                _state = _state with { Step = 1, Tuning = import.Tuning, Use = import.Use, SearchCorridor = import.Search, DriveCorridor = import.Drive, SlipTarget = import.SlipTarget, HybridKilojoules = import.HybridKilojoules };
                Log("réglages importés, étapes 2 et 3 sautées");
                return;
            }
            if (WarmStart()) return;
            // Le tracé tout de suite, pour montrer aussi ces premiers relais ; l'affinage le récrit avec le couloir choisi.
            LimitCorridor widest = new(.1f, .3f, .08f, _o.KerbHeights[0], true);
            _job.Trace?.WriteCourse(Corridor(widest), widest);
            foreach (LimitUse use in new[] { _o.FirstUse, LimitLevel.CommonUse })
            {
                (LimitCorridor Search, LimitTuning Tuning, AiLimitRelay Relay)[] tried = new (LimitCorridor, LimitTuning, AiLimitRelay)[_o.KerbHeights.Length];
                Announce("Choix des vibreurs", 1, [.. _o.KerbHeights.Select(h => new AiLimitLiveCar(string.Create(CultureInfo.InvariantCulture, $"Jusqu'à {100 * h:F0} cm"), _o.ProbeLaps + 1))]);
                ForAll(tried.Length, i =>
                {
                    LimitCorridor search = new(.1f, .3f, .08f, _o.KerbHeights[i], true);
                    LimitTuning tuning = LimitTuning.Of(_engine.OptimizedLine(Corridor(search)));
                    tried[i] = (search, tuning, Drive(search with { InsetMeters = 0f }, tuning, use, .08f, _o.ProbeLaps, car: i));
                });
                int best = -1;
                for (int i = 0; i < tried.Length; i++)
                {
                    Log(string.Create(CultureInfo.InvariantCulture, $"vibreur {tried[i].Search.MaxCurbHeightMeters:F2} m, parts {AiLimitOptions.Show(use)} : {(tried[i].Relay.Valid ? $"valide, moyenne {tried[i].Relay.Mean:F3} s" : tried[i].Relay.Why)}"));
                    if (tried[i].Relay.Valid && (best < 0 || tried[i].Relay.Mean < tried[best].Relay.Mean)) best = i;
                }
                if (best >= 0)
                {
                    _state = _state with { Step = 1, Tuning = tried[best].Tuning, Use = use, SearchCorridor = tried[best].Search, DriveCorridor = tried[best].Search with { InsetMeters = 0f } };
                    if (_state.HybridKilojoules > 0f)
                    {
                        Announce("Essai sans hybride", 1, new AiLimitLiveCar("Sans hybride", _o.ProbeLaps + 1));
                        AiLimitRelay without = Drive(tried[best].Search with { InsetMeters = 0f }, tried[best].Tuning, use, .08f, _o.ProbeLaps, hybrid: 0f);
                        bool keep = !without.Valid || tried[best].Relay.Mean <= without.Mean;
                        Log(string.Create(CultureInfo.InvariantCulture, $"hybride {_state.HybridKilojoules:F0} kJ : moyenne {tried[best].Relay.Mean:F3} s contre {(without.Valid ? $"{without.Mean:F3} s" : "relais invalide")} sans ; {(keep ? "gardé" : "écarté")}"));
                        if (!keep) _state = _state with { HybridKilojoules = 0f };
                    }
                    return;
                }
            }
            LimitCorridor first = new(.1f, .3f, .08f, _o.KerbHeights[0], true);
            _state = _state with { Step = 1, Tuning = null, SearchCorridor = first, DriveCorridor = first with { InsetMeters = 0f }, Use = LimitLevel.CommonUse };
            Log("aucun relais valide sur la ligne optimisée");
        }

        /// <summary>
        /// Départ à chaud : le bloc affiné déjà livré, périmé seulement par la physique, l'enveloppe ou la configuration (même circuit, même couloir, mêmes révisions), sert de départ.
        /// Un relais de contrôle de <see cref="AiLimitOptions.ProbeLaps"/> tours le confirme, aux parts du bloc puis, sinon, aux parts communes ; le choix du couloir et l'affinage
        /// large sont alors sautés (le balayage des parts, l'affinage fin et la validation restent). Sinon le couple repart de zéro, et le journal dit pourquoi.
        /// </summary>
        private bool WarmStart()
        {
            if (_job.Existing?.Limit is not { } block) return false;
            string? why = _o.FromScratch ? "--from-scratch" : block.Kind != LimitKind.Refined ? "le bloc livré est optimisé, non affiné" : Incompatible(block);
            if (why is not null) { Log($"départ de zéro : {why}"); return false; }
            LimitTuning tuning = new() { OffsetsMeters = [.. block.OffsetsMeters], SpeedScale = [.. block.SpeedScale], BrakeScale = [.. block.BrakeScale] };
            foreach (LimitUse use in new[] { block.Use, LimitLevel.CommonUse }.Distinct())
            {
                Announce("Contrôle de la ligne précédente", 1, new AiLimitLiveCar("Ligne du jeu", _o.ProbeLaps + 1));
                AiLimitRelay relay = Drive(block.DriveCorridor, tuning, use, block.SlipTarget, _o.ProbeLaps, hybrid: block.HybridKilojoules);
                Log(string.Create(CultureInfo.InvariantCulture, $"départ à chaud, relais de contrôle, parts {AiLimitOptions.Show(use)} : {(relay.Valid ? $"valide, moyenne {relay.Mean:F3} s" : relay.Why)}"));
                if (!relay.Valid) continue;
                _state = _state with
                {
                    Step = 1, WarmStart = true, Tuning = tuning, Use = use, SearchCorridor = block.SearchCorridor, DriveCorridor = block.DriveCorridor, SlipTarget = block.SlipTarget, HybridKilojoules = block.HybridKilojoules,
                };
                Log("départ à chaud : choix du couloir et affinage large sautés");
                return true;
            }
            Log("départ de zéro : relais de contrôle du bloc livré invalide");
            return false;
        }

        /// <summary>Pourquoi le bloc livré ne peut pas servir de départ, ou nul : tout est valable sauf la physique, l'enveloppe, la gomme et la masse.</summary>
        private string? Incompatible(LimitLine block)
        {
            DrivableCorridor drive = Corridor(block.DriveCorridor);
            if (LimitLine.Check(block, drive, in _specs, _job.PhysicsHash, _job.ModelSignature, _envelopeHash) == LimitStatus.Usable) return "bloc à jour (--force)";
            LimitLine current = block with { PhysicsHash = _job.PhysicsHash, ModelSignature = _job.ModelSignature, EnvelopeHash = _envelopeHash, Compound = _specs.TireCompoundName, MassKg = _specs.MassKg };
            LimitStatus rest = LimitLine.Check(current, drive, in _specs, _job.PhysicsHash, _job.ModelSignature, _envelopeHash);
            return rest == LimitStatus.Usable ? null : $"bloc livré incompatible ({rest})";
        }

        // Étapes 2 et 4 : affinage, repris à sa dernière génération.
        private void Refine(int generations, int laps, float line, float speed, float brake, int attempt, bool hot, int step)
        {
            if (generations <= 0) { _state = _state with { Step = step, Refine = null }; Save(); return; }
            LimitRefineState? resume = _state.Refine is { } saved && _state.Step == step - 1 ? saved : null;
            AiLimitRefineRequest request = new(_state.Tuning!, _state.Use, _state.SlipTarget, _state.HybridKilojoules, generations, laps, line, speed, brake, _o.Seed + (ulong)attempt, hot);
            if (_job.Trace is { } trace)
            {
                trace.WriteCourse(Corridor(_state.DriveCorridor!), _state.DriveCorridor!);
                request = request with { Observer = g => trace.WriteGeneration(step, attempt, request, g) };
            }
            if (_job.Live is { } live)
            {
                (double from, double to) = Share(step);
                live.Begin(step == 2 ? "Affinage large" : "Affinage fin", step, from, to, [.. Enumerable.Repeat(new AiLimitLiveCar(null, laps), _o.Population)], resume?.Generation ?? 0, generations);
                request = request with { Live = live.Sample };
            }
            LimitTuning best = _engine.Refine(request, Corridor(_state.DriveCorridor!), p =>
            {
                Log(string.Create(CultureInfo.InvariantCulture, $"étape {step}, génération {p.Generation + 1}/{generations} : centre {p.MeanSeconds:F3} s, meilleur {p.BestSeconds:F3} s, perdus {p.Lost}"));
                _job.Live?.Generation(p.Generation + 1);
            }, resume, state =>
            {
                _state = _state with { Refine = state };
                Save();
            });
            _state = _state with { Step = step, Tuning = best, Refine = null };
            Save();
        }

        // Étape 3 : parts, un relais de PartsLaps tours par combinaison.
        private void Parts()
        {
            (float Lateral, float Brake, float Trail)[] combos = [.. _o.PartsLateral.SelectMany(l => _o.PartsBrake.SelectMany(b => _o.PartsTrail.Select(t => (l, b, t))))];
            AiLimitRelay[] relays = new AiLimitRelay[combos.Length];
            LimitTuning tuning = _state.Tuning!;
            Announce("Choix des marges d'adhérence", 3, [.. combos.Select(_ => new AiLimitLiveCar(null, _o.PartsLaps + 1))]);
            ForAll(combos.Length, i => relays[i] = Drive(_state.DriveCorridor!, tuning, new LimitUse(combos[i].Lateral, combos[i].Brake, _state.Use.Drive, combos[i].Trail), _state.SlipTarget, _o.PartsLaps, car: i));
            int best = -1;
            for (int i = 0; i < combos.Length; i++)
                if (relays[i].Valid && (best < 0 || relays[i].Mean < relays[best].Mean)) best = i;
            LimitUse chosen = best < 0 ? _state.Use : new LimitUse(combos[best].Lateral, combos[best].Brake, _state.Use.Drive, combos[best].Trail);
            Log(best < 0 ? "parts : aucune combinaison valide, parts gardées" : string.Create(CultureInfo.InvariantCulture, $"parts {AiLimitOptions.Show(chosen)}, moyenne {relays[best].Mean:F3} s"));
            _state = _state with { Step = 3, Use = chosen, PreFine = _state.Tuning, PreFineUse = chosen };
            Save();
        }

        // Étape 5 : dix tours en conditions du jeu, puis trois tours à pneus chauds et trois sous la pluie. Nul si le relais sec échoue.
        private (LearnedLine, bool, string)? Validated(LimitTuning tuning, LimitUse use, LimitKind kind)
        {
            LimitCorridor driveCorridor = _state.DriveCorridor!;
            DrivableCorridor corridor = Corridor(driveCorridor);
            float slip = _state.SlipTarget;
            // Les trois relais courent ensemble ; le journal et le bloc sont écrits ensuite, dans l'ordre d'une exécution en série. Le sec seul décide : au premier contact,
            // à la première sortie ou à son échec, les deux autres sont abandonnés (ils n'auraient pas été conduits en série).
            using CancellationTokenSource abandon = CancellationTokenSource.CreateLinkedTokenSource(_cancel);
            AiLimitRelay? dry = null, wet = null, hotRelay = null;
            AiLimitLiveCar[] cars = [new("Sec", _o.ValidationLaps + 1), new("Pluie", AiLimitEngine.WetLaps + 1), new("Pneus chauds", _o.HotLaps + 1)];
            Announce(kind == LimitKind.Refined ? "Validation" : "Validation de la ligne de secours", 5, _o.HotLaps > 0 ? cars : cars[..2]);
            ForAll(_o.HotLaps > 0 ? 3 : 2, i =>
            {
                try
                {
                    switch (i)
                    {
                        case 0:
                            try
                            {
                                dry = Drive(driveCorridor, tuning, use, slip, _o.ValidationLaps, onFault: () => abandon.Cancel());
                                if (!dry.Valid) abandon.Cancel();
                            }
                            catch { abandon.Cancel(); throw; }
                            break;
                        case 1: wet = Drive(driveCorridor, tuning, use, slip, AiLimitEngine.WetLaps, AiLimitRelayKind.Wet, cancel: abandon.Token, car: 1); break;
                        default: hotRelay = Drive(driveCorridor, tuning, use, slip, _o.HotLaps, AiLimitRelayKind.Hot, cancel: abandon.Token, car: 2); break;
                    }
                }
                catch (OperationCanceledException) when (i > 0 && abandon.IsCancellationRequested && !_cancel.IsCancellationRequested) { }
            });
            AiLimitRelay relay = dry!;
            Log(string.Create(CultureInfo.InvariantCulture, $"validation {kind} : {(relay.Valid ? $"valide, meilleur {relay.Best:F3} s, moyenne {relay.Mean:F3} s" : relay.Why)}"));
            if (!relay.Valid) { _lastWhy = relay.Why; return null; }
            // Le relais de pluie : valide et plus lent d'au moins 2 % que le meilleur tour sec, sinon le bloc n'est pas validé à la pluie (le jeu garde alors le pilote historique).
            AiLimitRelay rain = wet!;
            bool wetValid = rain.Valid && rain.Best > WetSlowerThan * relay.Best;
            Log(string.Create(CultureInfo.InvariantCulture, $"pluie {AiLimitEngine.WetMillimetersPerHour:F0} mm/h : {(rain.Valid ? $"valide, meilleur {rain.Best:F3} s ({rain.Best / relay.Best:F3} x le sec)" : rain.Why)} ; {(wetValid ? "validée" : "non validée")}"));
            double[] hot = hotRelay is null ? [] : [.. hotRelay.Run.LapSeconds];
            LimitLine block = new()
            {
                Revisions = LimitRevisions.Current, Kind = kind, PhysicsHash = _job.PhysicsHash, ModelSignature = _job.ModelSignature, CourseHash = LimitFingerprint.Course(corridor),
                EnvelopeHash = _envelopeHash, Compound = _specs.TireCompoundName, MassKg = _specs.MassKg, SearchCorridor = _state.SearchCorridor!, DriveCorridor = driveCorridor,
                Use = use, SlipTarget = slip, HybridKilojoules = _state.HybridKilojoules, OffsetsMeters = tuning.OffsetsMeters, SpeedScale = tuning.SpeedScale, BrakeScale = tuning.BrakeScale,
                ValidationLapSeconds = [.. relay.Run.LapSeconds], HotLapSeconds = hot, WetValidated = wetValid,
            };
            if (LimitLine.Check(block, corridor, in _specs, _job.PhysicsHash, _job.ModelSignature, _envelopeHash) != LimitStatus.Usable)
                throw new InvalidOperationException("Le bloc généré n'est pas utilisable par son propre contrôle.");
            LearnedLine line = _job.Historical with { SchemaVersion = LearnedLine.CurrentSchemaVersion, Limit = block, LimitVerdict = null };
            return (line, true, kind.ToString());
        }

        // Étape 6 : ligne optimisée, non affinée, aux parts communes.
        private (LearnedLine Line, bool Delivered, string Reason) Cran2()
        {
            LimitCorridor search = _state.SearchCorridor ?? new(.1f, .3f, .08f, _o.KerbHeights[0], true);
            _state = _state with { SearchCorridor = search, DriveCorridor = _state.DriveCorridor ?? search with { InsetMeters = 0f }, SlipTarget = _state.SlipTarget };
            LimitTuning tuning = LimitTuning.Of(_engine.OptimizedLine(Corridor(search)));
            if (Validated(tuning, LimitLevel.CommonUse, LimitKind.Optimized) is { } delivered) return delivered;
            string reason = $"{_lastWhy} {Stamp(_job)}";
            Log("aucun cran valide : verdict écrit");
            return (_job.Historical with { SchemaVersion = LearnedLine.CurrentSchemaVersion, Limit = null, LimitVerdict = reason }, false, reason);
        }
    }
}

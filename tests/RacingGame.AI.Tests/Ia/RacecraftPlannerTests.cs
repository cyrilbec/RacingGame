using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;
using Xunit;
using static RacingGame.Harness.SyntheticStage;

namespace RacingGame.AI.Tests.Ia;

/// <summary>Pilote de course (<c>contrat-course.md</c>, plan 144) : un cas par mode, transitions et bornes. Voitures de 4,4 m sur 1,9 m : dégagement de 2,3 m.
/// Anneau de deux lignes droites de 600 m et deux demi-tours de 60 m de rayon, ligne au milieu ; 60 m/s en ligne droite, 25 m/s en virage, freinage à 10 m/s².</summary>
public sealed class RacecraftPlannerTests
{
    private const float Dt = .05f, Straight = 60f, Corner = 25f, Clearance = 2.3f;
    private const int Me = 1, Other = 2;
    // Pinched : avant le virage à gauche, la ligne se porte de 4,5 m à gauche ; il n'y reste plus la place d'une voiture.
    private static readonly Circuit LeftHanded = new(1), RightHanded = new(-1), Pinched = new(1, 4.5f);

    private sealed class Circuit
    {
        public Circuit(int turn, float pinchMeters = 0f)
        {
            Segment bend = turn > 0 ? Segment.Left(60f, MathF.PI) : Segment.Right(60f, MathF.PI);
            StageSetup stage = Build([Segment.Straight(600f), bend, Segment.Straight(600f), bend], loop: true, RacingGame.Physics.Track.SurfaceMaterialId.Asphalt);
            Stage = stage;
            DrivableCorridor corridor = new(stage);
            int count = corridor.Count;
            // Décalages du couloir : positifs à droite. Rampes douces (de 250 à 370 m, retour de 480 à 600 m), qui ne font pas un virage.
            float[] offsets = new float[count];
            for (int i = 0; i < count; i++)
            {
                float s = i * corridor.SpacingMeters, rise = Math.Clamp((s - 250f) / 120f, 0f, 1f) - Math.Clamp((s - 480f) / 120f, 0f, 1f);
                offsets[i] = -pinchMeters * rise * rise * (3f - 2f * rise);
            }
            Line = new RacingLine(corridor, offsets);
            Speeds = new float[count];
            for (int i = 0; i < count; i++) Speeds[i] = MathF.Abs(Line.Curvature[i]) > RacecraftTrack.StraightCurvature ? Corner : Straight;
            for (int n = 2 * count; n > 0; n--)
            {
                float next = Speeds[n % count];
                ref float speed = ref Speeds[(n - 1) % count];
                speed = MathF.Min(speed, MathF.Sqrt(next * next + 20f * Line.Corridor.SpacingMeters));
            }
            Track = new RacecraftTrack(Line, Speeds);
        }

        public StageSetup Stage { get; }
        public RacingLine Line { get; }
        public float[] Speeds { get; }
        public RacecraftTrack Track { get; }
    }

    /// <summary>Une voiture suivie d'une décision à l'autre : les positions se posent à la main, en mètres depuis le nœud 0.</summary>
    private sealed class Scene
    {
        private readonly Circuit _circuit;
        public Scene(float aggression, Circuit? circuit = null)
        {
            _circuit = circuit ?? LeftHanded;
            View = new RaceView(_circuit.Line.Corridor.LengthMeters, isLoop: true) { Phase = RacePhase.Racing };
            Planner = new RacecraftPlanner(_circuit.Track, aggression, new TacticalPlanner(_circuit.Stage.Course.Road, _circuit.Line, aggression));
        }

        public RaceView View { get; }
        public RacecraftPlanner Planner { get; }
        public RaceFlags Flags { get; set; }
        public float Station { get; set; } = 100f;
        public float Speed { get; set; } = 50f;
        public float Lateral { get; set; }
        public bool Recovering { get; set; }
        /// <summary>Distance au point de freinage depuis la position de la voiture.</summary>
        public float BrakeMeters => _circuit.Track.BrakeMeters(Station / _circuit.Track.SpacingMeters);

        public RacecraftPlan Decide(params ReadOnlySpan<(float Ahead, float Lateral, float Speed)> others)
        {
            View.Clear();
            View.Set(Me, Car(Station, Lateral, Speed));
            View.SetRace(Me, new RaceViewRace(Flags, 0, 0, false));
            for (int i = 0; i < others.Length; i++) View.Set(Other + i, Car(Station + others[i].Ahead, others[i].Lateral, others[i].Speed));
            View.Seal();
            return Again();
        }

        /// <summary>Comme <see cref="Decide"/>, l'autre voiture seule, vue avec cet âge.</summary>
        public RacecraftPlan DecideAged(float ageSeconds, (float Ahead, float Lateral, float Speed) other)
        {
            View.Clear();
            View.Set(Me, Car(Station, Lateral, Speed));
            View.SetRace(Me, new RaceViewRace(Flags, 0, 0, false));
            View.Set(Other, Car(Station + other.Ahead, other.Lateral, other.Speed) with { AgeSeconds = ageSeconds });
            View.Seal();
            return Again();
        }

        /// <summary>Décision sur la même vue.</summary>
        public RacecraftPlan Again()
        {
            float node = Station / _circuit.Track.SpacingMeters;
            return Planner.Decide(View, Me, new RacecraftSelf(node, Speed, _circuit.Track.Speed(_circuit.Track.Node(node)), 15f, Lateral, Recovering), Dt);
        }

        public RacecraftPlan DecideFor(float seconds, params ReadOnlySpan<(float Ahead, float Lateral, float Speed)> others)
        {
            RacecraftPlan plan = default;
            for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++) plan = Decide(others);
            return plan;
        }

        private RaceViewCar Car(float station, float lateral, float speed)
        {
            float length = View.LengthMeters;
            return new RaceViewCar(true, false, (station % length + length) % length, lateral, speed, 0f, 2.2f, .95f, 0f, 0f);
        }
    }

    [Fact(DisplayName = "Course : tables de la ligne, freinage, sens et sortie du prochain virage")]
    public void Track_tables()
    {
        RacecraftTrack track = LeftHanded.Track;
        float s = 100f / track.SpacingMeters;
        Assert.InRange(track.BrakeMeters(s), 250f, 350f);
        Assert.InRange(track.StraightMeters(s), 420f, 480f);
        Assert.InRange(track.ExitMeters(s), 600f, 700f);
        Assert.Equal(1, track.Turn(s));
        // La corde du prochain virage : au bout de son freinage, 150 m pour passer de 60 à 25 m/s à 10 m/s².
        Assert.InRange(track.ApexMeters(s) - track.BrakeMeters(s), 135f, 165f);
        Assert.Equal(-1, RightHanded.Track.Turn(s));
        Assert.False(track.InCorner(s));
        Assert.True(track.InCorner(track.Move(s, track.BrakeMeters(s) + 20f)));
        Assert.Equal(track.BrakeMeters(s) - 2f, track.BrakeMeters(track.Move(s, 2f)), 2);
        // Le bouclage : depuis le dernier virage, le prochain est celui du début du tour suivant.
        float last = LeftHanded.Line.Corridor.Count - 1;
        Assert.True(float.IsFinite(track.BrakeMeters(last)) && track.BrakeMeters(last) > 0f);
        Assert.InRange(track.Move(last, 50f), 0f, 20f);
        Assert.InRange(track.Move(0f, -50f), last - 12f, last);
    }

    [Fact(DisplayName = "Course : seul, le plan est neutre")]
    public void Alone_is_neutral() => Assert.Equal(RacecraftPlan.Neutral, new Scene(.5f).Decide());

    [Fact(DisplayName = "Course : voiture absente de la vue, plan neutre")]
    public void Absent_is_neutral()
    {
        Scene scene = new(.5f);
        scene.View.Clear();
        scene.View.Seal();
        Assert.Equal(RacecraftPlan.Neutral, scene.Again());
    }

    [Fact(DisplayName = "Course : suivi à la vitesse du plan tactique, sans décalage")]
    public void Follow_keeps_the_tactical_cap()
    {
        RacecraftPlan plan = new Scene(.5f).Decide((30f, 0f, 48f));
        Assert.Equal(RacecraftMode.Follow, plan.Mode);
        Assert.Equal(Other, plan.TargetId);
        Assert.Equal(0f, plan.LateralShiftMeters, 2);
        Assert.Equal(48.9f, plan.SpeedCapMps, 1);
    }

    [Fact(DisplayName = "Course : une voiture dégagée devant ne retient personne, sauf si elle vient en travers du chemin")]
    public void A_car_that_comes_across_is_followed()
    {
        Scene steady = new(0f), across = new(0f);
        Assert.Equal(float.PositiveInfinity, steady.Decide((14f, 5f, 40f)).SpeedCapMps);
        across.Decide((14f, 5f, 40f));
        across.View.Clear();
        across.View.Set(Me, new RaceViewCar(true, false, across.Station, 0f, across.Speed, 0f, 2.2f, .95f, 0f, 0f));
        across.View.Set(Other, new RaceViewCar(true, true, across.Station + 14f, 5f, 40f, -4f, 2.2f, .95f, 0f, 0f));
        across.View.Seal();
        // Plafond de suivi : 40 + 0,5 × (9,6 m d'écart − 3 m − 0,45 s × 40 m/s).
        Assert.Equal(34.3f, across.Again().SpeedCapMps, 1);
    }

    [Theory(DisplayName = "Course : attaque à l'intérieur du prochain virage, plafond de suivi tant que les voitures se recouvrent")]
    [InlineData(1)]
    [InlineData(-1)]
    public void Attack_goes_inside(int turn)
    {
        Scene scene = new(.5f, turn > 0 ? LeftHanded : RightHanded);
        RacecraftPlan plan = scene.Decide((20f, 0f, 45f));
        Assert.Equal(RacecraftMode.Attack, plan.Mode);
        Assert.Equal(Other, plan.TargetId);
        Assert.InRange(turn * plan.LateralShiftMeters, Clearance, 3f);
        Assert.True(plan.SpeedCapMps < 45f, $"plafond {plan.SpeedCapMps}");
        // Dégagée, elle n'a plus de plafond.
        scene.Lateral = turn * 2.6f;
        plan = scene.Decide((12f, 0f, 45f));
        Assert.Equal(RacecraftMode.Attack, plan.Mode);
        Assert.Equal(float.PositiveInfinity, plan.SpeedCapMps);
    }

    [Fact(DisplayName = "Course : une cible plus lente que la ligne finit par être attaquée")]
    public void Slower_target_is_attacked()
    {
        Scene scene = new(.5f);
        Assert.Equal(RacecraftMode.Follow, scene.Decide((25f, 0f, 50f)).Mode);
        Assert.Equal(RacecraftMode.Attack, scene.DecideFor(3f, (25f, 0f, 50f)).Mode);
    }

    [Fact(DisplayName = "Course : à vitesse égale et sans cible lente, pas d'attaque")]
    public void No_attack_without_a_gain()
    {
        Scene scene = new(1f) { Speed = Straight };
        Assert.Equal(RacecraftMode.Follow, scene.DecideFor(5f, (12f, 0f, Straight)).Mode);
    }

    [Fact(DisplayName = "Course : intérieur occupé, l'attaque passe à l'extérieur")]
    public void Attack_goes_outside_when_the_inside_is_taken()
    {
        RacecraftPlan plan = new Scene(.5f).Decide((20f, 0f, 45f), (24f, 2.5f, 45f));
        Assert.Equal(RacecraftMode.Attack, plan.Mode);
        Assert.InRange(plan.LateralShiftMeters, -3f, -Clearance);
    }

    [Fact(DisplayName = "Course : attaque abandonnée avant le freinage, puis délai avant la suivante")]
    public void Attack_is_abandoned_then_waits()
    {
        Scene scene = new(.5f);
        float start = scene.Station;
        Assert.Equal(RacecraftMode.Attack, scene.DecideFor(.5f, (20f, 0f, 45f)).Mode);
        scene.Station += scene.BrakeMeters - 10f;
        Assert.Equal(RacecraftMode.Follow, scene.Decide((20f, 0f, 45f)).Mode);
        scene.Station = start;
        // Agressivité 0,5 : 4,5 s.
        Assert.Equal(RacecraftMode.Follow, scene.DecideFor(4f, (20f, 0f, 45f)).Mode);
        Assert.Equal(RacecraftMode.Attack, scene.DecideFor(1f, (20f, 0f, 45f)).Mode);
    }

    [Fact(DisplayName = "Course : le côté rendu au freinage se paie en vitesse jusqu'au retour sur la ligne, pas celui rendu en ligne droite")]
    public void Side_given_back_at_the_braking_is_paid_for_in_speed()
    {
        Scene scene = new(.5f);
        float taken = scene.DecideFor(1.5f, (20f, 0f, 45f)).LateralShiftMeters, start = scene.Station;
        scene.Lateral = taken;
        Assert.Equal(1f, scene.Decide((20f, 0f, 45f)).PaceShare);
        // Abandonnée 10 m avant le freinage : il reste 2,6 m à rendre, la vitesse visée laisse de l'adhérence pour cela.
        scene.Station += scene.BrakeMeters - 10f;
        RacecraftPlan plan = scene.Decide((20f, 0f, 45f));
        Assert.Equal(RacecraftMode.Follow, plan.Mode);
        Assert.InRange(plan.PaceShare, .8f, .95f);
        // Décalage rendu, voiture encore à 1 m de sa ligne : toujours payé. Posée sur sa ligne : plus rien.
        scene.Lateral = 1f;
        Assert.InRange(scene.DecideFor(2f, (20f, 0f, 45f)).PaceShare, .8f, .95f);
        scene.Lateral = 0f;
        Assert.Equal(1f, scene.DecideFor(1f, (20f, 0f, 45f)).PaceShare);
        // En ligne droite, loin du freinage, rendre le côté ne coûte rien.
        Scene straight = new(.5f);
        straight.DecideFor(1.5f, (20f, 0f, 45f));
        (straight.Station, straight.Lateral) = (start, taken);
        plan = straight.Decide();
        Assert.Equal(0f, plan.LateralShiftMeters, 2);
        Assert.Equal(1f, plan.PaceShare);
    }

    [Fact(DisplayName = "Course : une attaque est abandonnée avant le recouvrement quand la piste ne laisse plus de place devant")]
    public void Attack_is_abandoned_before_the_road_runs_out()
    {
        Scene scene = new(.5f, Pinched);
        Assert.Equal(RacecraftMode.Attack, scene.DecideFor(.5f, (20f, 0f, 45f)).Mode);
        // Le resserrement est avant le point où la voiture atteint sa cible, encore faible sur les 40 m qu'elle voit pour son décalage.
        scene.Station = 230f;
        Assert.Equal(RacecraftMode.Follow, scene.Decide((20f, 0f, 45f)).Mode);
    }

    [Fact(DisplayName = "Course : pour dépasser une voiture plus lente que la ligne, la voiture s'en approche plus près qu'en la suivant")]
    public void A_slower_car_is_closed_on_before_the_pass()
    {
        // Écart pare-chocs de 15,6 m à 45 m/s : le suivi (3 m + 0,35 s) plafonne à 43,4 m/s, l'approche (3 m + 0,1 s) laisse combler l'écart.
        Scene scene = new(.5f);
        Assert.Equal(43.4f, scene.Decide((20f, 0f, 45f)).SpeedCapMps, 1);
        RacecraftPlan plan = scene.DecideFor(1f, (20f, 0f, 45f));
        Assert.Equal(RacecraftMode.Attack, plan.Mode);
        Assert.InRange(plan.SpeedCapMps, 46f, 49f);
        // Attaque abandonnée : en suivi, pendant le délai, elle reste près.
        float start = scene.Station;
        scene.Station += scene.BrakeMeters - 10f;
        scene.Decide((20f, 0f, 45f));
        scene.Station = start;
        plan = scene.DecideFor(1f, (20f, 0f, 45f));
        Assert.Equal(RacecraftMode.Follow, plan.Mode);
        Assert.InRange(plan.SpeedCapMps, 46f, 49f);
        // Sous drapeau jaune, l'écart reste grand.
        scene.Flags = RaceFlags.Yellow;
        Assert.True(scene.Decide((20f, 0f, 45f)).SpeedCapMps < 43f);
    }

    [Theory(DisplayName = "Course : de près derrière une voiture plus lente qui freine à fond sans préavis, la voiture ne la percute pas")]
    [InlineData(0f)]
    [InlineData(.1f)]
    public void Hard_braking_of_the_car_being_closed_on_is_survived(float latencySeconds)
    {
        // La voiture répond au plafond comme le pilote à la limite (visé 1 m/s dessous, plein frein au-delà) avec 0,3 s de retard ; la cible freine au même maximum.
        const float Braking = 15f, Length = 4.4f, Lag = .3f, Target = 55f;
        Scene scene = new(.5f) { Station = 20f, Speed = Target };
        Queue<float> caps = new(Enumerable.Repeat(float.PositiveInfinity, (int)MathF.Round(Lag / Dt)));
        Queue<(float Position, float Speed)> seen = new();
        float position = scene.Station + 20f + Length, speed = Target, least = float.PositiveInfinity;
        for (int step = 0; step < 160; step++)
        {
            // Quatre secondes d'approche, puis la cible freine jusqu'à 15 m/s.
            if (step >= 80) speed = MathF.Max(15f, speed - Braking * Dt);
            position += speed * Dt;
            scene.Station += scene.Speed * Dt;
            seen.Enqueue((position, speed));
            while (seen.Count > 1 + (int)MathF.Round(latencySeconds / Dt)) seen.Dequeue();
            // Vue d'un humain en retard : son dernier état, avancé à vitesse constante.
            (float then, float was) = seen.Peek();
            float age = (seen.Count - 1) * Dt;
            RacecraftPlan plan = scene.DecideAged(age, (then + was * age - scene.Station, 0f, was));
            least = MathF.Min(least, position - scene.Station - Length);
            caps.Enqueue(plan.SpeedCapMps);
            float aim = caps.Dequeue() - 1f;
            scene.Speed = scene.Speed > aim ? scene.Speed - MathF.Min(Braking, 10f * (scene.Speed - aim)) * Dt : MathF.Min(aim, scene.Speed + 3f * Dt);
        }
        Assert.True(least > 1f, $"écart pare-chocs minimal {least} m");
    }

    [Fact(DisplayName = "Course : une attaque ne va pas vers sa cible : une ligne qui passe déjà au large est gardée")]
    public void Attack_never_moves_towards_its_target()
    {
        // Cible à 3,4 m à droite de la ligne : passer à sa gauche ne demande aucun décalage, pas même vers elle.
        RacecraftPlan plan = new Scene(.5f) { Lateral = -1.5f }.Decide((20f, -3.4f, 45f));
        Assert.Equal(RacecraftMode.Attack, plan.Mode);
        Assert.Equal(0f, plan.LateralShiftMeters, 2);
    }

    [Fact(DisplayName = "Course : la place d'une attaque se juge sur ce qu'elle parcourt, pas au-delà du point où elle atteint sa cible")]
    public void Attack_room_is_the_one_of_the_manoeuvre()
    {
        // Le resserrement est à moins de 3 s ; une cible bien plus lente est atteinte avant.
        RacecraftPlan plan = new Scene(.5f, Pinched) { Station = 200f }.Decide((20f, 0f, 33f));
        Assert.Equal(RacecraftMode.Attack, plan.Mode);
        Assert.InRange(plan.LateralShiftMeters, Clearance, 3f);
    }

    [Fact(DisplayName = "Course : une attaque qui n'aboutit jamais s'arrête d'elle-même")]
    public void Attack_never_lasts_for_ever()
    {
        Scene scene = new(1f);
        bool ended = false;
        for (int i = 0; i < 300 && !ended; i++) ended = scene.Decide((20f, 0f, 45f)).Mode == RacecraftMode.Follow;
        Assert.True(ended);
    }

    [Fact(DisplayName = "Course : côte à côte, chacun laisse sa place à l'autre")]
    public void Alongside_leaves_room()
    {
        RacecraftPlan plan = new Scene(.5f).Decide((1f, 2f, 50f));
        Assert.Equal(RacecraftMode.Alongside, plan.Mode);
        Assert.Equal(-.3f, plan.LateralShiftMeters, 1);
        Assert.Equal(float.PositiveInfinity, plan.SpeedCapMps);
        Assert.Equal(.3f, new Scene(.5f).Decide((-1f, -2f, 50f)).LateralShiftMeters, 1);
    }

    [Fact(DisplayName = "Course : la place rendue d'avance avant un resserrement ne ramène pas le décalage sur la voiture à côté")]
    public void Alongside_is_not_steered_into_by_a_pinch_far_ahead()
    {
        // Côte à côte là où la place est entière, puis là où la ligne ne la laisse plus à une seconde et demie, l'aperçu immédiat l'ayant encore.
        Scene scene = new(.5f, Pinched) { Station = 100f, Lateral = 2.6f };
        scene.DecideFor(1.5f, (1f, 0f, 50f));
        scene.Station = 250f;
        RacecraftPlan plan = scene.Decide((1f, 0f, 50f));
        Assert.Equal(RacecraftMode.Alongside, plan.Mode);
        Assert.InRange(plan.LateralShiftMeters, Clearance - .01f, 3f);
        // Sans place déjà prise, rien n'écarte la voiture plus que la piste ne le permettra.
        Assert.True(new Scene(.5f, Pinched) { Station = 250f, Lateral = 2.6f }.Decide((1f, 0f, 50f)).LateralShiftMeters < Clearance);
        // Les deux ne tiennent pas plus loin : la voiture de derrière lève.
        Assert.InRange(plan.SpeedCapMps, 48.9f, 49.1f);
    }

    [Fact(DisplayName = "Course : à côté d'une voiture sur sa propre trajectoire, la place est prise avant que la ligne ne vienne sur elle")]
    public void Alongside_is_not_crossed_by_the_own_line()
    {
        // La ligne se porte de 3 m à gauche ; l'autre, à gauche, roule droit : sa dérive par rapport à la ligne le dit.
        Circuit closing = new(1, 3f);
        Scene scene = new(.5f, closing) { Station = 310f, Lateral = 1.5f };
        scene.DecideFor(6f, (1f, 4.1f, 50f));
        (scene.Station, scene.Lateral) = (260f, 0f);
        RacecraftPlan plan = scene.Decide((1f, 2.5f, 50f));
        Assert.Equal(RacecraftMode.Alongside, plan.Mode);
        // Elle est dégagée maintenant (2,5 m pour 2,3 m) et ne le serait plus 50 m plus loin.
        Assert.InRange(plan.LateralShiftMeters, -1f, -.3f);
        // Une voiture qu'on n'a pas vue quitter la ligne est prise pour la suivre : rien d'avance.
        Assert.Equal(0f, new Scene(.5f, closing) { Station = 260f }.Decide((1f, 2.5f, 50f)).LateralShiftMeters, 2);
    }

    [Fact(DisplayName = "Course : à la même station et au même endroit, les deux voitures s'écartent en sens contraires")]
    public void Alongside_is_antisymmetric()
    {
        Scene first = new(.5f);
        float mine = first.Decide((0f, 0f, 50f)).LateralShiftMeters;
        RacecraftPlanner second = new(LeftHanded.Track, .5f, new TacticalPlanner(LeftHanded.Stage.Course.Road, LeftHanded.Line, .5f));
        RacecraftPlan other = second.Decide(first.View, Other, new RacecraftSelf(first.Station / LeftHanded.Track.SpacingMeters, 50f, Straight, 15f, 0f, false), Dt);
        Assert.True(mine * other.LateralShiftMeters < 0f, $"{mine} et {other.LateralShiftMeters}");
    }

    [Fact(DisplayName = "Course : au virage, la voiture trop en retrait lève, l'autre garde sa place")]
    public void Alongside_right_to_the_corner()
    {
        Scene scene = new(.5f) { Speed = 40f };
        scene.Station += scene.BrakeMeters + 30f;
        Assert.InRange(scene.Decide((4f, 2.5f, 40f)).SpeedCapMps, 38.9f, 39.1f);
        Assert.True(new Scene(.5f) { Speed = 40f, Station = scene.Station }.Decide((1f, 2.5f, 40f)).SpeedCapMps >= 40f);
        Assert.True(new Scene(.5f) { Speed = 40f, Station = scene.Station }.Decide((-4f, 2.5f, 40f)).SpeedCapMps >= 40f);
    }

    [Fact(DisplayName = "Course : à l'intérieur du virage, le rayon plus court baisse la vitesse")]
    public void Inside_of_the_corner_is_slower()
    {
        Scene scene = new(.5f) { Speed = Corner, Lateral = 2.5f };
        scene.Station += scene.BrakeMeters + 220f;
        Assert.InRange(scene.Decide((-1f, 0f, Corner)).SpeedCapMps, Corner * .95f, Corner * .99f);
        scene.Lateral = -2.5f;
        Assert.Equal(float.PositiveInfinity, scene.Decide((-1f, 0f, Corner)).SpeedCapMps);
    }

    [Fact(DisplayName = "Course : défense vers l'intérieur, une seule fois par ligne droite, jamais sous 0,3 d'agressivité")]
    public void Defence_moves_once()
    {
        Scene scene = new(1f) { Speed = 52f, Station = 150f };
        RacecraftPlan plan = scene.Decide((-15f, 0f, 54f));
        Assert.Equal(RacecraftMode.Defend, plan.Mode);
        Assert.InRange(plan.LateralShiftMeters, .5f, 2f);
        Assert.Equal(plan.LateralShiftMeters, scene.DecideFor(1f, (-12f, 2f, 54f)).LateralShiftMeters, 2);
        // L'attaquant disparaît puis revient : la ligne droite n'a plus de changement de ligne à offrir.
        Assert.Equal(RacecraftMode.Free, scene.Decide().Mode);
        Assert.NotEqual(RacecraftMode.Defend, scene.DecideFor(1f, (-15f, 0f, 54f)).Mode);
        Assert.NotEqual(RacecraftMode.Defend, new Scene(.2f) { Speed = 52f, Station = 150f }.DecideFor(1f, (-15f, 0f, 54f)).Mode);
        // Trop près et bien plus rapide : ne pas lui couper la route.
        Assert.NotEqual(RacecraftMode.Defend, new Scene(1f) { Speed = 52f, Station = 150f }.Decide((-10f, 0f, 57f)).Mode);
    }

    [Fact(DisplayName = "Course : une voiture qui défend suit toujours celle de devant, sur la ligne où son décalage la ramènera")]
    public void Defence_still_follows_the_car_ahead()
    {
        Scene scene = new(1f) { Speed = 52f, Station = 150f };
        RacecraftPlan plan = scene.Decide((-15f, 0f, 54f), (18f, -.9f, 60f));
        Assert.Equal(RacecraftMode.Defend, plan.Mode);
        // Décalée, elle ne recouvre plus la voiture de devant ; elle y reviendra dans le virage.
        scene.Lateral = plan.LateralShiftMeters;
        plan = scene.Decide((-15f, 0f, 54f), (18f, -.9f, 60f));
        Assert.Equal(RacecraftMode.Defend, plan.Mode);
        Assert.True(MathF.Min(plan.LateralShiftMeters, scene.Lateral) + .9f > Clearance, $"décalage {plan.LateralShiftMeters}");
        Assert.True(float.IsFinite(plan.SpeedCapMps));
    }

    [Fact(DisplayName = "Course : drapeau bleu, céder à l'extérieur en ligne droite et garder la ligne en virage")]
    public void Blue_flag_yields()
    {
        Scene scene = new(1f) { Speed = 52f, Flags = RaceFlags.Blue };
        RacecraftPlan plan = scene.Decide((-20f, 0f, 58f));
        Assert.Equal(RacecraftMode.Yield, plan.Mode);
        Assert.InRange(plan.LateralShiftMeters, -3f, -Clearance);
        Assert.Equal(.97f * Straight, plan.SpeedCapMps, 1);
        scene.Station += scene.BrakeMeters + 200f;
        plan = scene.Decide((-20f, 0f, 30f));
        Assert.Equal(RacecraftMode.Yield, plan.Mode);
        Assert.Equal(0f, plan.LateralShiftMeters, 2);
    }

    [Theory(DisplayName = "Course : drapeau bleu, ne pas se ranger du côté que la voiture plus rapide a déjà pris")]
    [InlineData(2.8f)]
    [InlineData(-2.8f)]
    public void Blue_flag_leaves_the_side_already_taken(float taken)
    {
        RacecraftPlan plan = new Scene(1f) { Speed = 52f, Flags = RaceFlags.Blue }.Decide((-12f, taken, 58f));
        Assert.Equal(RacecraftMode.Yield, plan.Mode);
        Assert.True(plan.LateralShiftMeters * taken < 0f, $"décalage {plan.LateralShiftMeters}");
    }

    [Fact(DisplayName = "Course : drapeau jaune, 80 % de la ligne, pas d'attaque ni de dépassement, mais une voiture arrêtée se contourne")]
    public void Yellow_flag_holds_the_order()
    {
        Scene scene = new(1f);
        Assert.Equal(RacecraftMode.Attack, scene.Decide((20f, 0f, 45f)).Mode);
        scene.Flags = RaceFlags.Yellow;
        RacecraftPlan plan = scene.Decide((20f, 0f, 45f));
        Assert.Equal(RacecraftMode.Caution, plan.Mode);
        Assert.Equal(0f, plan.LateralShiftMeters, 2);
        Assert.True(plan.SpeedCapMps < 45f);
        // Sur une autre trajectoire, elle n'est pas dépassée non plus.
        Assert.True(scene.Decide((10f, 4f, 45f)).SpeedCapMps < 45f);
        Assert.Equal(.8f * Straight, new Scene(1f) { Flags = RaceFlags.Yellow }.Decide().SpeedCapMps, 2);
        plan = new Scene(1f) { Flags = RaceFlags.Yellow }.Decide((60f, 0f, 0f));
        Assert.True(MathF.Abs(plan.LateralShiftMeters) >= Clearance);
    }

    [Fact(DisplayName = "Course : retour en piste, la voiture attend de son côté, puis revient en douceur")]
    public void Rejoin_waits_then_returns()
    {
        Scene scene = new(.5f) { Speed = 10f, Lateral = -6f };
        RacecraftPlan plan = scene.Decide((-60f, 0f, 50f));
        Assert.Equal(RacecraftMode.Rejoin, plan.Mode);
        Assert.InRange(plan.LateralShiftMeters, -5f, -3f);
        Assert.Equal(15f, plan.SpeedCapMps, 2);
        float waiting = plan.LateralShiftMeters;
        plan = scene.DecideFor(1f, (-150f, 0f, 10f));
        Assert.Equal(RacecraftMode.Rejoin, plan.Mode);
        Assert.Equal(waiting + 1f, plan.LateralShiftMeters, 1);
        Assert.Equal(float.PositiveInfinity, plan.SpeedCapMps);
    }

    [Fact(DisplayName = "Course : derrière un peloton sans fin, l'attente du retour en piste est bornée")]
    public void Rejoin_does_not_wait_for_ever()
    {
        Scene scene = new(.5f) { Speed = 10f, Lateral = -6f };
        Assert.Equal(15f, scene.DecideFor(5f, (-60f, 0f, 50f)).SpeedCapMps, 2);
        RacecraftPlan plan = scene.DecideFor(6f, (-60f, 0f, 50f));
        Assert.Equal(float.PositiveInfinity, plan.SpeedCapMps);
        Assert.InRange(plan.LateralShiftMeters, -1f, 0f);
    }

    [Fact(DisplayName = "Course : le décalage d'une attaque n'est pas une sortie de piste")]
    public void Own_shift_is_not_an_excursion()
    {
        Scene scene = new(.5f);
        scene.DecideFor(2f, (20f, 1.9f, 45f));
        scene.Lateral = 4.2f;
        scene.Speed = 30f;
        Assert.NotEqual(RacecraftMode.Rejoin, scene.Decide((20f, 1.9f, 25f)).Mode);
    }

    [Fact(DisplayName = "Course : départ, couloir de la grille gardé, sans attaque, puis retour à la ligne à 1 m/s")]
    public void Start_keeps_the_lane()
    {
        Scene scene = new(1f) { Speed = 0f, Lateral = 3f };
        scene.View.Phase = RacePhase.Lights;
        RacecraftPlan plan = scene.Decide((8f, -3f, 0f));
        Assert.Equal(3f, plan.LateralShiftMeters, 1);
        scene.View.Phase = RacePhase.Racing;
        scene.Speed = 40f;
        Assert.Equal(3f, scene.DecideFor(5.5f, (20f, -3f, 35f)).LateralShiftMeters, 1);
        plan = scene.DecideFor(1.5f, (20f, 3f, 35f));
        Assert.InRange(plan.LateralShiftMeters, 1.8f, 2.4f);
        Assert.Equal(RacecraftMode.Follow, plan.Mode);
    }

    [Fact(DisplayName = "Course : la grille immobile n'est pas un obstacle à contourner")]
    public void Standing_grid_is_not_bypassed()
    {
        Scene scene = new(1f) { Speed = 0f };
        RacecraftPlan plan = scene.DecideFor(1f, (8f, 0f, 0f));
        Assert.Equal(0f, plan.LateralShiftMeters, 2);
        Assert.True(plan.SpeedCapMps < 8f);
    }

    [Fact(DisplayName = "Course : bloquée derrière une voiture arrêtée, elle finit par la contourner puis par reculer")]
    public void Standstill_is_released()
    {
        Scene scene = new(.5f) { Speed = 0f };
        (float, float, float) stopped = (7f, 0f, 0f);
        Assert.True(scene.Decide(stopped).SpeedCapMps < 1f);
        RacecraftPlan plan = scene.DecideFor(3f, stopped);
        Assert.True(plan.SpeedCapMps >= 3f && float.IsFinite(plan.SpeedCapMps));
        Assert.True(MathF.Abs(plan.LateralShiftMeters) >= Clearance);
        Assert.Equal(float.PositiveInfinity, scene.DecideFor(3f, stopped).SpeedCapMps);
    }

    [Fact(DisplayName = "Course : arrêt assez loin d'une voiture immobile pour pouvoir la contourner")]
    public void Room_is_kept_to_go_round_a_stopped_car()
    {
        Assert.True(new Scene(.5f) { Speed = 5f }.Decide((13f, 0f, 0f)).SpeedCapMps < 1f);
        Assert.True(new Scene(.5f) { Speed = 5f }.Decide((25f, 0f, 0f)).SpeedCapMps > 5f);
    }

    [Fact(DisplayName = "Course : une voiture calée sur la grille se contourne même avec une voisine de rangée à côté")]
    public void A_neighbour_does_not_hold_the_car_behind_a_stalled_one()
    {
        RacecraftPlan plan = new Scene(.5f) { Speed = 0f, Lateral = 2f }.DecideFor(4.5f, (8f, 0f, 0f), (0f, -2f, 0f));
        Assert.True(plan.SpeedCapMps >= 3f, $"plafond {plan.SpeedCapMps}");
        Assert.True(plan.LateralShiftMeters >= Clearance, $"décalage {plan.LateralShiftMeters}");
    }

    [Fact(DisplayName = "Course : drapeau jaune, la file qui attend derrière une voiture arrêtée ne se double pas, la voiture arrêtée se contourne")]
    public void Yellow_flag_queue_is_not_passed()
    {
        RacecraftPlan plan = new Scene(.5f) { Speed = 10f, Flags = RaceFlags.Yellow }.Decide((20f, 0f, 0f), (35f, 0f, 0f));
        Assert.Equal(0f, plan.LateralShiftMeters, 2);
        // Déjà sur une autre trajectoire, elle s'arrête quand même derrière la file.
        plan = new Scene(.5f) { Speed = 10f, Lateral = 3f, Flags = RaceFlags.Yellow }.Decide((12f, 0f, 0f), (27f, 0f, 0f));
        Assert.True(plan.SpeedCapMps < 6f, $"plafond {plan.SpeedCapMps}");
        plan = new Scene(.5f) { Speed = 10f, Flags = RaceFlags.Yellow }.Decide((20f, 0f, 0f));
        Assert.True(MathF.Abs(plan.LateralShiftMeters) >= Clearance);
    }

    [Fact(DisplayName = "Course : une file arrêtée se dégage, la voiture qui suit de près n'occupe aucun côté")]
    public void A_queue_does_not_hold_itself()
    {
        Scene scene = new(.5f) { Speed = 0f };
        RacecraftPlan plan = scene.DecideFor(3f, (10f, 0f, 0f), (-5f, 0f, 0f));
        Assert.True(MathF.Abs(plan.LateralShiftMeters) >= Clearance, $"décalage {plan.LateralShiftMeters}");
        // Arrêtée elle aussi, à 2,6 m derrière et déjà décalée, une voiture n'occupe pas non plus ce côté ; lancée, si.
        plan = new Scene(.5f) { Speed = 0f }.DecideFor(3f, (10f, 0f, 0f), (-7f, 2.6f, 0f));
        Assert.True(plan.LateralShiftMeters >= Clearance, $"décalage {plan.LateralShiftMeters}");
        plan = new Scene(.5f) { Speed = 0f }.DecideFor(3f, (10f, 0f, 0f), (-10f, 2.6f, 10f));
        Assert.True(plan.LateralShiftMeters <= -Clearance, $"décalage {plan.LateralShiftMeters}");
    }

    [Theory(DisplayName = "Course : air perturbé derrière une voiture alignée, à grande vitesse seulement")]
    [InlineData(70f, 4.4f, 0f, .94f)]
    [InlineData(70f, 16.9f, 0f, .97f)]
    [InlineData(70f, 30f, 0f, 1f)]
    [InlineData(70f, 16.9f, 2f, 1f)]
    [InlineData(30f, 4.4f, 0f, 1f)]
    [InlineData(70f, -16.9f, 0f, 1f)]
    public void Dirty_air(float speed, float ahead, float lateral, float expected) =>
        Assert.Equal(expected, new Scene(.5f) { Speed = speed }.Decide((ahead, lateral, speed)).AirGripShare, 3);

    [Fact(DisplayName = "Course : un mode dure au moins 0,4 s, sauf vers un mode de sécurité")]
    public void Modes_do_not_flicker()
    {
        Scene scene = new(.5f);
        Assert.Equal(RacecraftMode.Follow, scene.Decide((30f, 0f, 49f)).Mode);
        Assert.Equal(RacecraftMode.Follow, scene.Decide((20f, 0f, 45f)).Mode);
        Assert.Equal(RacecraftMode.Attack, scene.DecideFor(.4f, (20f, 0f, 45f)).Mode);
        Assert.Equal(RacecraftMode.Alongside, scene.Decide((3f, -2.5f, 45f)).Mode);
        Assert.Equal(RacecraftMode.Free, scene.Decide().Mode);
    }

    [Fact(DisplayName = "Course : décalages dans les bords et valeurs finies sur tout le tour, quelles que soient les voitures autour")]
    public void Shifts_stay_inside_the_edges()
    {
        AiRandom random = AiRandom.For(144, 0, 0);
        for (int run = 0; run < 40; run++)
        {
            Scene scene = new(random.NextFloat01());
            for (int i = 0; i < 100; i++)
            {
                scene.Station = random.NextFloat01() * scene.View.LengthMeters;
                scene.Speed = random.NextFloat01() * 70f;
                scene.Lateral = random.NextFloat01() * 10f - 5f;
                scene.Flags = (RaceFlags)(int)(random.NextFloat01() * 8f);
                RacecraftPlan plan = scene.Decide(
                    (random.NextFloat01() * 60f - 30f, random.NextFloat01() * 10f - 5f, random.NextFloat01() * 70f),
                    (random.NextFloat01() * 60f - 30f, random.NextFloat01() * 10f - 5f, random.NextFloat01() * 70f),
                    (random.NextFloat01() * 60f - 30f, random.NextFloat01() * 10f - 5f, random.NextFloat01() * 70f));
                Assert.InRange(plan.LateralShiftMeters, -5f, 5f);
                Assert.True(plan.SpeedCapMps >= 0f, $"plafond {plan.SpeedCapMps}");
                Assert.InRange(plan.AirGripShare, .94f, 1f);
            }
        }
    }

    [Fact(DisplayName = "Course : même suite de vues, mêmes décisions après Reset, sans allocation")]
    public void Reset_repeats_without_allocation()
    {
        Scene scene = new(.8f);
        RacecraftPlan[] first = new RacecraftPlan[100], second = new RacecraftPlan[100];
        scene.Decide((20f, 0f, 45f), (-15f, 1f, 52f));
        scene.Planner.Reset();
        for (int i = 0; i < first.Length; i++) first[i] = scene.Again();
        scene.Planner.Reset();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < second.Length; i++) second[i] = scene.Again();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(first, second);
    }
}

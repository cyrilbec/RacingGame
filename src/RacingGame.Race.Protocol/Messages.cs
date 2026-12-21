using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Race.Protocol;

/// <summary>Identifiant d'un participant : joueur local 0, IA de 1 à 31 (indice d'adversaire + 1).</summary>
public readonly record struct ParticipantId(byte Value)
{
    public const int MaxParticipants = 32;
    public static readonly ParticipantId Local = new(0);
    public static readonly ParticipantId Broadcast = new(254);
    public static readonly ParticipantId Server = new(255);
}

/// <summary>Latence fixe du transport : <see cref="LatencyBatches"/> lots de <see cref="SubStepsPerBatch"/> pas.</summary>
public readonly record struct RaceLinkOptions(int LatencyBatches = 1, int SubStepsPerBatch = 1)
{
    /// <summary>Une latence d'un pas ; <c>default</c> (0 lot) est refusé par le transport.</summary>
    public RaceLinkOptions() : this(1, 1) { }

    public int LatencySteps => LatencyBatches * SubStepsPerBatch;
}

/// <summary>En-tête commun. <c>DeliverAtStep</c> et <c>Sequence</c> sont remplis par le transport.</summary>
public readonly record struct MessageHeader(ParticipantId From, ParticipantId To, long EmitStep, long DeliverAtStep, uint Sequence);

public enum RaceEventKind
{
    Joined = 1, Left = 2, Started = 3,
    /// <summary>Feu allumé ; <c>Value</c> = numéro du feu (1 à 5).</summary>
    LightOn = 4,
    /// <summary>Extinction des feux : le départ.</summary>
    LightsOut = 5,
    LapCompleted = 6, Chequered = 7, Finished = 8, Warning = 9, FalseStart = 10, TrackLimitsPenalty = 11, RaceOver = 12,
    /// <summary>Accusé d'un contact entre deux humains : émis par la cible, relayé au résolveur (<c>Subject</c>) ; <c>Value</c> = numéro d'impulsion, <c>EmitStep</c> = pas où la correction commence.</summary>
    ContactApplied = 13,
    /// <summary>Voiture arrivée en cours de course : aucune paire avec elle n'est résolue jusqu'au pas <c>Value</c> (en pas du serveur ; pas locaux pour la session).</summary>
    Ghosted = 14,
    /// <summary>Tour vérifié par re-simulation du replay du participant (<c>Subject</c>) ; <c>Value</c> = numéro du tour.</summary>
    LapVerified = 15,
    /// <summary>Tour annulé : le replay ne redonne pas les états reçus ; <c>Value</c> = numéro du tour.</summary>
    LapVoided = 16,
    /// <summary>Tours non vérifiés : <c>Value</c> = 0 replay absent, 1 trop gros, 2 refusé, SHA-256 faux ou illisible.</summary>
    LapsUnverified = 17,
}

/// <summary>Phase de la course vue du directeur.</summary>
public enum RacePhase : byte { Free = 0, Grid = 1, Lights = 2, Racing = 3, Finishing = 4, Finished = 5 }

/// <summary>Format de la course : nombre de tours, de 0 à 50 (borné à la construction) ; 0 = partie libre.</summary>
public readonly record struct RaceFormat
{
    public const int MaxLaps = 50;

    public RaceFormat(int laps) => Laps = Math.Clamp(laps, 0, MaxLaps);

    public int Laps { get; }
}

/// <summary>Dernières commandes d'une voiture, réservées à la prédiction.</summary>
public readonly record struct CarControls(float Throttle01, float Brake01, float Clutch01, float SteerRoadWheelRad);

/// <summary>Présentation d'une voiture : champs d'OpponentState hors pose et vitesse linéaire, mêmes types.</summary>
public readonly record struct CarAppearance(
    Vector4 WheelSpeedsRadPerSec, Vector4 WheelSteerRad, Vector4 SuspensionMeters,
    Vector4 WaterSprayKgPerS, Vector4 WaterDepthMeters, float OffRoadShare01, bool WetTarmac, bool BrakeLightOn,
    DamageZoneValues CrushMeters, byte BrokenWheelMask, bool SplitterDetached, bool WingDetached);

public interface IRaceMessage
{
    MessageHeader Header { get; }
}

public readonly record struct CarDescriptionMessage(MessageHeader Header, ParticipantId Car, CarDescription Description) : IRaceMessage;

/// <param name="SampleLagSteps">Steps between the state and the emission: a car that skipped the tick (scheduled at a lower rate) holds the state of its last step. 0 when it stepped at the emission step.</param>
public readonly record struct CarStateMessage(
    MessageHeader Header, ParticipantId Car, VehicleState State, CarControls Controls, CarAppearance Appearance, uint AppliedContactSequence, long SampleLagSteps = 0) : IRaceMessage;

public readonly record struct ContactMessage(
    MessageHeader Header, ParticipantId Resolver, ParticipantId Target, long ContactStep, uint ContactSequence,
    Vector3 LinearImpulseNs, Vector3 AngularImpulseNms, Vector3 PositionShiftMeters) : IRaceMessage;

public readonly record struct TrackEffectsMessage(MessageHeader Header, long FlushStep, int Slot) : IRaceMessage;

public readonly record struct RaceEventMessage(MessageHeader Header, RaceEventKind Kind, ParticipantId Subject, int Value) : IRaceMessage;

public enum ClockKind : byte { Ping = 1, Pong = 2 }

/// <summary>Échange d'horloge (contrat-transport.md, section 5). <c>ClientStep</c> : pas local du client à l'envoi du Ping, rendu tel quel ; <c>ServerStep</c> : pas du serveur à la réponse (0 dans un Ping).</summary>
public readonly record struct ClockMessage(MessageHeader Header, ClockKind Kind, long ClientStep, long ServerStep) : IRaceMessage;

public interface IRaceMessageSink
{
    void OnCarDescription(in CarDescriptionMessage message);
    void OnCarState(in CarStateMessage message);
    void OnContact(in ContactMessage message);
    void OnTrackEffects(in TrackEffectsMessage message);
    void OnRaceEvent(in RaceEventMessage message);
    /// <summary>Classement de la course ; ignoré par défaut. Le receveur qui le lit rend le créneau au pool du serveur.</summary>
    void OnStandings(in StandingsMessage message) { }
    /// <summary>Ping ou Pong ; ignoré par défaut.</summary>
    void OnClock(in ClockMessage message) { }
    /// <summary>Message à charge utile ; <paramref name="payload"/> n'est valable que pendant l'appel. Ignoré par défaut.</summary>
    void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload) { }
}

public interface IRaceConnection
{
    ParticipantId Local { get; }
    int LatencySteps { get; }
    void Post(in CarDescriptionMessage message);
    void Post(in CarStateMessage message);
    void Post(in ContactMessage message);
    void Post(in TrackEffectsMessage message);
    void Post(in RaceEventMessage message);
    void Post(in StandingsMessage message);
    void Post(in ClockMessage message);
    /// <summary>Envoie une charge utile : le transport copie <paramref name="payload"/> avant de rendre la main.</summary>
    void Post(in PayloadMessage message, ReadOnlySpan<byte> payload);
    /// <summary>Livre au sink les messages dont <c>DeliverAtStep</c> ≤ <paramref name="step"/>, dans l'ordre d'émission ; rend leur nombre.</summary>
    int Drain(long step, IRaceMessageSink sink);
    /// <summary>Messages émis par cette extrémité et ignorés faute de place.</summary>
    long Dropped { get; }
}

/// <summary>Serveur local avancé par la session dans le thread de simulation, après le pas du joueur.</summary>
public interface ILocalRaceServer
{
    void AdvanceStep(long step);
}

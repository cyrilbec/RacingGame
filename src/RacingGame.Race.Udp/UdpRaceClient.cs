using System.Net;
using System.Net.Sockets;
using LiteNetLib;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Udp;

/// <summary>État d'une connexion UDP cliente.</summary>
public enum UdpClientState : byte { Connecting = 0, Connected = 1, Disconnected = 2 }

/// <summary>
/// Extrémité cliente UDP (contrat-udp.md, section 2). <see cref="Local"/> est <see cref="ParticipantId.Local"/> jusqu'à l'acceptation (<c>UseKeys</c>), puis le
/// participant attribué ; <c>RemoteRaceClient</c> fait la poignée de main par-dessus.
/// </summary>
public sealed class UdpRaceClient : UdpRaceEndpoint
{
    private readonly NetManager _manager;
    private readonly UdpPump _pump;
    private NetPeer? _server;
    private int _state;
    private ParticipantId _local = ParticipantId.Local;

    public UdpRaceClient(string address, int port, NetworkConditions? conditions = null) : base(1, conditions)
    {
        ArgumentException.ThrowIfNullOrEmpty(address);
        _manager = new NetManager(new Listener(this)) { ChannelsCount = 2, UnsyncedEvents = false };
        // Une adresse locale se lie à la boucle locale : aucune écoute hors de la machine.
        IPAddress bind = IPAddress.TryParse(address, out IPAddress? parsed) && IPAddress.IsLoopback(parsed) ? IPAddress.Loopback : IPAddress.Any;
        if (!_manager.Start(bind, IPAddress.IPv6None, 0)) throw new SocketException((int)SocketError.AddressNotAvailable);
        _manager.Connect(address, port, ConnectionKey);
        _pump = new UdpPump("rg-udp-client", _manager, DrainOutgoing);
        _pump.Start();
    }

    public override ParticipantId Local => _local;

    public UdpClientState State => (UdpClientState)Volatile.Read(ref _state);

    /// <summary>Attend que la connexion soit établie ; faux si elle est refusée ou si le délai passe.</summary>
    public bool WaitConnected(int timeoutMilliseconds) => UdpPump.WaitUntil(() => State != UdpClientState.Connecting, timeoutMilliseconds) && State == UdpClientState.Connected;

    private protected override bool IsServer => false;
    private protected override int AllPeers => 1;
    private protected override int RandomStreamOf(int slot) => 0;
    private protected override int KeySlot(ParticipantId participant) => 0;
    private protected override int Targets(ParticipantId to) => 1;

    private protected override void OnKeys(ParticipantId participant) => _local = participant;

    // Thread de la pompe : rien ne part avant la connexion ; connexion perdue, ce qui est posté est jeté.
    private bool DrainOutgoing()
    {
        bool sent = false;
        UdpClientState state = State;
        if (state == UdpClientState.Connecting) return false;
        while (Outgoing.TryRead(PumpFrame, out _, out int length))
        {
            if (_server is not { } server) continue;
            ReadOnlySpan<byte> frame = PumpFrame.AsSpan(0, length);
            bool isState = frame[0] == (byte)WireKind.CarState;
            try { server.Send(frame, isState ? StateChannel : ReliableChannel, isState ? DeliveryMethod.Unreliable : DeliveryMethod.ReliableOrdered); }
            catch (ArgumentException) { }
            sent = true;
        }
        return sent;
    }

    private void OnConnected(NetPeer peer)
    {
        _server = peer;
        Volatile.Write(ref _state, (int)UdpClientState.Connected);
    }

    private void OnDisconnected()
    {
        _server = null;
        Volatile.Write(ref _state, (int)UdpClientState.Disconnected);
    }

    private void OnReceive(NetPacketReader reader)
    {
        ReadOnlySpan<byte> data = reader.GetRemainingBytesSpan();
        if (data.Length is > 0 and <= WireCodec.MaxFrameBytes)
        {
            if (Incoming.TryWrite(0, data)) _pump.NoteArrival();
            else CountOverflow();
        }
        reader.Recycle();
    }

    public override void Dispose() => _pump.Dispose();

    private sealed class Listener(UdpRaceClient owner) : INetEventListener
    {
        public void OnPeerConnected(NetPeer peer) => owner.OnConnected(peer);
        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) => owner.OnDisconnected();
        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) => owner.OnReceive(reader);
        public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) => reader.Recycle();
        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
        public void OnConnectionRequest(ConnectionRequest request) => request.Reject();
    }
}

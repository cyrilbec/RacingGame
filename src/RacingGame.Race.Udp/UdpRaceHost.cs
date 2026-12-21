using System.Net;
using System.Net.Sockets;
using LiteNetLib;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Udp;

/// <summary>
/// Extrémité serveur UDP (contrat-udp.md, section 2) : écoute, accepte jusqu'à <c>maxPeers</c> clients dont la chaîne de connexion est <see cref="UdpRaceEndpoint.ConnectionKey"/>,
/// leur attribue l'adresse <c>128 + i</c> (la première libre) et route comme <c>SimulatedNetwork</c> : <c>Header.From</c> d'un message reçu est l'adresse du pair.
/// </summary>
public sealed class UdpRaceHost : UdpRaceEndpoint
{
    private readonly NetManager _manager;
    private readonly NetPeer?[] _peers;
    private readonly int[] _epoch = new int[SimulatedNetwork.MaxClients];
    private readonly int[] _epochSeen = new int[SimulatedNetwork.MaxClients];
    private readonly UdpPump _pump;
    private int _connected;

    public UdpRaceHost(IPAddress bind, int port, int maxPeers = SimulatedNetwork.MaxClients, NetworkConditions? conditions = null)
        : base(SimulatedNetwork.MaxClients, conditions)
    {
        ArgumentNullException.ThrowIfNull(bind);
        if (maxPeers is < 1 or > SimulatedNetwork.MaxClients) throw new ArgumentOutOfRangeException(nameof(maxPeers));
        _peers = new NetPeer?[maxPeers];
        _manager = new NetManager(new Listener(this)) { ChannelsCount = 2, UnsyncedEvents = false };
        if (!_manager.Start(bind, IPAddress.IPv6None, port)) throw new SocketException((int)SocketError.AddressAlreadyInUse);
        Port = _manager.LocalPort;
        _pump = new UdpPump("rg-udp-host", _manager, DrainOutgoing);
        _pump.Start();
    }

    public override ParticipantId Local => ParticipantId.Server;

    /// <summary>Port effectif (le port 0 demande un port éphémère).</summary>
    public int Port { get; }

    /// <summary>Adresses des pairs connectés, en masque de bits (bit i : adresse <c>128 + i</c>).</summary>
    public int ConnectedMask => Volatile.Read(ref _connected);

    public int PeerCount => System.Numerics.BitOperations.PopCount((uint)ConnectedMask);

    public bool IsConnected(ParticipantId address) => address.Value >= JoinPayloads.FirstAddress && address.Value < JoinPayloads.FirstAddress + _peers.Length
        && (ConnectedMask & (1 << (address.Value - JoinPayloads.FirstAddress))) != 0;

    /// <summary>Attend que <paramref name="count"/> pairs soient connectés.</summary>
    public bool WaitForPeers(int count, int timeoutMilliseconds) => UdpPump.WaitUntil(() => PeerCount >= count, timeoutMilliseconds);

    private protected override bool IsServer => true;
    private protected override int AllPeers => ConnectedMask;
    private protected override int RandomStreamOf(int slot) => JoinPayloads.FirstAddress + slot;

    private protected override int KeySlot(ParticipantId participant)
    {
        int slot = participant.Value - JoinPayloads.FirstAddress;
        return slot >= 0 && slot < _peers.Length ? slot : -1;
    }

    private protected override int Targets(ParticipantId to)
    {
        if (to == ParticipantId.Broadcast) return ConnectedMask;
        int slot = KeySlot(to);
        return slot < 0 ? -1 : ConnectedMask & (1 << slot);
    }

    // Un pair parti puis remplacé dans la même case change l'époque : ses clés ne valent plus rien.
    private protected override void RefreshPeers()
    {
        for (int i = 0; i < _peers.Length; i++)
        {
            int epoch = Volatile.Read(ref _epoch[i]);
            if (epoch == _epochSeen[i]) continue;
            _epochSeen[i] = epoch;
            ForgetKey(i);
        }
    }

    // Thread de la pompe.
    private bool DrainOutgoing()
    {
        bool sent = false;
        while (Outgoing.TryRead(PumpFrame, out byte tag, out int length))
        {
            ReadOnlySpan<byte> frame = PumpFrame.AsSpan(0, length);
            bool state = frame[0] == (byte)WireKind.CarState;
            byte channel = state ? StateChannel : ReliableChannel;
            DeliveryMethod method = state ? DeliveryMethod.Unreliable : DeliveryMethod.ReliableOrdered;
            try
            {
                if (tag == BroadcastTag) _manager.SendToAll(frame, channel, method, null!);
                else if (tag < _peers.Length && _peers[tag] is { } peer) peer.Send(frame, channel, method);
            }
            catch (ArgumentException) { }
            sent = true;
        }
        return sent;
    }

    private void OnRequest(ConnectionRequest request)
    {
        int slot = Array.IndexOf(_peers, null);
        if (slot < 0) { request.Reject(); return; }
        NetPeer? peer = request.AcceptIfKey(ConnectionKey);
        if (peer is null) return;
        _peers[slot] = peer;
        Interlocked.Increment(ref _epoch[slot]);
        Volatile.Write(ref _connected, _connected | (1 << slot));
    }

    private void OnDisconnected(NetPeer peer)
    {
        int slot = Array.IndexOf(_peers, peer);
        if (slot < 0) return;
        _peers[slot] = null;
        Volatile.Write(ref _connected, _connected & ~(1 << slot));
    }

    private void OnReceive(NetPeer peer, NetPacketReader reader)
    {
        int slot = Array.IndexOf(_peers, peer);
        ReadOnlySpan<byte> data = reader.GetRemainingBytesSpan();
        if (slot >= 0 && data.Length > 0 && data.Length <= PumpFrame.Length)
        {
            if (Incoming.TryWrite((byte)slot, data)) _pump.NoteArrival();
            else CountOverflow();
        }
        reader.Recycle();
    }

    public override void Dispose() => _pump.Dispose();

    private sealed class Listener(UdpRaceHost owner) : INetEventListener
    {
        public void OnPeerConnected(NetPeer peer) { }
        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) => owner.OnDisconnected(peer);
        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }
        public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) => owner.OnReceive(peer, reader);
        public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) => reader.Recycle();
        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
        public void OnConnectionRequest(ConnectionRequest request) => owner.OnRequest(request);
    }
}

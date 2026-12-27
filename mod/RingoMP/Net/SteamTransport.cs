using Serilog;
using Steamworks;

namespace RingoMP.Net
{
    /// Steam's networking sockets carry both kinds of packet over one connection,
    /// through its relays when the players cannot reach each other directly. They
    /// also speak plain IP, which is how games on one Steam account test all of
    /// this: an account cannot open a P2P connection to itself.
    /// A host takes a connection from each player who joins, up to the room's size;
    /// the joining side keeps dialling until its link is back.
    public sealed unsafe class SteamTransport : ITransport
    {
        public const int HostLink = 0;
        const int MaxMessagesPerUpdate = 64;
        const int VirtualPort = 0;
        const int CloseReason = 0;
        const double RetrySeconds = 3;

        readonly ILogger log;
        readonly Queue<(byte[] Packet, int Link)> inbox = new();
        readonly IntPtr[] messages = new IntPtr[MaxMessagesPerUpdate];
        readonly Callback<SteamNetConnectionStatusChangedCallback_t> statusChanged;
        readonly Func<HSteamNetConnection>? dial;
        readonly Func<CSteamID, bool>? mayConnect;
        readonly int maxLinks;
        readonly bool localTest;
        readonly HSteamListenSocket listener = HSteamListenSocket.Invalid;
        // A link is known from the moment it is accepted or dialled, and up once connected.
        readonly Dictionary<HSteamNetConnection, int> links = [];
        readonly Dictionary<int, ulong> identities = [];
        readonly HashSet<int> up = [];
        double retryIn;
        bool dialling = true;

        public bool Connected => up.Count > 0;

        public IReadOnlyCollection<int> Links => up;

        /// The authenticated identity supplied by Steam. Local IP tests have none.
        public ulong Identity(int link) => identities.GetValueOrDefault(link);

        /// A measured round trip to this machine. Clients only have a direct
        /// connection to the host, so no estimate is shown for other clients.
        public int? PingMs(int link)
        {
            foreach (var (connection, slot) in links)
            {
                if (slot != link || !up.Contains(slot))
                {
                    continue;
                }
                var status = new SteamNetConnectionRealTimeStatus_t();
                var lane = new SteamNetConnectionRealTimeLaneStatus_t();
                if (SteamNetworkingSockets.GetConnectionRealTimeStatus(connection, ref status, 0, ref lane)
                    == EResult.k_EResultOK && status.m_nPing >= 0)
                {
                    return status.m_nPing;
                }
            }
            return null;
        }

        SteamTransport(ILogger log, Func<HSteamListenSocket>? listen, Func<HSteamNetConnection>? dial,
            Func<CSteamID, bool>? mayConnect, int maxLinks, bool localTest = false)
        {
            this.log = log;
            this.dial = dial;
            this.mayConnect = mayConnect;
            this.maxLinks = maxLinks;
            this.localTest = localTest;
            statusChanged = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatusChanged);
            if (listen != null)
            {
                listener = listen();
                log.Information("RINGO listening: {ok}", listener != HSteamListenSocket.Invalid);
            }
        }

        public static SteamTransport HostP2P(ILogger log, Func<CSteamID, bool> mayConnect, int maxPlayers)
        {
            SteamNetworkingUtils.InitRelayNetworkAccess();
            return new SteamTransport(log, () => SteamNetworkingSockets.CreateListenSocketP2P(VirtualPort, 0, null), null, mayConnect, maxPlayers - 1);
        }

        public static SteamTransport JoinP2P(ILogger log, CSteamID host)
        {
            SteamNetworkingUtils.InitRelayNetworkAccess();
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(host);
            return new SteamTransport(log, null, () => SteamNetworkingSockets.ConnectP2P(ref identity, VirtualPort, 0, null), null, 1);
        }

        public static SteamTransport HostIp(ILogger log, ushort port, float lossPercent, int lagMs, int maxPlayers)
        {
            var address = Address("127.0.0.1", port);
            var options = TestOptions(lossPercent, lagMs);
            return new SteamTransport(log, () => SteamNetworkingSockets.CreateListenSocketIP(ref address, options.Length, options),
                null, null, maxPlayers - 1, localTest: true);
        }

        public static SteamTransport JoinIp(ILogger log, string host, ushort port, float lossPercent, int lagMs)
        {
            var address = Address(host, port);
            var options = TestOptions(lossPercent, lagMs);
            return new SteamTransport(log, null, () => SteamNetworkingSockets.ConnectByIPAddress(ref address, options.Length, options),
                null, 1, localTest: true);
        }

        static SteamNetworkingIPAddr Address(string host, ushort port)
        {
            var address = new SteamNetworkingIPAddr();
            address.Clear();
            address.ParseString($"{host}:{port}");
            return address;
        }

        /// Games on one account have the same identity, so IP links skip
        /// authentication. Simulated loss and lag only exist as global settings.
        static SteamNetworkingConfigValue_t[] TestOptions(float lossPercent, int lagMs)
        {
            SetGlobal(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLoss_Send,
                ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Float, BitConverter.SingleToInt32Bits(lossPercent));
            SetGlobal(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLag_Send,
                ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32, lagMs);
            return
            [
                new()
                {
                    m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_IP_AllowWithoutAuth,
                    m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
                    m_val = new SteamNetworkingConfigValue_t.OptionValue { m_int32 = 1 },
                },
            ];
        }

        static void SetGlobal(ESteamNetworkingConfigValue setting, ESteamNetworkingConfigDataType type, int bits)
        {
            SteamNetworkingUtils.SetConfigValue(setting, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global,
                IntPtr.Zero, type, (IntPtr)(&bits));
        }

        public bool Listening => listener != HSteamListenSocket.Invalid;

        void OnStatusChanged(SteamNetConnectionStatusChangedCallback_t change)
        {
            switch (change.m_info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    Accept(change);
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (links.TryGetValue(change.m_hConn, out var link))
                    {
                        log.Information("RINGO link {l} up", link);
                        up.Add(link);
                    }
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    // What arrived before the close still counts: a goodbye, for one.
                    if (links.TryGetValue(change.m_hConn, out var closing))
                    {
                        log.Information("RINGO link closed: {reason}", change.m_info.m_szEndDebug);
                        Drain(change.m_hConn, closing);
                        SteamNetworkingSockets.CloseConnection(change.m_hConn, CloseReason, null, false);
                        Lose(change.m_hConn);
                    }
                    break;
            }
        }

        void Accept(SteamNetConnectionStatusChangedCallback_t change)
        {
            // Callbacks are shared between current, retiring and unrelated sockets.
            if (!Listening || change.m_info.m_hListenSocket != listener)
            {
                return;
            }
            var identity = change.m_info.m_identityRemote.GetSteamID();
            if (links.Count >= maxLinks || mayConnect != null && (!mayConnect(identity) || identities.ContainsValue(identity.m_SteamID)))
            {
                log.Information("RINGO turned a connection away, {n} of {m} links taken", links.Count, maxLinks);
                SteamNetworkingSockets.CloseConnection(change.m_hConn, CloseReason, null, false);
                return;
            }
            // Players are numbered from 1, the host being 0; a free number is reused.
            var link = 1;
            while (links.ContainsValue(link))
            {
                link++;
            }
            if (SteamNetworkingSockets.AcceptConnection(change.m_hConn) != EResult.k_EResultOK)
            {
                SteamNetworkingSockets.CloseConnection(change.m_hConn, CloseReason, null, false);
                return;
            }
            links[change.m_hConn] = link;
            if (mayConnect != null)
            {
                identities[link] = identity.m_SteamID;
            }
        }

        void Lose(HSteamNetConnection connection)
        {
            if (links.Remove(connection, out var link))
            {
                up.Remove(link);
                identities.Remove(link);
                retryIn = RetrySeconds;
            }
        }

        public void Update(double dt)
        {
            // SteamLobby owns the global callback pump in a regular game.
            // The local IP test harness runs without a lobby.
            if (localTest)
            {
                SteamAPI.RunCallbacks();
            }
            SteamNetworkingSockets.RunCallbacks();
            if (dial != null && dialling && links.Count == 0)
            {
                retryIn -= dt;
                if (retryIn <= 0)
                {
                    retryIn = RetrySeconds;
                    var connection = dial();
                    if (connection != HSteamNetConnection.Invalid)
                    {
                        links[connection] = HostLink;
                    }
                }
            }
            foreach (var (connection, link) in links)
            {
                Receive(connection, link);
            }
        }

        int Receive(HSteamNetConnection connection, int link)
        {
            var count = SteamNetworkingSockets.ReceiveMessagesOnConnection(connection, messages, MaxMessagesPerUpdate);
            for (var i = 0; i < count; i++)
            {
                try
                {
                    var message = SteamNetworkingMessage_t.FromIntPtr(messages[i]);
                    if (message.m_cbSize is > 0 and <= Packet.MaxBytes)
                    {
                        var packet = new byte[message.m_cbSize];
                        System.Runtime.InteropServices.Marshal.Copy(message.m_pData, packet, 0, packet.Length);
                        inbox.Enqueue((packet, link));
                    }
                }
                finally
                {
                    SteamNetworkingMessage_t.Release(messages[i]);
                }
            }
            return count;
        }

        void Drain(HSteamNetConnection connection, int link)
        {
            while (Receive(connection, link) > 0)
            {
            }
        }

        public void Send(int link, byte[] packet, bool reliable)
        {
            if (!up.Contains(link))
            {
                return;
            }
            var flags = reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle : Constants.k_nSteamNetworkingSend_UnreliableNoDelay;
            foreach (var (connection, other) in links)
            {
                if (other == link)
                {
                    fixed (byte* data = packet)
                    {
                        SteamNetworkingSockets.SendMessageToConnection(connection, (IntPtr)data, (uint)packet.Length, flags, out _);
                    }
                    return;
                }
            }
        }

        public bool TryReceive(out byte[] packet, out int link)
        {
            if (inbox.TryDequeue(out var next))
            {
                (packet, link) = next;
                return true;
            }
            packet = [];
            link = 0;
            return false;
        }

        /// For tests: cuts every link the way a network failure would. A player who
        /// joined stops dialling too when it is for good.
        public void Cut(bool forGood)
        {
            foreach (var connection in links.Keys.ToList())
            {
                SteamNetworkingSockets.CloseConnection(connection, CloseReason, null, false);
                Lose(connection);
            }
            dialling = !forGood;
        }

        public void Dispose()
        {
            statusChanged.Dispose();
            foreach (var connection in links.Keys)
            {
                SteamNetworkingSockets.CloseConnection(connection, CloseReason, null, false);
            }
            if (Listening)
            {
                SteamNetworkingSockets.CloseListenSocket(listener);
            }
        }
    }
}

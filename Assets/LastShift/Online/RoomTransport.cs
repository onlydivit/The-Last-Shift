using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace LastShift.Online
{
    public sealed class RoomTransport : MonoBehaviour
    {
        public const int MaximumPlayers = 8;

        private const string CommandMessage = "LastShift.Command.v1";
        private const string SnapshotMessage = "LastShift.Snapshot.v1";
        private const int MaxCommandBytes = 1024;
        private const int MaxSnapshotBytes = 24 * 1024;
        private const float ConnectionTimeout = 15f;

        private readonly List<ulong> clientIds = new List<ulong>(MaximumPlayers);
        private readonly HashSet<ulong> pendingClients = new HashSet<ulong>();
        private NetworkManager manager;
        private CustomMessagingManager messaging;
        private ISession session;
        private ISession savingJoinLockFor;
        private Task leaveTask;
        private string pendingConnectionError;
        private string pendingRoomLoss;
        private bool starting;
        private bool closing;
        private bool hosting;
        private bool joinLocked;
        private bool connected;
        private ulong localClientId;

        public bool IsHost => connected && hosting;
        public bool IsConnected => connected;
        public ulong LocalClientId => localClientId;
        public IReadOnlyList<ulong> ClientIds => clientIds;
        public string JoinCode { get; private set; } = string.Empty;

        public event Action<ulong, string> CommandReceived;
        public event Action<string> SnapshotReceived;
        public event Action RosterChanged;
        public event Action<string> RoomLost;
        public event Action<ulong> ClientDeparted;

        public async Task<string> HostAsync()
        {
            // Use only service-issued codes, so every displayed invitation resolves
            // directly to a private session and collisions are handled by the service.
            for (int attempt = 0; attempt < 6; attempt++)
            {
                await ConnectAsync(true, string.Empty);
                if (IsRoomCode(JoinCode)) return JoinCode;
                await LeaveAsync();
            }
            throw new InvalidOperationException("Could not reserve a mixed six-character invitation. Try again.");
        }

        public static bool IsRoomCode(string code)
        {
            if (code == null || code.Length != 6) return false;
            bool letters = false, digits = false;
            foreach (char c in code)
            {
                if (c >= 'A' && c <= 'Z') letters = true;
                else if (c >= '0' && c <= '9') digits = true;
                else return false;
            }
            return letters && digits;
        }

        public Task JoinAsync(string code)
        {
            string normalized = code?.Trim().ToUpperInvariant();
            if (!IsRoomCode(normalized))
                throw new ArgumentException("Enter the room code shared by the host.", nameof(code));

            return ConnectAsync(false, normalized);
        }

        public Task LeaveAsync()
        {
            if (starting)
                throw new InvalidOperationException("Wait for the room connection to finish.");

            if (leaveTask == null || leaveTask.IsCompleted)
                leaveTask = CloseRoomAsync();

            return leaveTask;
        }

        public void SetJoinLocked(bool locked)
        {
            if (!IsHost || joinLocked == locked)
                return;

            // The approval callback applies this immediately while the lobby change is in flight.
            joinLocked = locked;
            if (savingJoinLockFor != session)
                SaveJoinLockAsync();
        }

        public void SendCommand(string json)
        {
            if (!IsConnected || string.IsNullOrEmpty(json))
                return;

            if (IsHost)
            {
                if (Encoding.UTF8.GetByteCount(json) <= MaxCommandBytes)
                    CommandReceived?.Invoke(localClientId, json);
                return;
            }

            Send(CommandMessage, NetworkManager.ServerClientId, json, MaxCommandBytes,
                NetworkDelivery.ReliableSequenced);
        }

        public void SendSnapshot(ulong recipient, string json)
        {
            if (!IsHost || !clientIds.Contains(recipient) || string.IsNullOrEmpty(json))
                return;

            if (recipient == localClientId)
            {
                SnapshotReceived?.Invoke(json);
                return;
            }

            Send(SnapshotMessage, recipient, json, MaxSnapshotBytes,
                NetworkDelivery.ReliableFragmentedSequenced);
        }

        private async Task ConnectAsync(bool host, string code)
        {
            if (starting || closing || connected || session != null)
                throw new InvalidOperationException("Close the current room before connecting to another one.");

            starting = true;
            hosting = host;
            pendingConnectionError = null;
            pendingRoomLoss = null;

            try
            {
                if (string.IsNullOrWhiteSpace(Application.cloudProjectId))
                    throw new InvalidOperationException("Private rooms need a Unity Cloud project. Link this project in Project Settings → Services.");
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();

                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();

                EnsureNetworkManager();
                var network = new NetworkOptions { RelayProtocol = RelayProtocol.WSS };
                manager.GetComponent<UnityTransport>().UseWebSockets = true;
                if (host)
                {
                    var options = new SessionOptions
                    {
                        Name = "The Last Shift",
                        MaxPlayers = MaximumPlayers,
                        IsPrivate = true
                    }.WithRelayNetwork().WithNetworkOptions(network);

                    session = await MultiplayerService.Instance.CreateSessionAsync(options);
                }
                else
                {
                    var options = new JoinSessionOptions().WithNetworkOptions(network);
                    session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code, options);
                }

                session.RemovedFromSession += OnRemovedFromSession;
                session.SessionHostChanged += OnSessionHostChanged;
                JoinCode = session.Code;
                await WaitForConnectionAsync();
            }
            catch
            {
                await CloseRoomAsync();
                throw;
            }
            finally
            {
                starting = false;
            }
        }

        private void EnsureNetworkManager()
        {
            if (manager != null)
                return;

            var networkObject = new GameObject("Last Shift Network");
            var transport = networkObject.AddComponent<UnityTransport>();

            manager = networkObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ConnectionApproval = true,
                ProtocolVersion = ShiftGame.Protocol,
                TickRate = 30
            };
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            manager.OnTransportFailure += OnTransportFailure;
        }

        private async Task WaitForConnectionAsync()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + ConnectionTimeout;
            while (!connected && pendingConnectionError == null && Time.realtimeSinceStartupAsDouble < deadline)
                await Awaitable.NextFrameAsync();

            if (!connected)
                throw new InvalidOperationException(pendingConnectionError ?? "The Relay connection timed out.");
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            ulong clientId = request.ClientNetworkId;
            bool localHost = clientId == NetworkManager.ServerClientId;
            bool roomHasSpace = clientIds.Count + pendingClients.Count < MaximumPlayers;
            response.Approved = localHost || (!joinLocked && !closing && roomHasSpace);
            response.CreatePlayerObject = false;
            response.Pending = false;
            if (!response.Approved)
                response.Reason = joinLocked ? "A shift is already in progress." : "The room is full or closing.";
            else if (!localHost)
                pendingClients.Add(clientId);
        }

        private void OnClientConnected(ulong clientId)
        {
            if (closing)
                return;

            if (clientId == manager.LocalClientId)
            {
                messaging = manager.CustomMessagingManager;
                messaging.RegisterNamedMessageHandler(CommandMessage, ReceiveCommand);
                messaging.RegisterNamedMessageHandler(SnapshotMessage, ReceiveSnapshot);
                localClientId = clientId;
                connected = true;
            }

            if (hosting && !clientIds.Contains(clientId))
            {
                pendingClients.Remove(clientId);
                if (clientId != NetworkManager.ServerClientId && joinLocked)
                {
                    manager.DisconnectClient(clientId, "A shift is already in progress.");
                    return;
                }

                clientIds.Add(clientId);
                RosterChanged?.Invoke();
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            pendingClients.Remove(clientId);
            if (closing)
                return;

            if (!hosting || clientId == NetworkManager.ServerClientId)
            {
                string reason = manager.DisconnectReason;
                QueueRoomLoss(string.IsNullOrEmpty(reason) ? "The connection to the room ended." : reason);
                return;
            }

            if (clientIds.Remove(clientId))
            {
                ClientDeparted?.Invoke(clientId);
                RosterChanged?.Invoke();
            }
        }

        private void OnRemovedFromSession() => QueueRoomLoss("The room is closed.");

        private void OnSessionHostChanged(string _) => QueueRoomLoss("The original host left the room.");

        private void OnTransportFailure() => QueueRoomLoss("Relay could no longer maintain the connection.");

        private void QueueRoomLoss(string reason)
        {
            if (closing || (!starting && !connected))
                return;

            connected = false;
            if (starting)
                pendingConnectionError = reason;
            else
                pendingRoomLoss = reason;
        }

        private async void Update()
        {
            if (pendingRoomLoss == null)
                return;

            string reason = pendingRoomLoss;
            pendingRoomLoss = null;
            Task cleanup = LeaveAsync();
            RoomLost?.Invoke(reason);
            await cleanup;
        }

        private async void SaveJoinLockAsync()
        {
            ISession activeSession = session;
            if (activeSession == null)
                return;

            savingJoinLockFor = activeSession;
            try
            {
                IHostSession host = activeSession.AsHost();
                bool requested;
                do
                {
                    requested = joinLocked;
                    host.IsLocked = requested;
                    await host.SavePropertiesAsync();
                }
                while (activeSession == session && requested != joinLocked);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Could not update the room lock in Unity Services: {error.Message}");
            }
            finally
            {
                if (savingJoinLockFor == activeSession)
                    savingJoinLockFor = null;
            }
        }

        private async Task CloseRoomAsync()
        {
            closing = true;
            connected = false;
            ISession activeSession = session;
            session = null;
            try
            {
                if (activeSession != null)
                {
                    activeSession.RemovedFromSession -= OnRemovedFromSession;
                    activeSession.SessionHostChanged -= OnSessionHostChanged;
                    if (hosting && activeSession.IsHost)
                        await activeSession.AsHost().DeleteAsync();
                    else
                        await activeSession.LeaveAsync();
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Could not close the session in Unity Services: {error.Message}");
            }
            finally
            {
                messaging?.UnregisterNamedMessageHandler(CommandMessage);
                messaging?.UnregisterNamedMessageHandler(SnapshotMessage);
                messaging = null;

                if (manager != null && manager.IsListening && !manager.ShutdownInProgress)
                    manager.Shutdown(true);

                while (manager != null && manager.ShutdownInProgress && Application.isPlaying)
                    await Awaitable.NextFrameAsync();

                hosting = false;
                joinLocked = false;
                localClientId = 0;
                JoinCode = string.Empty;
                pendingClients.Clear();
                clientIds.Clear();
                closing = false;
                RosterChanged?.Invoke();
            }
        }

        private void Send(string message, ulong recipient, string json, int limit, NetworkDelivery delivery)
        {
            if (messaging == null)
                return;

            int byteCount = Encoding.UTF8.GetByteCount(json);
            if (byteCount > limit)
            {
                Debug.LogWarning($"{message} exceeded its {limit}-byte limit.");
                return;
            }

            using var writer = new FastBufferWriter(byteCount, Allocator.Temp);
            writer.WriteBytesSafe(Encoding.UTF8.GetBytes(json));
            messaging.SendNamedMessage(message, recipient, writer, delivery);
        }

        private void ReceiveCommand(ulong sender, FastBufferReader reader)
        {
            if (IsHost && clientIds.Contains(sender) && TryRead(reader, MaxCommandBytes, out string json))
                CommandReceived?.Invoke(sender, json);
        }

        private void ReceiveSnapshot(ulong sender, FastBufferReader reader)
        {
            if (IsConnected && !IsHost && sender == NetworkManager.ServerClientId &&
                TryRead(reader, MaxSnapshotBytes, out string json))
                SnapshotReceived?.Invoke(json);
        }

        private static bool TryRead(FastBufferReader reader, int limit, out string json)
        {
            json = null;
            int byteCount = reader.Length - reader.Position;
            if (byteCount <= 0 || byteCount > limit)
                return false;

            var bytes = new byte[byteCount];
            reader.ReadBytesSafe(ref bytes, byteCount);
            json = Encoding.UTF8.GetString(bytes);
            return true;
        }

        private void OnDestroy()
        {
            if (session != null && !starting)
                _ = LeaveAsync();

            if (manager != null)
            {
                manager.OnClientConnectedCallback -= OnClientConnected;
                manager.OnClientDisconnectCallback -= OnClientDisconnected;
                manager.OnTransportFailure -= OnTransportFailure;
                Destroy(manager.gameObject);
            }
        }
    }
}

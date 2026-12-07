using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LastShift.Online;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace LastShift
{
    public sealed class ShiftGame : MonoBehaviour
    {
        internal const int Protocol = 6;
        private const float SnapshotInterval = 0.10f;
        private const float MoveInterval = 0.075f;
        private const float MoveExpiry = 0.5f;
        private const float HelloInterval = 0.75f;

        private ShiftHud hud;
        private HotelView hotel;
        private RoomTransport room;
        private MatchRules rules;
        private MatchSnapshot snapshot;
        private AudioSource shrinkCueSource;
        private float shrinkCueUntil;
        private readonly Dictionary<ulong, PlayerSeat> seats = new();
        private readonly Dictionary<int, float> movingUntil = new();
        private readonly List<int> stopped = new();
        private PlayerSeat[] practiceSeats;
        private int practiceIndex;
        private int nextSeatId = 1;
        private bool practice;
        private bool online;
        private bool changingRoom;
        private bool checkedIn;
        private string displayName;
        private string roomCode;
        private float nextSnapshot;
        private float nextMove;
        private float nextHello;
        private Vector2 sentMove;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<ShiftGame>() != null)
                return;
            var root = new GameObject("The Last Shift");
            root.AddComponent<ShiftGame>();
        }

        private void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            if (Application.isMobilePlatform)
            {
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }

            hotel = gameObject.AddComponent<HotelView>();
            hotel.Initialize();
            if (FindAnyObjectByType<AudioListener>() == null)
                hotel.ViewCamera.gameObject.AddComponent<AudioListener>();
            shrinkCueSource = gameObject.AddComponent<AudioSource>();
            shrinkCueSource.clip = Resources.Load<AudioClip>("ShrinkThroughWall");
            shrinkCueSource.playOnAwake = false;
            shrinkCueSource.spatialBlend = 0;
            shrinkCueSource.volume = 0.48f;
            room = gameObject.AddComponent<RoomTransport>();
            room.CommandReceived += HandleCommand;
            room.SnapshotReceived += HandleSnapshot;
            room.RosterChanged += SendHostState;
            room.ClientDeparted += HandleDeparture;
            room.RoomLost += HandleRoomLost;

            hud = new ShiftHud(transform);
            hud.Host += name => _ = EnterRoom(name, null);
            hud.Join += (name, code) => _ = EnterRoom(name, code);
            hud.Practice += StartPractice;
            hud.StartMatch += StartOnlineMatch;
            hud.Leave += () => _ = LeaveRoom();
            hud.SwitchSeat += SwitchPracticeSeat;
            hud.Interact += () => SendAction(new MatchAction(ActionKind.Interact, FindInteraction(out _)));
            hud.Capture += () => SendAction(new MatchAction(ActionKind.Capture, FindCapture()));
            hud.Act += SendAction;
        }

        private void Update()
        {
            hud?.TickOpening(hotel);
            float now = Time.unscaledTime;
            if (rules != null)
            {
                ExpireMovement(now);
                rules.Tick(Time.unscaledDeltaTime);
                if (now >= nextSnapshot)
                {
                    nextSnapshot = now + SnapshotInterval;
                    if (practice)
                        ReceiveMatchState(rules.SnapshotFor(practiceSeats[practiceIndex].Id));
                    else
                        SendHostState();
                }
            }
            else if (online && !room.IsHost && !checkedIn && snapshot == null && now >= nextHello)
            {
                nextHello = now + HelloInterval;
                SendHello();
            }

            if (snapshot == null)
                return;

            if (practice && !hud.IsTyping && Input.GetKeyDown(KeyCode.Tab))
                SwitchPracticeSeat();

            int nearby = FindInteraction(out string instruction);
            int capture = FindCapture();
            bool touch = Application.isMobilePlatform || Input.touchSupported;
            hud.SetMatch(snapshot, practice, instruction, nearby != 0, capture != 0, touch,
                now < shrinkCueUntil);
            hotel.Render(snapshot);

            if (snapshot.Phase != MatchPhase.Work || hud.IsTyping || changingRoom)
                return;

            if (Input.GetKeyDown(KeyCode.E) && nearby != 0)
                SendAction(new MatchAction(ActionKind.Interact, nearby));
            if (Input.GetKeyDown(KeyCode.Q) && capture != 0)
                SendAction(new MatchAction(ActionKind.Capture, capture));
            if (Input.GetKeyDown(KeyCode.G) && snapshot.AmCarrier)
                SendAction(new MatchAction(ActionKind.Distraction));
            if (Input.GetKeyDown(KeyCode.F) && snapshot.CanMaskBadge)
                SendAction(new MatchAction(ActionKind.MaskBadge));
            if (Input.GetKeyDown(KeyCode.H))
                SendAction(new MatchAction(ActionKind.Distress, 0));
            if (Input.GetKeyDown(KeyCode.J))
                SendAction(new MatchAction(ActionKind.Stall));

            Vector2 movement = ReadMovement();
            if (now >= nextMove && (movement != Vector2.zero || sentMove != Vector2.zero))
            {
                nextMove = now + MoveInterval;
                sentMove = movement;
                Submit(new ClientPacket { Kind = CommandKind.Move, X = movement.x, Z = movement.y });
            }
        }

        private Vector2 ReadMovement()
        {
            Vector2 move = hud.TouchMove;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1;
            move = Vector2.ClampMagnitude(move, 1);
            if (hotel.ViewCamera == null)
                return move;
            Vector3 right = hotel.ViewCamera.transform.right;
            Vector3 forward = hotel.ViewCamera.transform.forward;
            var rightXZ = new Vector2(right.x, right.z);
            var forwardXZ = new Vector2(forward.x, forward.z);
            return Vector2.ClampMagnitude(rightXZ.normalized * move.x + forwardXZ.normalized * move.y, 1);
        }

        private int FindInteraction(out string instruction)
        {
            instruction = "Open Work orders to see where jobs are posted.";
            if(snapshot?.Tower!=null){var opts=snapshot.Tower.Options; int chosen=hud.NearbyAction(opts); instruction=chosen==0?snapshot.Tower.Hint:Array.Find(opts,o=>o.Id==chosen).Label; return chosen;}
            if (snapshot == null || snapshot.Phase != MatchPhase.Work)
                return 0;
            PlayerView me = LocalPlayer();
            if (me == null || me.State != PlayerState.Active)
                return 0;
            int target = 0;
            float best = float.PositiveInfinity;
            foreach (StationView station in snapshot.Stations)
            {
                StationDefinition definition = HotelLayout.FindStation(station.Id);
                if (definition == null)
                    continue;
                float distance = DistanceSquared(me, definition.X, definition.Z);
                if (station.Active && (station.Id == HotelLayout.EntranceId || station.Id == HotelLayout.RitualId) &&
                    HotelLayout.CanReach(me.X, me.Z, definition.X, definition.Z, definition.Range))
                {
                    instruction = station.Id == HotelLayout.EntranceId ? "Enter lair" : "Deliver hostage";
                    return station.Id;
                }
                if (distance >= best || !station.Active ||
                    !HotelLayout.CanReach(me.X, me.Z, definition.X, definition.Z, definition.Range))
                    continue;
                best = distance;
                target = station.Id;
                instruction = definition.Name;
            }
            foreach (BelongingView clue in snapshot.Belongings)
            {
                if (clue.Inspected || !HotelLayout.CanReach(me.X, me.Z, clue.X, clue.Z, HotelLayout.BelongingRange))
                    continue;
                instruction = "Inspect the personal item left here.";
                return clue.Id;
            }

            if (target == 0 && snapshot.AmCarrier)
                instruction = snapshot.DistractionRemaining > 0
                    ? HotelLayout.IsLair(me.X, me.Z) ? "Go to the ritual circle and deliver the hostage."
                        : "Enter the stair at the far end of Maintenance."
                    : snapshot.CanTriggerDistraction ? "Carry to Maintenance. Use Emergency near the stair."
                    : "The lair has closed. The hostage will break free when the spell expires.";
            else if (target == 0 && snapshot.KnowEntrance && !snapshot.HasAccessItem && !snapshot.AmConspirator)
                instruction = "Find the access item so you can enter the lair after the emergency.";
            else if (target == 0 && snapshot.KnowEntrance && snapshot.HasAccessItem && !snapshot.AmConspirator)
                instruction = "Check the lair entrance after the emergency ends.";
            else if (target == 0 && snapshot.BadgeMasked)
                instruction = "Your next Maintenance entry will be logged without your name.";
            else if (target == 0 && snapshot.AmConspirator && !HotelLayout.IsLair(me.X, me.Z))
                instruction = "Lair: far end of Maintenance. Shrink a coworker, then use Emergency.";
            return target;
        }

        private int FindCapture()
        {
            if (snapshot?.CaptureTargets == null || snapshot.CaptureTargets.Length == 0)
                return 0;
            PlayerView me = LocalPlayer();
            if (me == null || me.State != PlayerState.Active)
                return 0;
            float best = HotelLayout.CaptureRange * HotelLayout.CaptureRange;
            int target = 0;
            foreach (PlayerView candidate in snapshot.Players)
            {
                if (Array.IndexOf(snapshot.CaptureTargets, candidate.Id) < 0)
                    continue;
                float distance = DistanceSquared(me, candidate.X, candidate.Z);
                if (distance > best)
                    continue;
                best = distance;
                target = candidate.Id;
            }
            return target;
        }

        private PlayerView LocalPlayer() => Array.Find(snapshot.Players, player => player.Id == snapshot.MyId);

        private static float DistanceSquared(PlayerView player, float x, float z)
        {
            float dx = player.X - x;
            float dz = player.Z - z;
            return dx * dx + dz * dz;
        }

        private async Task EnterRoom(string name, string code)
        {
            if (changingRoom)
                return;
            if (code != null && !RoomTransport.IsRoomCode(code))
            {
                hud.SetMenu("Enter six letters and numbers, including at least one of each.");
                return;
            }
            displayName = name;
            changingRoom = true;
            hud.SetMenu(code == null ? "Creating a private room…" : "Joining the private room…", true);
            try
            {
                if (code == null)
                    roomCode = await room.HostAsync();
                else
                {
                    await room.JoinAsync(code);
                    roomCode = code;
                }
                if (!room.IsConnected)
                    throw new InvalidOperationException("The game could not connect to the room.");
                online = true;
                hud.SetLobby(roomCode, Array.Empty<PlayerSeat>(), room.IsHost, "Waiting for staff to connect.");
                SendHello();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ResetSession();
                string reason = exception is SessionException sessionError
                    ? sessionError.Error switch {
                        SessionError.SessionNotFound or SessionError.SessionDeleted => "Room not found. Check the code and make sure the host still has the room open.",
                        SessionError.RateLimitExceeded => "Too many room requests. Wait a moment and try again.",
                        _ => $"Unity multiplayer could not connect ({sessionError.Error})."
                    }
                    : exception.GetBaseException().Message;
                hud.SetMenu(reason);
            }
            finally
            {
                changingRoom = false;
            }
        }

        private void SendHello()
        {
            room.SendCommand(JsonUtility.ToJson(new ClientPacket { Kind = CommandKind.Hello, Name = displayName, CharacterId = hud.SelectedCharacter }));
        }

        private void StartPractice()
        {
            practice = true;
            practiceSeats = new PlayerSeat[4];
            for (int i = 0; i < practiceSeats.Length; i++)
            {
                int character = (hud.SelectedCharacter + i) % CharacterCast.Count;
                practiceSeats[i] = new PlayerSeat(i + 1, CharacterCast.Name(character), character);
            }
            practiceIndex = 0;
            rules = new MatchRules(practiceSeats, UnityEngine.Random.Range(1, int.MaxValue),new MatchSettings{FourLevels=true});
            snapshot = rules.SnapshotFor(practiceSeats[0].Id);
        }

        private void SwitchPracticeSeat()
        {
            if (!practice || rules == null || snapshot?.Phase == MatchPhase.Finished)
                return;
            int oldSeat = practiceSeats[practiceIndex].Id;
            rules.SetMovement(oldSeat, 0, 0);
            movingUntil.Remove(oldSeat);
            sentMove = Vector2.zero;
            practiceIndex = (practiceIndex + 1) % practiceSeats.Length;
            ReceiveMatchState(rules.SnapshotFor(practiceSeats[practiceIndex].Id));
        }

        private void StartOnlineMatch()
        {
            if (!online || !room.IsHost || rules != null || seats.Count < 4 || seats.Count > 8 ||
                seats.Count != room.ClientIds.Count)
                return;
            room.SetJoinLocked(true);
            rules = new MatchRules(Roster(), UnityEngine.Random.Range(1, int.MaxValue),new MatchSettings{FourLevels=true});
            SendHostState();
        }

        private void SendAction(MatchAction action)
        {
            if (snapshot == null || changingRoom)
                return;
            if ((action.Kind == ActionKind.Capture || action.Kind == ActionKind.Interact) && action.Target == 0)
                return;
            Submit(new ClientPacket { Kind = CommandKind.Action, Action = action });
        }

        private void Submit(ClientPacket packet)
        {
            if (practice)
            {
                ApplyPacket(practiceSeats[practiceIndex].Id, packet);
                ReceiveMatchState(rules.SnapshotFor(practiceSeats[practiceIndex].Id));
            }
            else if (online && room.IsConnected)
                room.SendCommand(JsonUtility.ToJson(packet));
        }

        private void HandleCommand(ulong sender, string json)
        {
            if (!online || !room.IsHost)
                return;
            ClientPacket packet = Parse<ClientPacket>(json);
            if (packet == null || packet.Version != Protocol)
                return;
            if (packet.Kind == CommandKind.Hello)
            {
                if (rules == null && !seats.ContainsKey(sender) && seats.Count < 8 && Connected(sender))
                {
                    int id = nextSeatId++;
                    seats.Add(sender, new PlayerSeat(id, CleanName(packet.Name, id), packet.CharacterId));
                }
                SendHostState();
                return;
            }
            if (rules != null && seats.TryGetValue(sender, out PlayerSeat seat))
                ApplyPacket(seat.Id, packet);
        }

        private void ApplyPacket(int id, ClientPacket packet)
        {
            if (packet.Kind == CommandKind.Move && !float.IsNaN(packet.X) && !float.IsInfinity(packet.X)
                && !float.IsNaN(packet.Z) && !float.IsInfinity(packet.Z))
            {
                rules.SetMovement(id, packet.X, packet.Z);
                movingUntil[id] = Time.unscaledTime + MoveExpiry;
            }
            else if (packet.Kind == CommandKind.Action)
            {
                rules.Apply(id, packet.Action);
            }
        }

        private void ExpireMovement(float now)
        {
            stopped.Clear();
            foreach (var movement in movingUntil)
                if (now >= movement.Value)
                    stopped.Add(movement.Key);
            foreach (int seat in stopped)
            {
                rules.SetMovement(seat, 0, 0);
                movingUntil.Remove(seat);
            }
        }

        private bool Connected(ulong sender)
        {
            foreach (ulong id in room.ClientIds)
                if (id == sender)
                    return true;
            return false;
        }

        private PlayerSeat[] Roster()
        {
            var roster = new PlayerSeat[seats.Count];
            seats.Values.CopyTo(roster, 0);
            Array.Sort(roster, (a, b) => a.Id.CompareTo(b.Id));
            return roster;
        }

        private void SendHostState()
        {
            if (!online || !room.IsHost || !room.IsConnected)
                return;
            if (rules == null)
            {
                var roster = new HostPacket
                {
                    Roster = Array.ConvertAll(Roster(), seat => new RoomSeat { Id = seat.Id, Name = seat.Name, CharacterId = seat.CharacterId }),
                    Ready = seats.Count == room.ClientIds.Count
                };
                foreach (ulong client in room.ClientIds)
                {
                    roster.CheckedIn = seats.ContainsKey(client);
                    room.SendSnapshot(client, JsonUtility.ToJson(roster));
                }
                return;
            }
            foreach (ulong client in room.ClientIds)
            {
                if (!seats.TryGetValue(client, out PlayerSeat seat))
                    continue;
                MatchSnapshot state = rules.SnapshotFor(seat.Id);
                if (client == room.LocalClientId)
                    ReceiveMatchState(state);
                else
                    room.SendSnapshot(client, JsonUtility.ToJson(new HostPacket { InMatch = true, Match = state }));
            }
        }

        private void HandleSnapshot(string json)
        {
            if (!online)
                return;
            HostPacket packet = Parse<HostPacket>(json);
            if (packet == null || packet.Version != Protocol)
                return;
            if (packet.InMatch && packet.Match?.Players != null && packet.Match.Stations != null &&
                packet.Match.Belongings != null)
            {
                ReceiveMatchState(packet.Match);
                return;
            }
            if (snapshot == null && packet.Roster != null)
            {
                checkedIn = packet.CheckedIn;
                hud.SetLobby(roomCode, Array.ConvertAll(packet.Roster, seat => new PlayerSeat(seat.Id, seat.Name, seat.CharacterId)),
                    room.IsHost, packet.Ready ? "" : "Waiting for connected staff to check in.", packet.Ready);
            }
        }

        private void ReceiveMatchState(MatchSnapshot state)
        {
            if (snapshot == null || snapshot.MyId != state.MyId)
            {
                shrinkCueSource.Stop();
                shrinkCueUntil = 0;
            }
            else if (state.Phase == MatchPhase.Work && state.ShrinkCueSequence > snapshot.ShrinkCueSequence)
            {
                if (shrinkCueSource.clip != null)
                    shrinkCueSource.Play();
                shrinkCueUntil = Time.unscaledTime + 2.5f;
            }
            snapshot = state;
        }

        private void HandleDeparture(ulong client)
        {
            if (rules != null)
            {
                rules.EndNoContest();
                SendHostState();
            }
            else
            {
                seats.Remove(client);
                SendHostState();
            }
        }

        private void HandleRoomLost(string message)
        {
            if (changingRoom || !online)
                return;
            online = false;
            if (snapshot != null)
            {
                if (snapshot.Phase != MatchPhase.Finished)
                {
                    snapshot.Phase = MatchPhase.Finished;
                    snapshot.Outcome = MatchOutcome.NoContest;
                }
                rules = null;
                return;
            }
            ResetSession();
            hud.SetMenu(string.IsNullOrWhiteSpace(message) ? "The private room closed." : message);
        }

        private async Task LeaveRoom()
        {
            if (changingRoom)
                return;
            changingRoom = true;
            if (rules != null && online)
            {
                rules.EndNoContest();
                SendHostState();
            }
            ResetSession();
            hud.SetMenu("Closing room…", true);
            try
            {
                await room.LeaveAsync();
                hud.SetMenu();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                hud.SetMenu("The connection closed unexpectedly.");
            }
            finally
            {
                changingRoom = false;
            }
        }

        private void ResetSession()
        {
            online = false;
            practice = false;
            checkedIn = false;
            rules = null;
            snapshot = null;
            shrinkCueSource.Stop();
            shrinkCueUntil = 0;
            seats.Clear();
            movingUntil.Clear();
            nextSeatId = 1;
            sentMove = Vector2.zero;
            hotel.Render(null);
        }

        private static string CleanName(string value, int id)
        {
            string trimmed = value?.Replace('\n', ' ').Replace('\r', ' ').Trim() ?? "";
            if (trimmed.Length == 0)
                return "Staff " + id;
            return trimmed.Length > 24 ? trimmed.Substring(0, 24) : trimmed;
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json))
                return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        private enum CommandKind { Invalid, Hello, Move, Action }

        [Serializable]
        private sealed class ClientPacket
        {
            public int Version = Protocol;
            public CommandKind Kind;
            public int CharacterId;
            public string Name;
            public float X;
            public float Z;
            public MatchAction Action;
        }

        [Serializable]
        private sealed class RoomSeat
        {
            public int CharacterId;
            public int Id;
            public string Name;
        }

        [Serializable]
        private sealed class HostPacket
        {
            public int Version = Protocol;
            public RoomSeat[] Roster;
            public bool Ready;
            public bool CheckedIn;
            public bool InMatch;
            public MatchSnapshot Match;
        }
    }
}

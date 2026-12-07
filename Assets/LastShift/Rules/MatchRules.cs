using System;
using System.Collections.Generic;
using System.Linq;

namespace LastShift
{
    public sealed partial class MatchRules
    {
        private const float MoveSpeed = 4.5f;
        private const float EscapeProtectionSeconds = 10;
        private const double ClockEpsilon = 0.000001;
        private const int EvidenceLimit = 48;
        private const int ChatLimit = 32;

        private sealed class Participant
        {
            public int Id;
            public int Floor, Job, Pending, LastVent;
            public double Due;
            public string Name;
            public int CharacterId;
            public float X, Z, InputX, InputZ, Speed;
            public bool IsConspirator, Restricted, HasAccessItem;
            public bool BadgeMaskUsed, BadgeMasked;
            public PlayerState State;
            public double NextChatAt, NextKeycardLogAt, CanBeCapturedAt;
            public int ShrinkCueSequence;
            public readonly HashSet<int> Votes = new HashSet<int>();
        }

        private sealed class Belonging
        {
            public int Id;
            public float X, Z;
            public string OwnerName, Room, Time;
            public bool Inspected;
        }

        private readonly Participant[] _players;
        private readonly Dictionary<int, Participant> _byId;
        private readonly MatchSettings _settings;
        private readonly List<Belonging> _belongings = new List<Belonging>();
        private readonly List<string> _evidence = new List<string>();
        private readonly List<string> _chat = new List<string>();
        private readonly HashSet<int> _openJobs = new HashSet<int>();
        private readonly HashSet<int> _shiftJobs = new HashSet<int>();
        private readonly StationDefinition[] _routineStations;
        private readonly List<int> _detained = new List<int>();
        private readonly int _conspiratorCount;

        private MatchPhase _phase = MatchPhase.Work;
        private MatchOutcome _outcome;
        private int _shift = 1;
        private int _completedJobs;
        private double _clock, _phaseEndsAt;
        private double _pocketEndsAt, _distractionEndsAt, _ritualElapsed, _ritualStalledUntil;
        private Participant _victim, _carrier;
        private bool _distractionUsed, _stallUsed, _distressUsed, _knowEntrance;

        public MatchRules(PlayerSeat[] roster, int seed, MatchSettings settings = null)
        {
            if (roster == null || roster.Length < 4 || roster.Length > 8)
                throw new ArgumentException("A shift needs four to eight players.", nameof(roster));
            if (roster.Any(seat => seat == null || seat.Id < 1) || roster.Select(seat => seat.Id).Distinct().Count() != roster.Length)
                throw new ArgumentException("Each seat must have a distinct positive ID.", nameof(roster));

            var input = settings ?? new MatchSettings();
            _settings = new MatchSettings
            {
                WorkSeconds = RequireDuration(input.WorkSeconds, nameof(input.WorkSeconds)),
                AuditSeconds = RequireDuration(input.AuditSeconds, nameof(input.AuditSeconds)),
                DawnSeconds = RequireDuration(input.DawnSeconds, nameof(input.DawnSeconds)),
                PocketSeconds = RequireDuration(input.PocketSeconds, nameof(input.PocketSeconds)),
                DistractionSeconds = RequireDuration(input.DistractionSeconds, nameof(input.DistractionSeconds)),
                RitualSeconds = RequireDuration(input.RitualSeconds, nameof(input.RitualSeconds)),
                StallSeconds = RequireDuration(input.StallSeconds, nameof(input.StallSeconds))
            };
            _players = roster.Select((seat, index) => new Participant
            {
                Id = seat.Id,
                Name = CleanText(seat.Name, 24),
                CharacterId = seat.CharacterId,
                X = HotelLayout.SpawnPoints[index].X,
                Z = HotelLayout.SpawnPoints[index].Z
            }).ToArray();
            foreach (var player in _players)
                if (player.Name.Length == 0)
                    player.Name = $"Employee {player.Id}";
            _byId = _players.ToDictionary(player => player.Id);
            _conspiratorCount = roster.Length >= 7 ? 2 : 1;
            AssignConspirators(seed, input.FixedConspiratorIds);
            _routineStations = HotelLayout.Stations.Where(IsRoutineStation).ToArray();
            var jobRandom = new Random(seed ^ 0x195731);
            for (var index = _routineStations.Length - 1; index > 0; index--)
            {
                var draw = jobRandom.Next(index + 1);
                (_routineStations[index], _routineStations[draw]) = (_routineStations[draw], _routineStations[index]);
            }
            _phaseEndsAt = _settings.WorkSeconds;
            OpenShiftJobs();
            if(input.FourLevels) InitializeTower(seed);
            Log("The night shift has started.");
        }

        private bool DistractionActive => _distractionEndsAt > _clock + ClockEpsilon;
        private bool RitualRunning => _phase == MatchPhase.Work && _victim?.State == PlayerState.InLair;

        public void Tick(float seconds)
        {
            if (!IsFinite(seconds) || seconds <= 0 || _phase == MatchPhase.Finished)
                return;

            double used=Math.Min(_reveal,seconds); _reveal-=used;
            var end = _clock + seconds-used;
            while (_clock < end && _phase != MatchPhase.Finished)
            {
                var next = Math.Min(end, _phaseEndsAt);
                if (_phase == MatchPhase.Work)
                {
                    next = Math.Min(next, _clock + 0.05);
                    if (_victim?.State == PlayerState.Pocketed)
                        next = Math.Min(next, _pocketEndsAt);
                    if (DistractionActive)
                        next = Math.Min(next, _distractionEndsAt);
                    if (RitualRunning)
                        next = Math.Min(next, _ritualStalledUntil > _clock
                            ? _ritualStalledUntil : _clock + Math.Max(0, _settings.RitualSeconds - _ritualElapsed));
                    MovePlayers((float)(next - _clock));
                    if (RitualRunning && _clock >= _ritualStalledUntil)
                        _ritualElapsed += next - _clock;
                }

                _clock = next;
                ResolveDeadlines();
                if(_tower && _phase==MatchPhase.Work) ResolveTowerActions();
            }
        }

        public void SetMovement(int id, float x, float z)
        {
            if (!_byId.TryGetValue(id, out var player))
                return;
            if (!IsFinite(x) || !IsFinite(z) || _phase != MatchPhase.Work || player.State != PlayerState.Active)
            {
                player.InputX = player.InputZ = 0;
                return;
            }

            if(_reveal>0 || (player.Pending>=50 && player.Pending<200))return;
            if(x!=0 || z!=0)
            {
                if(player.Pending>=200 && _orders[player.Pending-200].Step==0)
                    _orders[player.Pending-200].Owner=0;
                player.Pending=0;
            }
            if(x==0 && z==0)player.Speed=0;
            var length = Math.Max(1, Math.Sqrt((double)x * x + (double)z * z));
            player.InputX = (float)(x / length);
            player.InputZ = (float)(z / length);
        }

        public void EndNoContest()
        {
            if (_phase != MatchPhase.Finished)
                Finish(MatchOutcome.NoContest);
        }

        public MatchSnapshot SnapshotFor(int id)
        {
            if (!_byId.TryGetValue(id, out var viewer))
                throw new ArgumentOutOfRangeException(nameof(id));

            var inLair = HotelLayout.IsLair(viewer.X, viewer.Z);
            var amCarrier = viewer == _carrier && _victim?.State == PlayerState.Pocketed;
            var revealRoles = _phase == MatchPhase.Finished && _outcome != MatchOutcome.NoContest;
            var result = new MatchSnapshot
            {
                Phase = _phase,
                Outcome = _outcome,
                Shift = _shift,
                PhaseRemaining = Remaining(_phaseEndsAt),
                DistractionRemaining = Remaining(_distractionEndsAt),
                PocketRemaining = _victim?.State == PlayerState.Pocketed && (viewer == _victim || amCarrier)
                    ? Remaining(_pocketEndsAt) : 0,
                RitualProgress = inLair || viewer.IsConspirator ? (float)(_ritualElapsed / _settings.RitualSeconds) : 0,
                MyId = id,
                AmConspirator = viewer.IsConspirator,
                AmCarrier = amCarrier,
                CanTriggerDistraction = CanTriggerDistraction(viewer),
                CanMaskBadge = CanMaskBadge(viewer),
                BadgeMasked = viewer.IsConspirator && viewer.BadgeMasked,
                CaptureTargets = _players.Where(player => _reveal<=0 && CanCapture(viewer, player)).Select(player => player.Id).ToArray(),
                KnowEntrance = viewer.IsConspirator || _knowEntrance,
                HasAccessItem = viewer.HasAccessItem,
                ConspiratorCount = _conspiratorCount,
                IdentifiedConspirators = _detained.Count(target => _byId[target].IsConspirator),
                CompletedJobs = _completedJobs,
                ShiftJobsTotal = _shiftJobs.Count,
                ShiftJobsCompleted = _shiftJobs.Count(stationId => !_openJobs.Contains(stationId)),
                ShrinkCueSequence = viewer.ShrinkCueSequence,
                Players = _players.Select(player => ViewPlayer(player, viewer, inLair)).ToArray(),
                Stations = HotelLayout.Stations.Where(station => CanSeeStation(viewer, station, inLair))
                    .Select(station => new StationView
                    {
                        Id = station.Id,
                        Active = CanUseStation(viewer, station),
                        IsAssignedJob = _shiftJobs.Contains(station.Id),
                        JobCompleted = _shiftJobs.Contains(station.Id) && !_openJobs.Contains(station.Id)
                    }).ToArray(),
                Belongings = inLair || viewer.State == PlayerState.Pocketed ? Array.Empty<BelongingView>() :
                    _belongings.Where(item => HotelLayout.CanSee(viewer.X, viewer.Z, item.X, item.Z)).Select(ViewBelonging).ToArray(),
                Evidence = _evidence.ToArray(),
                Chat = _chat.ToArray(),
                MyVotes = viewer.Votes.OrderBy(vote => vote).ToArray(),
                DetainedIds = _detained.ToArray(),
                ConspiratorIds = revealRoles ? _players.Where(player => player.IsConspirator).Select(player => player.Id).ToArray() : Array.Empty<int>()
            };
            if(_tower) FillTower(result,viewer);
            return result;
        }

        private static PlayerView ViewPlayer(Participant player, Participant viewer, bool viewerInLair)
        {
            var visible = viewer.State != PlayerState.Pocketed && player.State != PlayerState.Pocketed &&
                          HotelLayout.IsLair(player.X, player.Z) == viewerInLair &&
                          HotelLayout.CanSee(viewer.X, viewer.Z, player.X, player.Z);
            return new PlayerView
            {
                Id = player.Id,
                Name = player.Name,
                CharacterId = player.CharacterId,
                X = visible ? player.X : 0,
                Z = visible ? player.Z : 0,
                Visible = visible,
                Restricted = player.Restricted,
                State = visible || player == viewer ? player.State : PlayerState.Missing
            };
        }

        private static BelongingView ViewBelonging(Belonging item) => new BelongingView
        {
            Id = item.Id,
            X = item.X,
            Z = item.Z,
            Inspected = item.Inspected,
            OwnerName = item.Inspected ? item.OwnerName : null,
            Room = item.Inspected ? item.Room : null,
            Time = item.Inspected ? item.Time : null
        };

        private bool CanSeeStation(Participant viewer, StationDefinition station, bool viewerInLair)
        {
            if (viewer.State == PlayerState.Pocketed || HotelLayout.IsLair(station.X, station.Z) != viewerInLair)
                return false;
            switch (station.Kind)
            {
                case StationKind.Entrance: return viewer.IsConspirator || _knowEntrance;
                case StationKind.AccessItem: return !viewer.IsConspirator && _knowEntrance;
                case StationKind.Emergency: return DistractionActive;
                default: return true;
            }
        }

        private void MovePlayers(float seconds)
        {
            foreach (var player in _players)
            {
                if (player.State != PlayerState.Active || (player.InputX == 0 && player.InputZ == 0))
                    continue;

                player.Speed = _tower ? Math.Min(MoveSpeed, player.Speed + seconds * 22f) : MoveSpeed;
                var x = player.X + player.InputX * player.Speed * seconds;
                MoveTo(player, x, player.Z);

                var z = player.Z + player.InputZ * player.Speed * seconds;
                MoveTo(player, player.X, z);
            }
        }

        private void MoveTo(Participant player, float x, float z)
        {
            if(_tower){TowerMove(player,x,z);return;}
            if (!HotelLayout.CanStand(x, z))
                return;
            var enteringMaintenance = HotelLayout.RoomAt(player.X, player.Z) != "Maintenance" &&
                                      HotelLayout.RoomAt(x, z) == "Maintenance";
            if (enteringMaintenance && player.Restricted)
                return;
            if (enteringMaintenance && player.BadgeMasked)
            {
                Log("Keycard: unreadable badge used at Maintenance.");
                player.BadgeMasked = false;
                player.NextKeycardLogAt = _clock + 3;
            }
            else if (enteringMaintenance && _clock >= player.NextKeycardLogAt)
            {
                Log($"Keycard: {player.Name} entered Maintenance.");
                player.NextKeycardLogAt = _clock + 3;
            }
            player.X = x;
            player.Z = z;
        }

        private void ResolveDeadlines()
        {
            if (_victim?.State == PlayerState.Pocketed && _clock >= _pocketEndsAt - ClockEpsilon)
                Escape();

            if (_distractionEndsAt != 0 && _clock >= _distractionEndsAt - ClockEpsilon)
                EndDistraction();

            if (RitualRunning && _ritualElapsed >= _settings.RitualSeconds - ClockEpsilon)
            {
                _ritualElapsed = _settings.RitualSeconds;
                Finish(MatchOutcome.Conspirators);
                return;
            }

            if (_clock < _phaseEndsAt - ClockEpsilon)
                return;

            switch (_phase)
            {
                case MatchPhase.Work:
                    foreach(var p in _players)p.Pending=0;
                    EndDistraction();
                    if (_victim?.State == PlayerState.Pocketed)
                        Escape();
                    if (_shift == 3)
                        SetPhase(MatchPhase.Dawn, _settings.DawnSeconds);
                    else
                        SetPhase(MatchPhase.Audit, _settings.AuditSeconds);
                    break;
                case MatchPhase.Audit:
                    var suspect = MajorityTargets(1).FirstOrDefault();
                    foreach (var player in _players)
                        player.Restricted = player.Id == suspect;
                    if (suspect != 0)
                        Log($"Night Audit: {_byId[suspect].Name}'s Maintenance keycard is restricted for the next shift.");
                    else
                        Log("Night Audit: no keycard restrictions passed.");
                    _shift++;
                    SetPhase(MatchPhase.Work, _settings.WorkSeconds);
                    OpenShiftJobs();
                    if(_tower) DealOrders();
                    break;
                case MatchPhase.Dawn:
                    _detained.AddRange(MajorityTargets(_conspiratorCount));
                    Finish(_tower && _services.Any(n=>n<_players.Length-2) ? MatchOutcome.Conspirators : MatchOutcome.Employees);
                    break;
            }
        }

        private void SetPhase(MatchPhase phase, float duration)
        {
            var stallRemaining = Math.Max(0, _ritualStalledUntil - _clock);
            _phase = phase;
            _phaseEndsAt = _clock + duration;
            if (phase == MatchPhase.Audit)
                _ritualStalledUntil = _phaseEndsAt + stallRemaining;
            _chat.Clear();
            foreach (var player in _players)
            {
                player.Votes.Clear();
                player.InputX = player.InputZ = 0;
                player.BadgeMasked = false;
                if (phase == MatchPhase.Work)
                    player.BadgeMaskUsed = false;
            }
        }

        private void Finish(MatchOutcome outcome)
        {
            _outcome = outcome;
            _phase = MatchPhase.Finished;
            _phaseEndsAt = _clock;
            EndDistraction();
            foreach (var player in _players)
                player.BadgeMasked = false;
        }

        private void AssignConspirators(int seed, int[] fixedIds)
        {
            if (fixedIds != null)
            {
                if (fixedIds.Length != _conspiratorCount || fixedIds.Distinct().Count() != fixedIds.Length || fixedIds.Any(id => !_byId.ContainsKey(id)))
                    throw new ArgumentException("Fixed conspirator IDs must identify the required number of distinct seats.", nameof(fixedIds));
                foreach (var id in fixedIds)
                    _byId[id].IsConspirator = true;
                return;
            }

            var shuffled = (Participant[])_players.Clone();
            var random = new Random(seed);
            for (var index = 0; index < _conspiratorCount; index++)
            {
                var draw = random.Next(index, shuffled.Length);
                (shuffled[index], shuffled[draw]) = (shuffled[draw], shuffled[index]);
                shuffled[index].IsConspirator = true;
            }
        }

        private void OpenShiftJobs()
        {
            var previous = new HashSet<int>(_shiftJobs);
            _openJobs.Clear();
            _shiftJobs.Clear();
            if (_routineStations.Length == 0)
                return;

            var count = Math.Min(_routineStations.Length, _players.Length + 1);
            var offset = (_shift - 1) * count % _routineStations.Length;
            var candidates = _routineStations.Skip(offset).Concat(_routineStations.Take(offset)).ToArray();
            foreach (var kind in candidates.GroupBy(station => station.Kind))
                _shiftJobs.Add(kind.First().Id);
            foreach (var station in candidates)
            {
                if (_shiftJobs.Count >= count)
                    break;
                _shiftJobs.Add(station.Id);
            }
            if (count < candidates.Length && _shiftJobs.SetEquals(previous))
            {
                var alternative = candidates.First(station => !_shiftJobs.Contains(station.Id));
                var replacement = candidates.First(station => _shiftJobs.Contains(station.Id) && station.Kind == alternative.Kind);
                _shiftJobs.Remove(replacement.Id);
                _shiftJobs.Add(alternative.Id);
            }
            _openJobs.UnionWith(_shiftJobs);
        }

        private static bool IsRoutineStation(StationDefinition station) =>
            station.Kind == StationKind.GuestRequest || station.Kind == StationKind.Repair ||
            station.Kind == StationKind.Delivery || station.Kind == StationKind.Security;

        private void Log(string message) => AddLimited(_evidence, $"[{ClockText()}] {message}", EvidenceLimit);

        private string ClockText()
        {
            var elapsed = (int)_clock;
            return $"{elapsed / 60:00}:{elapsed % 60:00}";
        }

        private static void AddLimited(List<string> list, string text, int limit)
        {
            if (list.Count == limit)
                list.RemoveAt(0);
            list.Add(text);
        }

        private float Remaining(double deadline) => (float)Math.Max(0, deadline - _clock);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static float RequireDuration(float value, string name)
        {
            if (!IsFinite(value) || value <= ClockEpsilon)
                throw new ArgumentOutOfRangeException(name);
            return value;
        }

        private static string CleanText(string text, int limit) => string.IsNullOrWhiteSpace(text)
            ? string.Empty : new string(text.Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(limit).ToArray()).Trim();
    }
}

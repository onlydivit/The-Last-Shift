using System;
using System.Collections.Generic;
using System.Linq;

namespace LastShift
{
    public sealed partial class MatchRules
    {
        public bool Apply(int id, MatchAction action)
        {
            if (action == null || !_byId.TryGetValue(id, out var player) || _phase == MatchPhase.Finished)
                return false;

            if(_reveal>0)return false;
            if(_tower && action.Kind==ActionKind.Interact)return TowerInteract(player,action.Target);
            switch (action.Kind)
            {
                case ActionKind.Interact: return Interact(player, action.Target);
                case ActionKind.Capture: return Capture(player, action.Target);
                case ActionKind.Distraction: return TriggerDistraction(player);
                case ActionKind.Vote: return Vote(player, action.Target);
                case ActionKind.Chat: return SendChat(player, CleanText(action.Text, 120));
                case ActionKind.QuickChat:
                    return action.Target >= 0 && action.Target < HotelLayout.QuickChats.Length &&
                           SendChat(player, HotelLayout.QuickChats[action.Target]);
                case ActionKind.Distress: return SendDistress(player, action.Target);
                case ActionKind.Stall: return StallRitual(player);
                case ActionKind.MaskBadge: return MaskBadge(player);
                default: return false;
            }
        }

        private bool CanMaskBadge(Participant player) =>
            _phase == MatchPhase.Work && player.State == PlayerState.Active && player.IsConspirator && !player.BadgeMaskUsed;

        private bool MaskBadge(Participant player)
        {
            if (!CanMaskBadge(player))
                return false;
            player.BadgeMaskUsed = true;
            player.BadgeMasked = true;
            return true;
        }

        private bool Capture(Participant player, int target)
        {
            if (!_byId.TryGetValue(target, out var victim) || !CanCapture(player, victim))
                return false;

            _pocketMove=false; victim.Pending=0; ReleaseOrders(victim.Id);
            _carrier = player;
            _victim = victim;
            _pocketEndsAt = _clock + _settings.PocketSeconds;
            foreach (var listener in _players)
                if (listener != player && listener != victim && listener.State == PlayerState.Active &&
                    (_tower ? TowerAdjacent(victim,listener) : HotelLayout.AreAdjacentRooms(victim.X, victim.Z, listener.X, listener.Z)))
                    listener.ShrinkCueSequence++;
            victim.State = PlayerState.Pocketed;
            victim.InputX = victim.InputZ = 0;
            _belongings.Add(new Belonging
            {
                Id = HotelLayout.BelongingStartId + _belongings.Count,
                X = victim.X,
                Z = victim.Z,
                OwnerName = victim.Name,
                Room = _tower ? TowerMap.Place(victim.Floor,victim.X,victim.Z) : HotelLayout.RoomAt(victim.X, victim.Z),
                Time = ClockText()
            });
            if(_tower)_clueFloors.Add(victim.Floor);
            return true;
        }

        private bool CanCapture(Participant player, Participant victim) =>
            _phase == MatchPhase.Work && _phaseEndsAt - _clock > _settings.PocketSeconds + ClockEpsilon &&
            _victim == null && player.IsConspirator && player.State == PlayerState.Active &&
            !victim.IsConspirator && victim.State == PlayerState.Active && _clock >= victim.CanBeCapturedAt &&
            (_tower ? player.Floor>=0 && player.Floor==victim.Floor && TowerMap.Sees(player.X,player.Z,victim.X,victim.Z,HotelLayout.CaptureRange) : !HotelLayout.IsLair(player.X, player.Z) && !HotelLayout.IsLair(victim.X, victim.Z) &&
            HotelLayout.CanReach(player.X, player.Z, victim.X, victim.Z, HotelLayout.CaptureRange));

        private bool CanTriggerDistraction(Participant player) =>
            _phase == MatchPhase.Work && player == _carrier && _victim?.State == PlayerState.Pocketed && !_distractionUsed;

        private bool TriggerDistraction(Participant player)
        {
            if (!CanTriggerDistraction(player))
                return false;

            _distractionUsed = true;
            _distractionEndsAt = _clock + _settings.DistractionSeconds;
            _openJobs.Add(5);
            _openJobs.Add(6);
            Log("Hotel emergency: the lobby and Maintenance stations have urgent jobs.");
            return true;
        }

        private void EndDistraction()
        {
            _distractionEndsAt = 0;
            _openJobs.Remove(5);
            _openJobs.Remove(6);
        }

        private bool CanUseStation(Participant player, StationDefinition station)
        {
            if (_phase != MatchPhase.Work || player.State != PlayerState.Active)
                return false;

            switch (station.Kind)
            {
                case StationKind.GuestRequest:
                case StationKind.Repair:
                case StationKind.Delivery:
                case StationKind.Emergency:
                    return _openJobs.Contains(station.Id);
                case StationKind.Security:
                    return _openJobs.Contains(station.Id) || CanDiscoverEntrance(player);
                case StationKind.AccessItem:
                    return !player.IsConspirator && _knowEntrance && !player.HasAccessItem;
                case StationKind.Entrance:
                    return DistractionActive ? player == _carrier && _victim?.State == PlayerState.Pocketed
                        : !player.IsConspirator && _knowEntrance && player.HasAccessItem && _victim?.State == PlayerState.InLair;
                case StationKind.Ritual:
                    return DistractionActive && player == _carrier && _victim?.State == PlayerState.Pocketed && _clock < _pocketEndsAt - ClockEpsilon;
                case StationKind.Rescue:
                    return !DistractionActive && !player.IsConspirator && player.HasAccessItem && _victim?.State == PlayerState.InLair;
                case StationKind.Exit:
                    return HotelLayout.IsLair(player.X, player.Z);
                default:
                    return false;
            }
        }

        private bool Interact(Participant player, int target)
        {
            if (_phase != MatchPhase.Work || player.State != PlayerState.Active)
                return false;
            if (target >= HotelLayout.BelongingStartId)
                return InspectBelonging(player, target - HotelLayout.BelongingStartId);

            var station = HotelLayout.FindStation(target);
            if (station == null || !CanUseStation(player, station) ||
                !HotelLayout.CanReach(player.X, player.Z, station.X, station.Z, station.Range))
                return false;

            switch (station.Kind)
            {
                case StationKind.AccessItem:
                    player.HasAccessItem = true;
                    Log($"{player.Name} collected a service override key.");
                    break;
                case StationKind.Entrance:
                    var exit = HotelLayout.FindStation(HotelLayout.ExitId);
                    Place(player, exit.X, exit.Z);
                    break;
                case StationKind.Ritual:
                    _victim.State = PlayerState.InLair;
                    var seal = HotelLayout.FindStation(HotelLayout.RescueId);
                    Place(_victim, seal.X, seal.Z);
                    _pocketEndsAt = 0;
                    break;
                case StationKind.Rescue:
                    var captive = _victim;
                    ClearCapture();
                    captive.State = PlayerState.Active;
                    captive.CanBeCapturedAt = _clock + EscapeProtectionSeconds;
                    var stair = HotelLayout.FindStation(HotelLayout.ExitId);
                    var rescuedPosition = EscapePosition(stair.X, stair.Z);
                    Place(captive, rescuedPosition.X, rescuedPosition.Z);
                    Log($"{player.Name} freed {captive.Name} and broke the ritual seal.");
                    break;
                case StationKind.Exit:
                    var entrance = HotelLayout.FindStation(HotelLayout.EntranceId);
                    var returnPosition = EscapePosition(entrance.X, entrance.Z);
                    Place(player, returnPosition.X, returnPosition.Z);
                    break;
                default:
                    CompleteJob(player, station);
                    break;
            }
            return true;
        }

        private void CompleteJob(Participant player, StationDefinition station)
        {
            if (_openJobs.Remove(station.Id))
            {
                _completedJobs++;
                Log($"Work order: {player.Name} completed {station.Name}.");
            }
            if (station.Kind == StationKind.Security && CanDiscoverEntrance(player))
            {
                _knowEntrance = true;
                Log("Evidence: the keycard terminal links the disappearance to a concealed stair in Maintenance. Find the override key.");
            }
        }

        private bool CanDiscoverEntrance(Participant player) => !player.IsConspirator && !_knowEntrance && _belongings.Any(item => item.Inspected);

        private bool InspectBelonging(Participant player, int index)
        {
            if (index < 0 || index >= _belongings.Count)
                return false;

            var item = _belongings[index];
            if (item.Inspected || !HotelLayout.CanReach(player.X, player.Z, item.X, item.Z, HotelLayout.BelongingRange))
                return false;

            item.Inspected = true;
            Log($"Evidence: {item.OwnerName}'s belonging was left in {item.Room} at {item.Time}. Compare it with the keycard terminal.");
            return true;
        }

        private void Escape()
        {
            var victim = _victim;
            var x = _carrier.X;
            var z = _carrier.Z;
            if(_tower){ victim.Floor=_carrier.Floor; if(victim.Floor<0){int room=_carrier.LastVent; victim.Floor=room/4; x=TowerMap.VentX(room);z=TowerMap.VentZ(room);} }
            else if (HotelLayout.IsLair(x, z))
            {
                var entrance = HotelLayout.FindStation(HotelLayout.EntranceId);
                x = entrance.X;
                z = entrance.Z;
            }

            var safePoint = _tower ? new HotelPoint(x,z) : EscapePosition(x,z);
            ClearCapture();
            victim.State = PlayerState.Active;
            victim.CanBeCapturedAt = _clock + EscapeProtectionSeconds;
            Place(victim, safePoint.X, safePoint.Z);
            Log($"{victim.Name} returned to the shift after breaking free.");
        }

        private static HotelPoint EscapePosition(float x, float z)
        {
            const float distance = 0.75f;
            if (CanEscapeTo(x, z, x + distance, z)) return new HotelPoint(x + distance, z);
            if (CanEscapeTo(x, z, x - distance, z)) return new HotelPoint(x - distance, z);
            if (CanEscapeTo(x, z, x, z + distance)) return new HotelPoint(x, z + distance);
            if (CanEscapeTo(x, z, x, z - distance)) return new HotelPoint(x, z - distance);
            return new HotelPoint(x, z);
        }

        private static bool CanEscapeTo(float fromX, float fromZ, float x, float z) =>
            HotelLayout.CanStand(x, z) && HotelLayout.CanReach(fromX, fromZ, x, z, 0.8f);

        private void ClearCapture()
        {
            _victim = null;
            _carrier = null;
            _pocketEndsAt = 0;
            _ritualElapsed = 0;
            _ritualStalledUntil = 0;
            _distressUsed = _stallUsed = _distractionUsed = false;
            EndDistraction();
        }

        private static void Place(Participant player, float x, float z)
        {
            player.Speed = 0;
            player.X = x;
            player.Z = z;
            player.InputX = player.InputZ = 0;
        }

        private bool SendDistress(Participant player, int index)
        {
            if (_phase != MatchPhase.Work || player != _victim || player.State != PlayerState.InLair || _distressUsed ||
                index < 0 || index >= HotelLayout.DistressClues.Length)
                return false;

            _distressUsed = true;
            if(_tower)Log("Distress signal: anchor on "+TowerMap.Level(_anchor/4)); else Log($"Distress signal: {HotelLayout.DistressClues[index]}");
            return true;
        }

        private bool StallRitual(Participant player)
        {
            if (_phase != MatchPhase.Work || player != _victim || player.State != PlayerState.InLair || _stallUsed)
                return false;

            _stallUsed = true;
            _ritualStalledUntil = _clock + _settings.StallSeconds;
            return true;
        }

        private bool SendChat(Participant player, string text)
        {
            if ((_phase != MatchPhase.Audit && _phase != MatchPhase.Dawn) || player.State != PlayerState.Active ||
                text.Length == 0 || _clock < player.NextChatAt)
                return false;

            player.NextChatAt = _clock + 0.4;
            AddLimited(_chat, $"{player.Name}: {text}", ChatLimit);
            return true;
        }

        private bool Vote(Participant player, int target)
        {
            if ((_phase != MatchPhase.Audit && _phase != MatchPhase.Dawn) || player.State == PlayerState.Pocketed)
                return false;
            if (target == 0)
            {
                player.Votes.Clear();
                return true;
            }
            if (!_byId.ContainsKey(target) || target == player.Id)
                return false;
            if (player.Votes.Remove(target))
                return true;
            if (_phase == MatchPhase.Audit)
                player.Votes.Clear();
            if (player.Votes.Count >= _conspiratorCount)
                return false;

            player.Votes.Add(target);
            return true;
        }

        private IEnumerable<int> MajorityTargets(int limit)
        {
            var ranked = _players.SelectMany(player => player.Votes)
                .GroupBy(target => target)
                .Select(votes => new { Target = votes.Key, Count = votes.Count() })
                .Where(entry => entry.Count > _players.Length / 2)
                .OrderByDescending(entry => entry.Count)
                .GroupBy(entry => entry.Count);

            foreach (var tied in ranked)
            {
                if (tied.Count() > limit)
                    yield break;
                foreach (var entry in tied)
                {
                    yield return entry.Target;
                    limit--;
                }
            }
        }
    }
}

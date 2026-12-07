using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using LastShift;

internal static class RulesFeatureTests
{
    public static void RunAll()
    {
        ShiftJobsScaleAndRotate();
        SecurityEvidenceSurvivesRoutineCompletion();
        ShrinkCueReachesOnlyAdjacentRooms();
        BadgeMaskIsPrivateConsumedAndReset();
    }

    private static void ShiftJobsScaleAndRotate()
    {
        var ordinaryCount = HotelLayout.Stations.Count(IsRoutineStation);
        Check(ordinaryCount >= 9, "The hotel needs at least nine routine job stations.");
        for (var count = 4; count <= 8; count++)
        {
            var settings = new MatchSettings { WorkSeconds = 1, AuditSeconds = 1, DawnSeconds = 1 };
            var match = NewMatch(count, settings);
            var expected = Math.Min(ordinaryCount, count + 1);
            int[] previous = null;
            for (var shift = 1; shift <= 3; shift++)
            {
                var snapshot = match.SnapshotFor(2);
                var assigned = snapshot.Stations.Where(station => station.IsAssignedJob).ToArray();
                Check(snapshot.ShiftJobsTotal == expected && assigned.Length == expected && snapshot.ShiftJobsCompleted == 0,
                    $"A {count}-player shift assigns {expected} unfinished routine jobs.");
                Check(assigned.All(station => IsRoutineStation(HotelLayout.FindStation(station.Id)) && station.Active && !station.JobCompleted),
                    "Only active routine tasks enter the shift schedule.");
                Check(assigned.Select(station => HotelLayout.FindStation(station.Id).Kind).Distinct().Count() == 4,
                    "Each shift includes guest service, repairs, deliveries and security.");
                var ids = assigned.Select(station => station.Id).OrderBy(id => id).ToArray();
                if (previous != null && ordinaryCount > expected)
                    Check(!previous.SequenceEqual(ids), "Consecutive shifts rotate the assigned stations.");
                previous = ids;

                var task = HotelLayout.FindStation(assigned[0].Id);
                Place(match, 2, task.X, task.Z);
                Check(match.Apply(2, new MatchAction(ActionKind.Interact, task.Id)), "The employee can complete the assigned task.");
                snapshot = match.SnapshotFor(2);
                var completed = snapshot.Stations.Single(station => station.Id == task.Id);
                Check(completed.IsAssignedJob && completed.JobCompleted && snapshot.ShiftJobsCompleted == 1,
                    "Completion preserves the task-board assignment and increments current-shift progress.");
                Check(!match.Apply(2, new MatchAction(ActionKind.Interact, task.Id)), "A completed routine task cannot count again.");
                if (shift < 3)
                    match.Tick(2);
            }
        }
        Console.WriteLine("PASS ShiftJobsScaleAndRotate");
    }

    private static void SecurityEvidenceSurvivesRoutineCompletion()
    {
        var match = NewMatch(4);
        var securityId = match.SnapshotFor(3).Stations.First(station => station.IsAssignedJob &&
            HotelLayout.FindStation(station.Id).Kind == StationKind.Security).Id;
        var security = HotelLayout.FindStation(securityId);
        Place(match, 3, security.X, security.Z);
        Check(match.Apply(3, new MatchAction(ActionKind.Interact, security.Id)), "The employee completes the scheduled security job.");
        Check(match.SnapshotFor(3).Stations.Single(station => station.Id == security.Id).JobCompleted,
            "The terminal's routine job is completed before the disappearance.");
        var source = HotelLayout.SpawnPoints[0];
        Place(match, 1, source.X, source.Z);
        Place(match, 2, source.X, source.Z);
        Check(match.Apply(1, new MatchAction(ActionKind.Capture, 2)), "The conspirator captures a coworker.");
        Place(match, 3, source.X, source.Z);
        Check(match.Apply(3, new MatchAction(ActionKind.Interact, HotelLayout.BelongingStartId)), "The rescuer inspects the belonging.");
        Place(match, 3, security.X, security.Z);
        Check(match.Apply(3, new MatchAction(ActionKind.Interact, security.Id)), "The terminal remains usable for the rescue clue.");
        Check(match.SnapshotFor(3).KnowEntrance, "Task selection does not block discovery of the lair.");
        Console.WriteLine("PASS SecurityEvidenceSurvivesRoutineCompletion");
    }

    private static void ShrinkCueReachesOnlyAdjacentRooms()
    {
        var points = HotelLayout.Rooms.Where(room => !HotelLayout.IsLair(room.X, room.Z))
            .Select(WalkablePoint).ToArray();
        var source = points.First(point => points.Any(other => HotelLayout.AreAdjacentRooms(point.X, point.Z, other.X, other.Z)) &&
                                           points.Any(other => HotelLayout.RoomAt(point.X, point.Z) != HotelLayout.RoomAt(other.X, other.Z) &&
                                                               !HotelLayout.AreAdjacentRooms(point.X, point.Z, other.X, other.Z)));
        var adjacent = points.First(point => HotelLayout.AreAdjacentRooms(source.X, source.Z, point.X, point.Z));
        var distant = points.First(point => HotelLayout.RoomAt(source.X, source.Z) != HotelLayout.RoomAt(point.X, point.Z) &&
                                            !HotelLayout.AreAdjacentRooms(source.X, source.Z, point.X, point.Z));
        var lair = WalkablePoint(HotelLayout.Rooms.First(room => HotelLayout.IsLair(room.X, room.Z)));
        var match = NewMatch(8);
        foreach (var id in new[] { 1, 2, 4 })
            Place(match, id, source.X, source.Z);
        foreach (var id in new[] { 3, 8 })
            Place(match, id, adjacent.X, adjacent.Z);
        foreach (var id in new[] { 5, 6 })
            Place(match, id, distant.X, distant.Z);
        Place(match, 7, lair.X, lair.Z);

        Check(!match.Apply(2, new MatchAction(ActionKind.Capture, 1)), "Rejected casts cannot create a cue.");
        Check(Enumerable.Range(1, 8).All(id => match.SnapshotFor(id).ShrinkCueSequence == 0), "New recipients start with a zero cue sequence.");
        Check(match.Apply(1, new MatchAction(ActionKind.Capture, 2)), "A valid cast produces one cue for adjacent listeners.");
        for (var id = 1; id <= 8; id++)
            Check(match.SnapshotFor(id).ShrinkCueSequence == (id == 3 || id == 8 ? 1 : 0),
                "Same-room, far-away, lair, carrier and captive recipients receive no adjacent-room cue.");
        Check(!match.Apply(5, new MatchAction(ActionKind.Capture, 6)), "A shared-slot rejection cannot produce another cue.");
        var listener = match.SnapshotFor(3);
        Check(listener.ShrinkCueSequence == 1 && listener.CaptureTargets.Length == 0 && listener.PocketRemaining == 0 &&
              !listener.AmCarrier && listener.ConspiratorIds.Length == 0 && listener.Evidence.Length == 1,
            "A listener's cue contains no actor, origin, pocket timer or evidence message.");
        Place(match, 3, distant.X, distant.Z);
        match.Tick(46);
        Check(match.SnapshotFor(3).ShrinkCueSequence == 1, "The cue sequence remains stable between captures and room changes.");
        Place(match, 1, source.X, source.Z);
        Place(match, 4, source.X, source.Z);
        Check(match.Apply(1, new MatchAction(ActionKind.Capture, 4)), "A later capture can emit a new cue.");
        Check(match.SnapshotFor(8).ShrinkCueSequence == 2 && match.SnapshotFor(3).ShrinkCueSequence == 1,
            "Sequences advance independently according to each recipient's room at capture time.");
        Console.WriteLine("PASS ShrinkCueReachesOnlyAdjacentRooms");
    }

    private static bool IsRoutineStation(StationDefinition station) => station.Kind == StationKind.GuestRequest ||
        station.Kind == StationKind.Repair || station.Kind == StationKind.Delivery || station.Kind == StationKind.Security;

    private static void BadgeMaskIsPrivateConsumedAndReset()
    {
        var match = NewMatch(8, new MatchSettings
        {
            WorkSeconds = 10, AuditSeconds = 1, FixedConspiratorIds = new[] { 1, 5 }
        });
        Check((int)ActionKind.Stall == 7 && (int)ActionKind.MaskBadge == 8, "The new action preserves existing wire ordinals.");
        Check(!match.Apply(99, new MatchAction(ActionKind.MaskBadge)) && !match.Apply(2, new MatchAction(ActionKind.MaskBadge)),
            "Unknown players and employees cannot arm badge masks.");
        Check(!match.SnapshotFor(2).CanMaskBadge && !match.SnapshotFor(2).BadgeMasked,
            "Employee snapshots contain no badge-mask capability or state.");

        Place(match, 1, 7, -1.4f);
        MoveThroughMaintenanceDoor(match, 1, -1);
        Check(match.SnapshotFor(2).Evidence.Last().EndsWith("Keycard: Tester 1 entered Maintenance."),
            "An unmasked entry records the real employee name.");
        MoveThroughMaintenanceDoor(match, 1, 1);
        var logCount = match.SnapshotFor(2).Evidence.Length;
        Check(match.Apply(1, new MatchAction(ActionKind.MaskBadge)), "An active conspirator can arm one mask during work.");
        Check(match.SnapshotFor(1).BadgeMasked && !match.SnapshotFor(1).CanMaskBadge,
            "The actor sees the armed mask and its spent activation.");
        Check(!match.SnapshotFor(5).BadgeMasked && match.SnapshotFor(5).CanMaskBadge &&
              match.SnapshotFor(2).Evidence.Length == logCount,
            "Other clients receive only their own mask state and no public activation message.");

        MoveThroughMaintenanceDoor(match, 1, -1);
        var maskedLog = match.SnapshotFor(2).Evidence.Last();
        Check(match.SnapshotFor(2).Evidence.Length == logCount + 1 &&
              maskedLog.EndsWith("Keycard: unreadable badge used at Maintenance.") && !maskedLog.Contains("Tester"),
            "The masked entry logs a timestamped anonymous message even inside the normal logging cooldown.");
        Check(!match.SnapshotFor(1).BadgeMasked && !match.Apply(1, new MatchAction(ActionKind.MaskBadge)),
            "A successful entry consumes the mask and it cannot be rearmed in the same shift.");
        Check(match.Apply(5, new MatchAction(ActionKind.MaskBadge)), "The second conspirator has an independent once-per-shift mask.");
        match.Tick(match.SnapshotFor(1).PhaseRemaining + 0.01f);
        Check(match.SnapshotFor(1).Phase == MatchPhase.Audit && !match.SnapshotFor(5).BadgeMasked &&
              !match.SnapshotFor(5).CanMaskBadge && !match.Apply(5, new MatchAction(ActionKind.MaskBadge)),
            "Audits clear unused masks and disallow new activations.");

        foreach (var voter in new[] { 2, 3, 4, 6, 7 })
            Check(match.Apply(voter, new MatchAction(ActionKind.Vote, 1)), "The audit can restrict the conspirator.");
        match.Tick(match.SnapshotFor(1).PhaseRemaining + 0.01f);
        Check(match.SnapshotFor(1).CanMaskBadge && match.SnapshotFor(5).CanMaskBadge,
            "The next shift renews both used and unused mask allowances.");
        Check(match.Apply(1, new MatchAction(ActionKind.MaskBadge)), "The restricted conspirator can arm a new mask.");
        Place(match, 1, 7, -1.4f);
        logCount = match.SnapshotFor(2).Evidence.Length;
        MoveThroughMaintenanceDoor(match, 1, -1);
        var actor = match.SnapshotFor(1).Players.Single(player => player.Id == 1);
        Check(actor.Restricted && HotelLayout.RoomAt(actor.X, actor.Z) != "Maintenance" && match.SnapshotFor(1).BadgeMasked &&
              match.SnapshotFor(2).Evidence.Length == logCount,
            "A mask cannot bypass a restriction and a blocked attempt neither consumes it nor logs an entry.");
        match.Tick(match.SnapshotFor(1).PhaseRemaining + 0.01f);
        Check(!match.SnapshotFor(1).BadgeMasked, "An armed but unused mask clears at the following audit.");
        match.EndNoContest();
        Check(!match.Apply(5, new MatchAction(ActionKind.MaskBadge)) && !match.SnapshotFor(5).CanMaskBadge,
            "Finished rounds cannot activate badge masks.");
        Console.WriteLine("PASS BadgeMaskIsPrivateConsumedAndReset");
    }

    private static void MoveThroughMaintenanceDoor(MatchRules match, int id, float direction)
    {
        match.SetMovement(id, 0, direction);
        match.Tick(0.4f);
        match.SetMovement(id, 0, 0);
    }

    private static MatchRules NewMatch(int count, MatchSettings settings = null) => new MatchRules(
        Enumerable.Range(1, count).Select(id => new PlayerSeat(id, $"Tester {id}")).ToArray(), 7,
        settings ?? new MatchSettings { FixedConspiratorIds = count >= 7 ? new[] { 1, 5 } : new[] { 1 } });

    private static HotelPoint WalkablePoint(RoomDefinition room)
    {
        for (var x = room.X - room.Width / 2 + 0.5f; x < room.X + room.Width / 2; x += 0.5f)
            for (var z = room.Z - room.Depth / 2 + 0.5f; z < room.Z + room.Depth / 2; z += 0.5f)
                if (HotelLayout.CanStand(x, z) && HotelLayout.RoomAt(x, z) == room.Name)
                    return new HotelPoint(x, z);
        throw new InvalidOperationException($"No walkable point in {room.Name}.");
    }

    // Positioning isolates rule validation from travel time. Movement and collision are covered by the end-to-end scenarios.
    private static void Place(MatchRules match, int id, float x, float z)
    {
        Check(HotelLayout.CanStand(x, z), "The scenario places players on walkable floor.");
        var players = (IDictionary)typeof(MatchRules).GetField("_byId", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(match);
        var player = players[id];
        player.GetType().GetField("X").SetValue(player, x);
        player.GetType().GetField("Z").SetValue(player, z);
    }

    private static void Check(bool result, string message)
    {
        if (!result)
            throw new InvalidOperationException(message);
    }
}

using System;
using System.Linq;
using LastShift;

internal static class Program
{
    private static int Main()
    {
        RulesFeatureTests.RunAll();
        TowerTests.Run();
        Action[] tests =
        {
            WardrobeIsIndependentOfRoles,
            DoorwaysLimitVision,
            CaptureLeavesClueAndEscapes,
            DistractionAllowsOnlyCarrierAndRescueResetsRitual,
            ExpiredDistractionPreventsDelivery,
            RitualCanWinAfterAStall,
            AuditsPauseRitualAndEndDistraction,
            WorkPhaseRejectsCaptureNearAudit,
            AuditRestrictionAndDawnVerdict,
            NoContestStopsRound
        };
        foreach (var test in tests)
        {
            test();
            Console.WriteLine($"PASS {test.Method.Name}");
        }
        return 0;
    }

    private static void WardrobeIsIndependentOfRoles()
    {
        Check(new PlayerSeat(1, "Guest", -1).CharacterId == 0 &&
            new PlayerSeat(1, "Guest", CharacterCast.Count).CharacterId == 0, "Unknown looks fall back to Rowan.");
        foreach (int size in new[] { 4, 6, 7, 8 })
        {
            var seats = Enumerable.Range(0, size).Select(i => new PlayerSeat(i+1, "Guest", i)).ToArray();
            var twins = seats.Select(s => new PlayerSeat(s.Id, s.Name, 3)).ToArray();
            var first = new MatchRules(seats, 91);
            var second = new MatchRules(twins, 91);
            int conspirators = 0;
            foreach (var seat in seats)
            {
                var view = first.SnapshotFor(seat.Id);
                Check(view.Players.All(p => p.CharacterId == p.Id-1), "Every viewer sees the chosen cast.");
                Check(view.AmConspirator == second.SnapshotFor(seat.Id).AmConspirator, "Changing costumes cannot change the role draw.");
                Check(view.ConspiratorIds.Length == 0, "The public cast does not reveal the role roster.");
                if (view.AmConspirator) conspirators++;
            }
            Check(conspirators == (size >= 7 ? 2 : 1), "The draw uses the intended team size.");
        }
    }

    private static void DoorwaysLimitVision()
    {
        Check(HotelLayout.CanSee(6, 0, 6, -5), "An open Maintenance doorway transmits sight.");
        Check(!HotelLayout.CanSee(3, 0, 3, -5), "A wall blocks sight into Maintenance.");
        Check(!HotelLayout.CanSee(-6, 0, 3, 0), "Distant corridor movement is out of sight.");
        var match = NewMatch();
        ToMaintenance(match, 2, 10, -6);
        var unseen = Player(match.SnapshotFor(1), 2);
        Check(!unseen.Visible && unseen.X == 0 && unseen.Z == 0, "Remote positions are withheld from other players.");
    }

    private static void CaptureLeavesClueAndEscapes()
    {
        var match = NewMatch();
        Check(!Act(match, 2, ActionKind.Capture, 1), "Employees cannot capture.");
        Check(Act(match, 1, ActionKind.Capture, 2), "The nearby employee can be captured.");
        var staff = match.SnapshotFor(3);
        var carrier = match.SnapshotFor(1);
        var captive = match.SnapshotFor(2);
        Check(staff.PocketRemaining == 0 && !staff.AmCarrier && staff.ConspiratorIds.Length == 0, "The employee cannot see private capture state.");
        Check(Player(staff, 2).State == PlayerState.Missing && !Player(staff, 2).Visible, "The employee sees a missing colleague.");
        Check(carrier.AmCarrier && carrier.PocketRemaining == 45 && captive.PocketRemaining == 45, "Pocket timer is shared by carrier and captive.");
        Check(captive.Players.All(player => !player.Visible && player.X == 0 && player.Z == 0), "A pocketed player cannot see the carrier position.");
        Check(!staff.Belongings.Single().Inspected && staff.Belongings.Single().OwnerName == null, "An uninspected item contains no identifying data.");

        Walk(match, 3, -5.5f, -0.7f);
        Check(Act(match, 3, ActionKind.Interact, 100), "A nearby employee can inspect the item.");
        var item = match.SnapshotFor(4).Belongings.Single();
        Check(item.OwnerName == "Tester 2" && item.Room == "Staff Corridor" && item.Time == "00:00", "Inspection reveals owner, place and time.");
        match.Tick(match.SnapshotFor(1).PocketRemaining);
        Check(!Act(match, 1, ActionKind.Interact, HotelLayout.RitualId), "Delivery fails at the exact escape deadline.");
        var escaped = Player(match.SnapshotFor(2), 2);
        Check(escaped.State == PlayerState.Active && escaped.Visible && HotelLayout.CanStand(escaped.X, escaped.Z), "The hostage returns to a safe walkable position.");
        Check(match.SnapshotFor(4).Belongings.Length == 1, "The clue survives escape.");
        Check(!Act(match, 1, ActionKind.Capture, 2), "Escape grants time to move away.");
    }

    private static void DistractionAllowsOnlyCarrierAndRescueResetsRitual()
    {
        var match = NewMatch(8);
        ToMaintenance(match, 1, 7, -6);
        ToMaintenance(match, 2, 7, -6);
        ToMaintenance(match, 3, 7, -4.6f);
        ToMaintenance(match, 5, 10, -6);
        ToMaintenance(match, 6, 9.1f, -5.2f);
        Check(match.SnapshotFor(5).CaptureTargets.Contains(6), "The second conspirator has a nearby eligible employee.");
        Check(Act(match, 1, ActionKind.Capture, 2), "The first capture succeeds.");
        Check(!Act(match, 5, ActionKind.Capture, 6) && match.SnapshotFor(5).CaptureTargets.Length == 0,
            "The second valid capture request in the same tick is rejected because the hostage slot is shared.");
        Check(Act(match, 3, ActionKind.Interact, 100), "The rescuer inspects the dropped item.");
        ToSecurityTerminal(match, 3);
        Check(Act(match, 3, ActionKind.Interact, 4), "The rescuer checks the terminal.");
        Check(match.SnapshotFor(4).KnowEntrance, "Discovery is shared with coworkers.");
        ToMaintenance(match, 3, 3, -4.5f);
        Check(Act(match, 3, ActionKind.Interact, 7), "The rescuer finds the override key.");
        Walk(match, 3, 10, -6);
        Walk(match, 1, 10, -6);
        Check(!Act(match, 5, ActionKind.Distraction), "The conspirator who is not carrying cannot trigger a distraction.");
        Check(Act(match, 1, ActionKind.Distraction), "The carrier triggers the emergency.");
        Check(!Act(match, 1, ActionKind.Distraction), "The emergency can only be triggered once per capture.");
        Check(match.SnapshotFor(3).DistractionRemaining == 25 && match.SnapshotFor(3).Stations.Count(station => station.Id is 5 or 6 && station.Active) == 2,
            "The emergency opens two public work orders for 25 seconds.");
        Check(Act(match, 6, ActionKind.Interact, 6) && match.SnapshotFor(3).DistractionRemaining == 25,
            "Employees can complete an emergency job without shortening the carrier's window.");
        Check(!Act(match, 3, ActionKind.Interact, 8) && !Act(match, 5, ActionKind.Interact, 8), "The emergency gate denies employees with a key and the other conspirator.");
        Deliver(match);
        Check(Player(match.SnapshotFor(2), 2).State == PlayerState.InLair, "Delivery restores the captive to the lair.");
        Check(!Act(match, 3, ActionKind.Interact, 8), "A delivery does not end the carrier-only window.");
        Check(Act(match, 2, ActionKind.Distress, 0) && !Act(match, 2, ActionKind.Distress, 1), "The captive can send one distress clue.");
        Check(Act(match, 2, ActionKind.Stall) && !Act(match, 2, ActionKind.Stall), "The captive can stall the ritual once.");
        match.Tick(10);
        Check(match.SnapshotFor(2).RitualProgress == 0, "Ritual progress stays paused during the stall.");
        match.Tick(match.SnapshotFor(3).DistractionRemaining + 0.01f);
        Check(Act(match, 3, ActionKind.Interact, 8), "A prepared employee can enter after the emergency.");
        WalkToStation(match, 3, HotelLayout.RescueId);
        Check(match.SnapshotFor(3).RitualProgress > 0, "An active ritual advances until rescue.");
        Check(Act(match, 3, ActionKind.Interact, 10), "The employee frees the captive.");
        Check(match.SnapshotFor(2).RitualProgress == 0 && Player(match.SnapshotFor(2), 2).State == PlayerState.Active, "Rescue restores control and resets ritual progress.");
        WalkToStation(match, 2, HotelLayout.ExitId);
        Check(Act(match, 2, ActionKind.Interact, 11), "The rescued employee can return to the hotel.");
    }

    private static void ExpiredDistractionPreventsDelivery()
    {
        var match = NewMatch();
        ReadyAtEntrance(match);
        Check(Act(match, 1, ActionKind.Capture, 2), "Capture succeeds at the stair.");
        Check(Act(match, 1, ActionKind.Distraction) && Act(match, 1, ActionKind.Interact, 8), "The carrier reaches the lair.");
        WalkToStation(match, 1, HotelLayout.RitualId);
        match.Tick(match.SnapshotFor(1).DistractionRemaining + 0.01f);
        Check(!Act(match, 1, ActionKind.Interact, 9), "The ritual station denies delivery after the distraction ends.");
        Check(Player(match.SnapshotFor(2), 2).State == PlayerState.Pocketed, "The original pocket timer still governs release.");
        match.Tick(match.SnapshotFor(1).PocketRemaining + 0.01f);
        var escaped = Player(match.SnapshotFor(2), 2);
        Check(escaped.State == PlayerState.Active && !HotelLayout.IsLair(escaped.X, escaped.Z), "An escape during a failed lair handoff returns the victim to the hotel.");
    }

    private static void RitualCanWinAfterAStall()
    {
        var match = NewMatch();
        ReadyAtEntrance(match);
        Check(Act(match, 1, ActionKind.Capture, 2), "The conspirator can pocket the employee.");
        Check(Act(match, 1, ActionKind.Distraction), "The conspirator can start the emergency.");
        Deliver(match);
        match.Tick(30);
        float progress = match.SnapshotFor(2).RitualProgress;
        Check(progress > 0, "A delivered captive advances the ritual.");
        Check(Act(match, 2, ActionKind.Stall) && !Act(match, 2, ActionKind.Stall), "The captive can stall once.");
        match.Tick(15);
        Check(match.SnapshotFor(2).RitualProgress == progress, "The stall stops ritual progress for 15 seconds.");
        match.Tick(45);
        var result = match.SnapshotFor(3);
        Check(result.Phase == MatchPhase.Finished && result.Outcome == MatchOutcome.Conspirators,
            "Completing the ritual ends the match immediately.");
    }

    private static void AuditsPauseRitualAndEndDistraction()
    {
        var match = NewMatch(settings: new MatchSettings
        {
            WorkSeconds = 60, PocketSeconds = 12, AuditSeconds = 8,
            FixedConspiratorIds = new[] { 1 }
        });
        ReadyAtEntrance(match);
        match.Tick(match.SnapshotFor(1).PhaseRemaining - 13);
        Check(Act(match, 1, ActionKind.Capture, 2) && Act(match, 1, ActionKind.Distraction), "The shortened pocket clock permits a late practice delivery.");
        Deliver(match);
        match.Tick(match.SnapshotFor(1).PhaseRemaining + 0.01f);
        var audit = match.SnapshotFor(1);
        Check(audit.Phase == MatchPhase.Audit && audit.DistractionRemaining == 0, "An audit ends the remaining emergency window.");
        match.Tick(6);
        Check(audit.RitualProgress == match.SnapshotFor(1).RitualProgress, "The ritual freezes during an audit.");
        match.Tick(7);
        Check(match.SnapshotFor(1).RitualProgress > audit.RitualProgress, "Ritual progress resumes on the next work phase.");
        match.Tick(120);
        Check(match.SnapshotFor(1).Outcome == MatchOutcome.Conspirators, "A completed ritual wins immediately.");
    }

    private static void WorkPhaseRejectsCaptureNearAudit()
    {
        var match = NewMatch();
        match.Tick(135);
        Check(!Act(match, 1, ActionKind.Capture, 2), "A new capture needs a full pocket window before audit.");
        Check(match.SnapshotFor(3).Belongings.Length == 0, "A rejected capture leaves no clue.");
    }

    private static void AuditRestrictionAndDawnVerdict()
    {
        var match = NewMatch(8, new MatchSettings { WorkSeconds = 1, AuditSeconds = 1, DawnSeconds = 1, FixedConspiratorIds = new[] { 1, 5 } });
        match.Tick(1);
        for (var player = 2; player <= 6; player++)
            Check(Act(match, player, ActionKind.Vote, 1), "An audit accepts one vote per player.");
        Check(match.Apply(2, new MatchAction(ActionKind.Chat, text: "Check <b>the log</b>.")), "Audit supports text chat.");
        Check(match.SnapshotFor(3).Chat.All(message => !message.Contains('<')), "Chat is plain text.");
        match.Tick(1);
        Check(Player(match.SnapshotFor(2), 1).Restricted, "A majority restricts a suspect for the next shift.");
        match.Tick(3);
        Check(match.SnapshotFor(2).Phase == MatchPhase.Dawn && !Player(match.SnapshotFor(2), 1).Restricted, "The next audit clears the prior restriction without a new majority.");
        foreach (var player in new[] { 2, 3, 4, 6, 7 })
        {
            Check(Act(match, player, ActionKind.Vote, 1), "A dawn vote accepts the first suspect.");
            Check(Act(match, player, ActionKind.Vote, 5), "Two-conspirator games accept a second suspect.");
            Check(!Act(match, player, ActionKind.Vote, 8), "Dawn enforces the ballot limit.");
        }
        match.Tick(1);
        var results = match.SnapshotFor(2);
        Check(results.Outcome == MatchOutcome.Employees && results.IdentifiedConspirators == 2 && results.DetainedIds.Length == 2, "Dawn records two correct detentions.");
    }

    private static void NoContestStopsRound()
    {
        var match = NewMatch();
        match.EndNoContest();
        match.Tick(1000);
        Check(match.SnapshotFor(1).Outcome == MatchOutcome.NoContest && !Act(match, 1, ActionKind.Capture, 2), "A no-contest round stops accepting commands.");
    }

    private static MatchRules NewMatch(int count = 4, MatchSettings settings = null) => new MatchRules(
        Enumerable.Range(1, count).Select(id => new PlayerSeat(id, $"Tester {id}")).ToArray(),
        1, settings ?? new MatchSettings { FixedConspiratorIds = count >= 7 ? new[] { 1, 5 } : new[] { 1 } });

    private static bool Act(MatchRules match, int id, ActionKind kind, int target = 0) => match.Apply(id, new MatchAction(kind, target));

    private static PlayerView Player(MatchSnapshot snapshot, int id) => snapshot.Players.Single(player => player.Id == id);

    private static void ReadyAtEntrance(MatchRules match)
    {
        var entrance = HotelLayout.FindStation(HotelLayout.EntranceId);
        ToMaintenance(match, 1, entrance.X, entrance.Z);
        ToMaintenance(match, 2, entrance.X, entrance.Z);
    }

    private static void ToMaintenance(MatchRules match, int id, float x, float z)
    {
        var player = Player(match.SnapshotFor(id), id);
        if (player.Z > 2)
            Walk(match, id, 7, player.Z);
        if (player.Z < -2)
            Walk(match, id, 7, player.Z);
        Walk(match, id, 7, 0);
        Walk(match, id, 7, z);
        Walk(match, id, x, z);
    }

    private static void ToSecurityTerminal(MatchRules match, int id)
    {
        Walk(match, id, 7, 0);
        Walk(match, id, 7, 5.5f);
        Walk(match, id, 8, 5.5f);
    }

    private static void Deliver(MatchRules match)
    {
        Check(Act(match, 1, ActionKind.Interact, 8), "The carrier can enter during the emergency.");
        WalkToStation(match, 1, HotelLayout.RitualId);
        Check(Act(match, 1, ActionKind.Interact, 9), "The ritual station accepts a live captive in the open window.");
    }

    private static void WalkToStation(MatchRules match, int id, int stationId)
    {
        var station = HotelLayout.FindStation(stationId);
        Walk(match, id, station.X, station.Z);
    }

    private static void Walk(MatchRules match, int id, float x, float z)
    {
        var player = Player(match.SnapshotFor(id), id);
        var dx = x - player.X;
        var dz = z - player.Z;
        var distance = MathF.Sqrt(dx * dx + dz * dz);
        if (distance < 0.001f)
            return;
        match.SetMovement(id, dx / distance, dz / distance);
        match.Tick(distance / 4.5f);
        match.SetMovement(id, 0, 0);
        player = Player(match.SnapshotFor(id), id);
        Check(MathF.Abs(player.X - x) < 0.05f && MathF.Abs(player.Z - z) < 0.05f, $"Walk failed for seat {id}: target ({x},{z}) actual ({player.X},{player.Z}).");
    }

    private static void Check(bool result, string message)
    {
        if (!result)
            throw new InvalidOperationException(message);
    }
}

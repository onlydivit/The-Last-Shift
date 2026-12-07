using System;

namespace LastShift
{
    public enum MatchPhase { Work, Audit, Dawn, Finished }
    public enum MatchOutcome { None, Employees, Conspirators, NoContest }
    public enum PlayerState { Active, Pocketed, InLair, Missing }
    public enum ActionKind { Interact, Capture, Distraction, Vote, Chat, QuickChat, Distress, Stall, MaskBadge }

    public static class CharacterCast
    {
        private static readonly string[] Names = { "Rowan", "Ellis", "Mara", "Jules", "Imani", "Theo", "Noor", "Kit" };
        public static int Count => Names.Length;
        public static int ValidId(int id) => id >= 0 && id < Count ? id : 0;
        public static string Name(int id) => Names[ValidId(id)];
    }

    public sealed class PlayerSeat
    {
        public readonly int Id;
        public readonly string Name;

        public readonly int CharacterId;

        public PlayerSeat(int id, string name, int characterId = 0)
        {
            Id = id;
            Name = name;
            CharacterId = CharacterCast.ValidId(characterId);
        }
    }

    public sealed class MatchSettings
    {
        public bool FourLevels;
        public float WorkSeconds = 180;
        public float AuditSeconds = 60;
        public float DawnSeconds = 60;
        public float PocketSeconds = 45;
        public float DistractionSeconds = 25;
        public float RitualSeconds = 75;
        public float StallSeconds = 15;
        public int[] FixedConspiratorIds;
    }

    [Serializable]
    public sealed class MatchAction
    {
        public ActionKind Kind;
        public int Target;
        public string Text;

        public MatchAction(ActionKind kind, int target = 0, string text = null)
        {
            Kind = kind;
            Target = target;
            Text = text;
        }
    }

    [Serializable]
    public sealed class MatchSnapshot
    {
        public TowerView Tower;
        public MatchPhase Phase;
        public MatchOutcome Outcome;
        public int Shift;
        public float PhaseRemaining;
        public float DistractionRemaining;
        public float PocketRemaining;
        public float RitualProgress;
        public int MyId;
        public bool AmConspirator;
        public bool AmCarrier;
        public bool CanTriggerDistraction;
        public bool CanMaskBadge;
        public bool BadgeMasked;
        public int[] CaptureTargets;
        public bool KnowEntrance;
        public bool HasAccessItem;
        public int ConspiratorCount;
        public int IdentifiedConspirators;
        public int CompletedJobs;
        public int ShiftJobsTotal;
        public int ShiftJobsCompleted;
        public int ShrinkCueSequence;
        public PlayerView[] Players;
        public StationView[] Stations;
        public BelongingView[] Belongings;
        public string[] Evidence;
        public string[] Chat;
        public int[] MyVotes;
        public int[] DetainedIds;
        public int[] ConspiratorIds;
    }

    [Serializable]
    public sealed class PlayerView
    {
        public int Uniform;
        public int CharacterId;
        public int Id;
        public string Name;
        public float X;
        public float Z;
        public bool Visible;
        public bool Restricted;
        public PlayerState State;
    }

    [Serializable]
    public sealed class StationView
    {
        public int Id;
        public bool Active;
        public bool IsAssignedJob;
        public bool JobCompleted;
    }

    [Serializable]
    public sealed class BelongingView
    {
        public int Id;
        public float X;
        public float Z;
        public bool Inspected;
        public string OwnerName;
        public string Room;
        public string Time;
    }
}

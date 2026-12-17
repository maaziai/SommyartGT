using System;
using System.Collections.Generic;
using SommyartGT.Environment;

namespace SommyartGT.Racing
{
    public enum RaceMode { QuickRace, Practice, TimeTrial, Career, Multiplayer }
    public enum AiDifficulty { Easy, Medium, Hard }

    /// <summary>One human player taking part in a race.</summary>
    [Serializable]
    public class PlayerSlot
    {
        public string carId = "SGT_Vanguard";
        /// <summary>Control scheme: "Keyboard", "KeyboardP2", "Gamepad" or "Touch".</summary>
        public string scheme = "Keyboard";
        public int gamepadIndex;
        public UnityEngine.Color paint = new UnityEngine.Color(0.75f, 0.05f, 0.08f);
        public int rimStyle;
        public UnityEngine.Color rimColour = new UnityEngine.Color(0.75f, 0.75f, 0.78f);
        public int spoiler = -1;   // -1 = the car's default
    }

    /// <summary>
    /// Everything the menus choose before a race: mode, track, laps, players, opponents,
    /// weather and time of day. Survives scene loads; the race scene reads it on start.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class RaceSession
    {
        public static RaceMode Mode = RaceMode.QuickRace;
        public static string TrackScene = "Track_LagosGrandExpressway";
        public static int Laps = 3;
        public static int Opponents = 5;
        public static AiDifficulty Difficulty = AiDifficulty.Medium;
        public static Weather Weather = Weather.Dry;
        public static TimeOfDay TimeOfDay = TimeOfDay.Day;
        public static bool Abs = true, TractionControl = true, StabilityControl = true, AutomaticGearbox = true;
        public static readonly List<PlayerSlot> Players = new List<PlayerSlot> { new PlayerSlot() };
        /// <summary>Career event index when Mode is Career, else -1.</summary>
        public static int CareerEvent = -1;

        /// <summary>Results of the last finished race, for the results screen.</summary>
        public static RaceResult LastResult;

        public static bool HasOpponents => Mode == RaceMode.QuickRace || Mode == RaceMode.Career || Mode == RaceMode.Multiplayer;
        public static bool Timed => Mode != RaceMode.Practice;

        public static void ResetPlayers(int count)
        {
            while (Players.Count > count) Players.RemoveAt(Players.Count - 1);
            while (Players.Count < count)
            {
                var p = new PlayerSlot { scheme = Players.Count == 0 ? "Keyboard" : "Gamepad", carId = Players.Count == 0 ? "SGT_Vanguard" : "SGT_EkoR" };
                if (Players.Count == 1) p.paint = new UnityEngine.Color(0.05f, 0.25f, 0.75f);
                Players.Add(p);
            }
        }
    }

    [Serializable]
    public class RaceResult
    {
        public RaceMode mode;
        public string trackName;
        public int laps;
        public List<Entry> entries = new List<Entry>();

        [Serializable]
        public class Entry
        {
            public string name;
            public string carName;
            public int playerIndex = -1;   // -1 for AI
            public bool finished;
            public float totalTime;
            public float bestLap;
            public int position;
            public int reward;
        }
    }
}

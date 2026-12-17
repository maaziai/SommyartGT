namespace SommyartGT.Racing
{
    /// <summary>The circuits in the game, in menu order.</summary>
    public static class TrackCatalog
    {
        public sealed class Entry
        {
            public string id;        // TrackLayout.trackId, used for best laps
            public string scene;     // scene name in the build
            public string name;
            public string info;
            public string credit;    // shown in the menu and during the race when the data needs it
        }

        public static readonly Entry[] All =
        {
            new Entry
            {
                id = "LagosGrandExpressway", scene = "Track_LagosGrandExpressway", name = "Lagos Grand Expressway",
                info = "Track 01. 3.15 km street circuit. Lagoon bridge, flyover, Lagos Island skyline.", credit = "",
            },
            new Entry
            {
                id = "VictoriaIslandIkoyi", scene = "Track_VictoriaIslandIkoyi", name = "Victoria Island - Ikoyi",
                info = "Track 02. 10.5 km on real Lagos roads: Lekki-Ikoyi Link Bridge, Admiralty Way, Lekki-Epe Expressway, "
                       + "Ozumba Mbadiwe, Falomo Bridge, Bourdillon Road.",
                credit = "Map data © OpenStreetMap contributors",
            },
        };

        public static Entry ByScene(string scene)
        {
            foreach (Entry e in All)
            {
                if (e.scene == scene) return e;
            }
            return All[0];
        }

        public static int IndexOfScene(string scene)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].scene == scene) return i;
            }
            return 0;
        }
    }
}

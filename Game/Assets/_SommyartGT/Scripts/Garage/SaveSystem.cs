using System;
using System.Collections.Generic;
using System.IO;
using SommyartGT.Racing;
using SommyartGT.Vehicles;
using UnityEngine;

namespace SommyartGT.Garage
{
    /// <summary>Upgrade levels bought for one car (0 = stock, up to MaxLevel).</summary>
    [Serializable]
    public class CarUpgrades
    {
        public string carId;
        public int engine, brakes, tyres, suspension, weight;
        public float paintR = -1f, paintG, paintB;
        public float rimR = -1f, rimG, rimB;
        public int rimStyle;
        public int spoiler = -1;
    }

    [Serializable]
    public class BestLap
    {
        public string key;     // track|car
        public float time;
    }

    /// <summary>Everything saved between sessions: credits, owned cars, upgrades, best laps, career.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int credits = 15000;
        public string selectedCar = "SGT_Vanguard";
        public List<string> ownedCars = new List<string> { "SGT_Vanguard", "SGT_EkoR" };
        public List<CarUpgrades> upgrades = new List<CarUpgrades>();
        public List<BestLap> bestLaps = new List<BestLap>();
        public List<int> careerPlaces = new List<int>();   // best finishing place per career event, 0 = not raced
        public int racesRun, wins;
    }

    /// <summary>
    /// Loads and saves <see cref="SaveData"/> as JSON in the player's persistent data folder,
    /// and owns the rules for buying cars, upgrades, rewards and best laps.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SaveSystem
    {
        public const int MaxLevel = 3;
        public static readonly string[] UpgradeNames = { "Engine", "Brakes", "Tyres", "Suspension", "Weight reduction" };
        public static readonly int[] UpgradePrices = { 4000, 9000, 16000 };

        private static SaveData _data;
        /// <summary>Overrides the save file location (tests).</summary>
        public static string PathOverride;

        public static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "sommyartgt_save.json");

        public static SaveData Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        public static event Action Changed;

        public static void Load()
        {
            try
            {
                _data = File.Exists(FilePath) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Save file could not be read, starting fresh: {e.Message}");
                _data = null;
            }
            _data ??= new SaveData();
        }

        public static void Save()
        {
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogError($"Could not save progress: {e.Message}");
            }
            Changed?.Invoke();
        }

        /// <summary>Starts a new career: deletes the save file.</summary>
        public static void ResetProgress()
        {
            _data = new SaveData();
            Save();
        }

        // --- Cars ------------------------------------------------------------------------
        public static bool Owns(string carId) => Data.ownedCars.Contains(carId);

        public static bool TryBuyCar(string carId, int price)
        {
            if (Owns(carId) || Data.credits < price) return false;
            Data.credits -= price;
            Data.ownedCars.Add(carId);
            Save();
            return true;
        }

        public static CarUpgrades UpgradesFor(string carId)
        {
            CarUpgrades u = Data.upgrades.Find(x => x.carId == carId);
            if (u == null)
            {
                u = new CarUpgrades { carId = carId };
                Data.upgrades.Add(u);
            }
            return u;
        }

        public static int GetLevel(CarUpgrades u, int kind) => kind switch
        {
            0 => u.engine, 1 => u.brakes, 2 => u.tyres, 3 => u.suspension, _ => u.weight,
        };

        private static void SetLevel(CarUpgrades u, int kind, int level)
        {
            switch (kind)
            {
                case 0: u.engine = level; break;
                case 1: u.brakes = level; break;
                case 2: u.tyres = level; break;
                case 3: u.suspension = level; break;
                default: u.weight = level; break;
            }
        }

        public static int NextUpgradePrice(string carId, int kind)
        {
            int level = GetLevel(UpgradesFor(carId), kind);
            return level >= MaxLevel ? -1 : UpgradePrices[level];
        }

        public static bool TryBuyUpgrade(string carId, int kind)
        {
            int price = NextUpgradePrice(carId, kind);
            if (price < 0 || Data.credits < price || !Owns(carId)) return false;
            Data.credits -= price;
            CarUpgrades u = UpgradesFor(carId);
            SetLevel(u, kind, GetLevel(u, kind) + 1);
            Save();
            return true;
        }

        /// <summary>Handling and power multipliers for a car's bought upgrades.</summary>
        public static VehicleTuning TuningFor(string carId)
        {
            CarUpgrades u = UpgradesFor(carId);
            VehicleTuning t = VehicleTuning.Stock;
            t.powerMultiplier = 1f + 0.06f * u.engine;
            t.brakeMultiplier = 1f + 0.08f * u.brakes;
            t.gripMultiplier = 1f + 0.04f * u.tyres;
            t.suspensionMultiplier = 1f + 0.08f * u.suspension;
            t.massMultiplier = 1f - 0.03f * u.weight;
            return t;
        }

        public static void ApplyUpgrades(VehicleController car, string carId) => car.ApplyTuning(TuningFor(carId));

        public static void SaveLook(string carId, Color paint, Color rims, int rimStyle, int spoiler)
        {
            CarUpgrades u = UpgradesFor(carId);
            u.paintR = paint.r; u.paintG = paint.g; u.paintB = paint.b;
            u.rimR = rims.r; u.rimG = rims.g; u.rimB = rims.b;
            u.rimStyle = rimStyle;
            u.spoiler = spoiler;
            Save();
        }

        /// <summary>Copies the saved look of a car into a race player slot.</summary>
        public static void LoadLook(string carId, PlayerSlot slot, Color defaultPaint)
        {
            CarUpgrades u = UpgradesFor(carId);
            slot.carId = carId;
            slot.paint = u.paintR >= 0f ? new Color(u.paintR, u.paintG, u.paintB) : defaultPaint;
            slot.rimColour = u.rimR >= 0f ? new Color(u.rimR, u.rimG, u.rimB) : new Color(0.75f, 0.75f, 0.78f);
            slot.rimStyle = u.rimStyle;
            slot.spoiler = u.spoiler;
        }

        // --- Laps and rewards -----------------------------------------------------------
        public static float GetBestLap(string trackId, string carId)
        {
            BestLap b = Data.bestLaps.Find(x => x.key == trackId + "|" + carId);
            return b?.time ?? 0f;
        }

        /// <summary>Records a lap; returns true if it is a new best for this track and car.</summary>
        public static bool RecordLap(string trackId, string carId, float time)
        {
            string key = trackId + "|" + carId;
            BestLap b = Data.bestLaps.Find(x => x.key == key);
            if (b != null && b.time <= time) return false;
            if (b == null) Data.bestLaps.Add(new BestLap { key = key, time = time });
            else b.time = time;
            Save();
            return true;
        }

        public static int RewardFor(int position, int field, RaceMode mode)
        {
            if (mode == RaceMode.Practice || mode == RaceMode.TimeTrial || mode == RaceMode.Multiplayer) return 0;
            int[] table = { 6000, 4000, 2800, 2000, 1400, 1000, 700, 500 };
            int reward = table[Mathf.Clamp(position - 1, 0, table.Length - 1)];
            if (field <= 1) reward = 500;
            return mode == RaceMode.Career ? reward * 2 : reward;
        }

        public static void AwardRace(RaceResult result)
        {
            if (result == null) return;
            bool changed = false;
            foreach (RaceResult.Entry e in result.entries)
            {
                if (e.playerIndex != 0) continue;   // credits belong to player one's save
                Data.credits += e.reward;
                if (result.mode != RaceMode.Practice)
                {
                    Data.racesRun++;
                    if (e.position == 1 && result.entries.Count > 1) Data.wins++;
                }
                if (result.mode == RaceMode.Career && RaceSession.CareerEvent >= 0)
                {
                    while (Data.careerPlaces.Count <= RaceSession.CareerEvent) Data.careerPlaces.Add(0);
                    int old = Data.careerPlaces[RaceSession.CareerEvent];
                    if (old == 0 || e.position < old) Data.careerPlaces[RaceSession.CareerEvent] = e.position;
                }
                changed = true;
            }
            if (changed) Save();
        }
    }
}

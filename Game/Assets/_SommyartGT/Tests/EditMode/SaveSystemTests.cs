using System.IO;
using NUnit.Framework;
using SommyartGT.Garage;
using SommyartGT.Racing;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    public class SaveSystemTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Application.temporaryCachePath, "save_test.json");
            if (File.Exists(_path)) File.Delete(_path);
            SaveSystem.PathOverride = _path;
            SaveSystem.Load();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.PathOverride = null;
            SaveSystem.Load();
            if (File.Exists(_path)) File.Delete(_path);
        }

        [Test]
        public void NewSave_StartsWithTwoCarsAndCredits()
        {
            Assert.IsTrue(SaveSystem.Owns("SGT_Vanguard"));
            Assert.IsTrue(SaveSystem.Owns("SGT_EkoR"));
            Assert.IsFalse(SaveSystem.Owns("SGT_Naija"));
            Assert.AreEqual(15000, SaveSystem.Data.credits);
        }

        [Test]
        public void BuyingNeedsCredits_AndPersists()
        {
            Assert.IsFalse(SaveSystem.TryBuyCar("SGT_Naija", 90000), "too expensive");
            Assert.IsTrue(SaveSystem.TryBuyCar("SGT_Zuma", 10000));
            Assert.AreEqual(5000, SaveSystem.Data.credits);
            SaveSystem.Load();   // read back from disk
            Assert.IsTrue(SaveSystem.Owns("SGT_Zuma"));
            Assert.AreEqual(5000, SaveSystem.Data.credits);
        }

        [Test]
        public void Upgrades_RaiseLevelAndTuning()
        {
            Assert.IsTrue(SaveSystem.TryBuyUpgrade("SGT_Vanguard", 0));
            Assert.AreEqual(1, SaveSystem.UpgradesFor("SGT_Vanguard").engine);
            Assert.That(SaveSystem.TuningFor("SGT_Vanguard").powerMultiplier, Is.GreaterThan(1f));
            Assert.IsFalse(SaveSystem.TryBuyUpgrade("SGT_Naija", 0), "cannot upgrade a car you do not own");
        }

        [Test]
        public void BestLap_KeepsTheFastest()
        {
            Assert.IsTrue(SaveSystem.RecordLap("T", "C", 100f));
            Assert.IsFalse(SaveSystem.RecordLap("T", "C", 105f));
            Assert.IsTrue(SaveSystem.RecordLap("T", "C", 98.5f));
            Assert.AreEqual(98.5f, SaveSystem.GetBestLap("T", "C"));
        }

        [Test]
        public void Rewards_DependOnModeAndPlace()
        {
            Assert.That(SaveSystem.RewardFor(1, 6, RaceMode.QuickRace), Is.GreaterThan(SaveSystem.RewardFor(4, 6, RaceMode.QuickRace)));
            Assert.AreEqual(0, SaveSystem.RewardFor(1, 1, RaceMode.TimeTrial));
            Assert.AreEqual(SaveSystem.RewardFor(2, 6, RaceMode.QuickRace) * 2, SaveSystem.RewardFor(2, 6, RaceMode.Career));
        }

        [Test]
        public void CorruptSaveFile_StartsFresh()
        {
            File.WriteAllText(_path, "{ not json");
            SaveSystem.Load();
            Assert.AreEqual(15000, SaveSystem.Data.credits);
        }
    }
}

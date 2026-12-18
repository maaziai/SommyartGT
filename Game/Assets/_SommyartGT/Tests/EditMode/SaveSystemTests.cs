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
            foreach (string f in new[] { _path, _path + ".bak", _path + ".tmp", _path + ".corrupt" })
                if (File.Exists(f)) File.Delete(f);
            SaveSystem.PathOverride = _path;
            SaveSystem.Load();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.PathOverride = null;
            SaveSystem.Load();
            foreach (string f in new[] { _path, _path + ".bak", _path + ".tmp", _path + ".corrupt" })
                if (File.Exists(f)) File.Delete(f);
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
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            SaveSystem.Load();
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(15000, SaveSystem.Data.credits);
            Assert.IsTrue(SaveSystem.LoadFailed, "the player is told the save could not be read");
            Assert.IsTrue(File.Exists(_path + ".corrupt"), "the unreadable save is kept");
        }

        [Test]
        public void SaveFromTheOldFolder_IsCarriedOverOnce()
        {
            string old = _path + ".legacy";
            try
            {
                Assert.IsTrue(SaveSystem.TryBuyCar("SGT_Zuma", 10000));
                File.Copy(_path, old, true);
                foreach (string f in new[] { _path, _path + ".bak" }) if (File.Exists(f)) File.Delete(f);
                SaveSystem.LegacyPathOverride = old;
                SaveSystem.Load();
                Assert.IsTrue(SaveSystem.Owns("SGT_Zuma"), "old progress carried over");
                Assert.IsTrue(File.Exists(old), "the old file is kept");

                Assert.IsTrue(SaveSystem.ResetProgress());
                SaveSystem.Load();
                Assert.IsFalse(SaveSystem.Owns("SGT_Zuma"), "never overwrites a newer save");
            }
            finally
            {
                SaveSystem.LegacyPathOverride = null;
                if (File.Exists(old)) File.Delete(old);
            }
        }

        [Test]
        public void CorruptSaveFile_IsRecoveredFromTheBackup()
        {
            Assert.IsTrue(SaveSystem.TryBuyCar("SGT_Zuma", 10000));   // first save: no backup yet
            Assert.IsTrue(SaveSystem.TryBuyUpgrade("SGT_Zuma", 0));    // second save keeps the first as .bak
            Assert.IsTrue(File.Exists(_path + ".bak"));
            File.WriteAllText(_path, "{ not json");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            SaveSystem.Load();
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            Assert.IsFalse(SaveSystem.LoadFailed);
            Assert.IsTrue(SaveSystem.Owns("SGT_Zuma"), "progress from the backup");
            Assert.AreEqual(5000, SaveSystem.Data.credits);
        }

        [Test]
        public void FailedSave_UndoesThePurchase()
        {
            // A save path inside a folder that is really a file cannot be written.
            string blocker = _path + ".blocker";
            File.WriteAllText(blocker, "");
            SaveSystem.PathOverride = Path.Combine(blocker, "save.json");
            try
            {
                SaveSystem.Load();
                int credits = SaveSystem.Data.credits;
                string failure = null;
                System.Action<string> onFail = m => failure = m;
                SaveSystem.SaveFailed += onFail;
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
                bool bought = SaveSystem.TryBuyCar("SGT_Zuma", 10000);
                bool upgraded = SaveSystem.TryBuyUpgrade("SGT_Vanguard", 0);
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
                SaveSystem.SaveFailed -= onFail;
                Assert.IsFalse(bought);
                Assert.IsFalse(upgraded);
                Assert.IsFalse(SaveSystem.Owns("SGT_Zuma"));
                Assert.AreEqual(0, SaveSystem.UpgradesFor("SGT_Vanguard").engine);
                Assert.AreEqual(credits, SaveSystem.Data.credits, "credits given back");
                Assert.IsNotNull(failure, "the menu is told");
            }
            finally
            {
                SaveSystem.PathOverride = _path;
                File.Delete(blocker);
            }
        }
    }
}

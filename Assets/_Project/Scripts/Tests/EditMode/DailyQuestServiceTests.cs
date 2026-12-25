using System;
using NUnit.Framework;
using PawArena.Core.Economy;
using PawArena.Core.Quests;
using PawArena.Tests.EditMode.Fakes;

namespace PawArena.Tests.EditMode
{
    /// <summary>Verifies daily progress, idempotent rewards, and UTC reset behavior.</summary>
    public sealed class DailyQuestServiceTests
    {
        [Test]
        public void ReportMatch_UpdatesAllApplicableQuestProgressAndClampsTargets()
        {
            var clock = new FakeClock { UtcNow = DateTimeOffset.UnixEpoch };
            var service = new DailyQuestService(clock, new WalletService(clock), "player");

            for (var index = 0; index < 8; index++)
            {
                service.ReportMatch(index == 0, index < 4);
            }

            Assert.That(service.GetProgress(DailyQuestId.PlayMatches).Progress, Is.EqualTo(5));
            Assert.That(service.GetProgress(DailyQuestId.WinMatches).Progress, Is.EqualTo(1));
            Assert.That(service.GetProgress(DailyQuestId.PlayWithFriend).Progress, Is.EqualTo(3));
        }

        [Test]
        public void TryClaim_RequiresCompletionAndCreditsCoinsOnlyOnce()
        {
            var clock = new FakeClock { UtcNow = DateTimeOffset.UnixEpoch };
            var wallet = new WalletService(clock);
            var service = new DailyQuestService(clock, wallet, "player");

            Assert.That(
                service.TryClaim(DailyQuestId.PlayMatches),
                Is.EqualTo(DailyQuestClaimResult.NotCompleted));
            for (var index = 0; index < 5; index++)
            {
                service.ReportMatch(false, false);
            }

            Assert.That(
                service.TryClaim(DailyQuestId.PlayMatches),
                Is.EqualTo(DailyQuestClaimResult.Success));
            Assert.That(
                service.TryClaim(DailyQuestId.PlayMatches),
                Is.EqualTo(DailyQuestClaimResult.AlreadyClaimed));
            Assert.That(wallet.GetBalance(CurrencyType.Coins), Is.EqualTo(50L));
        }

        [Test]
        public void Claim_ReplacesOnlyItsOwnSlot_UntilPoolExhausted()
        {
            var clock = new FakeClock { UtcNow = DateTimeOffset.UnixEpoch };
            var service = new DailyQuestService(clock, new WalletService(clock), "player");
            for (int i = 0; i < 10; i++) service.ReportMatch(true, true, 1);
            Assert.That(service.TryClaim(DailyQuestId.PlayTen), Is.EqualTo(DailyQuestClaimResult.NotCompleted));
            int claimed = 0;
            foreach (var slot in new[] { 1, 1, 2, 0, 1, 2 })
            {
                var before = service.GetSlot(slot);
                Assert.That(before.IsClaimed, Is.False);
                Assert.That(service.TryClaim(before.QuestId), Is.EqualTo(DailyQuestClaimResult.Success));
                Assert.That(service.TryClaim(before.QuestId), Is.EqualTo(DailyQuestClaimResult.AlreadyClaimed));
                int visible = 0;
                for (int i = 0; i < 3; i++) if (!service.GetSlot(i).IsClaimed) visible++;
                Assert.That(visible, Is.EqualTo(Math.Min(3, 6 - ++claimed)));
            }
            clock.UtcNow = clock.UtcNow.AddDays(1);
            Assert.That(service.GetSlot(1).QuestId, Is.EqualTo(DailyQuestId.WinMatches));
            Assert.That(service.GetSlot(1).Progress, Is.Zero);
        }

        [Test]
        public void RefreshDailyReset_NextUtcDay_ClearsProgressAndAllowsNewReward()
        {
            var clock = new FakeClock { UtcNow = DateTimeOffset.UnixEpoch };
            var wallet = new WalletService(clock);
            var service = new DailyQuestService(clock, wallet, "player");
            for (var index = 0; index < 5; index++)
            {
                service.ReportMatch(false, false);
            }

            Assert.That(service.TryClaim(DailyQuestId.PlayMatches), Is.EqualTo(DailyQuestClaimResult.Success));
            clock.UtcNow = clock.UtcNow.AddDays(1);

            Assert.That(service.RefreshDailyReset(), Is.True);
            Assert.That(service.GetProgress(DailyQuestId.PlayMatches).Progress, Is.Zero);
            Assert.That(service.GetProgress(DailyQuestId.PlayMatches).IsClaimed, Is.False);

            for (var index = 0; index < 5; index++)
            {
                service.ReportMatch(false, false);
            }

            Assert.That(service.TryClaim(DailyQuestId.PlayMatches), Is.EqualTo(DailyQuestClaimResult.Success));
            Assert.That(wallet.GetBalance(CurrencyType.Coins), Is.EqualTo(100L));
        }
    }
}

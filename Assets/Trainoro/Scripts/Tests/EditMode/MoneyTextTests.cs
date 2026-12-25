using NUnit.Framework;

namespace Trainoro.Tests
{
    /// <summary>KI-085: the top bar's balance stays short enough for one line.</summary>
    public class MoneyTextTests
    {
        [Test]
        public void ExactUpTo10Million_ThenMillionsAndBillions()
        {
            Assert.AreEqual($"${1068056:N0}", TrainingHallUI.MoneyText(1068056));
            Assert.AreEqual($"${9999999:N0}", TrainingHallUI.MoneyText(9999999));
            Assert.AreEqual($"${12.35:0.##}M", TrainingHallUI.MoneyText(12_345_678));
            Assert.AreEqual($"-${1234:N0}", TrainingHallUI.MoneyText(-1234));
            Assert.AreEqual($"${123.4:0.#}M", TrainingHallUI.MoneyText(123_400_000));
            Assert.AreEqual($"-${150:0.#}M", TrainingHallUI.MoneyText(-150_000_000));
            Assert.AreEqual($"${2.5:0.##}B", TrainingHallUI.MoneyText(2_500_000_000L));
            Assert.LessOrEqual(TrainingHallUI.MoneyText(int.MaxValue).Length, 8);
        }

        /// <summary>ECO-005: three daily costs share one row of the hall panel.</summary>
        [Test]
        public void DailyCosts_NoMinusZero_AndShortFrom10000()
        {
            Assert.AreEqual("$0", TrainingHallUI.CostText(0));
            Assert.AreEqual($"-${1043:N0}", TrainingHallUI.CostText(1043));
            Assert.AreEqual($"-${9999:N0}", TrainingHallUI.CostText(9999));
            Assert.AreEqual("-$10.0k", TrainingHallUI.CostText(10000));
            Assert.AreEqual("-$12.3k", TrainingHallUI.CostText(12345));
            Assert.AreEqual($"+${50:N0}", TrainingHallUI.CostText(-50));
        }

        [Test]
        public void SoldClubs_AreNamedInOneMessage()
        {
            Assert.AreEqual("A", TrainingHallUI.JoinNames(new[] { "A" }));
            Assert.AreEqual("A and B", TrainingHallUI.JoinNames(new[] { "A", "B" }));
            Assert.AreEqual("A, B and C", TrainingHallUI.JoinNames(new[] { "A", "B", "C" }));
        }
    }
}

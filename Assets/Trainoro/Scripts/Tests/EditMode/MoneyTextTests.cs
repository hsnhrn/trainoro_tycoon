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
    }
}

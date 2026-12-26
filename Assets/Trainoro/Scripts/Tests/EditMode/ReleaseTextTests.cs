using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>The texts the store and the font licence ask for are in the game and finished.</summary>
    public class ReleaseTextTests
    {
        [TestCase("privacy"), TestCase("licences")]
        public void TextIsThereWithoutPlaceholders(string file)
        {
            var text = Resources.Load<TextAsset>("Licences/" + file);
            Assert.IsNotNull(text);
            Assert.Greater(text.text.Length, 500);
            StringAssert.DoesNotContain("[", text.text);
        }
    }
}

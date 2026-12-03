using AttributesLib.Lifecycle;
using AttributesLib.Processing;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class AdvancedProcessingTests
    {
        private static readonly int[] _expected = [12, 20];

        [Test]
        public void BarrelUsesRecipeMultiplierAndRetainsUnconsumedRemainder()
        {
            int[] consumed = BarrelConsumption.Calculate([(30, 3), (20, null)], 8, 2);
            Assert.That(consumed, Is.EqualTo(_expected));
        }

        private static readonly int[] _expectedArray = [0, 15];

        [Test]
        public void BarrelIgnoresZeroConsumptionAndConsumesOtherInput()
        {
            int[] consumed = BarrelConsumption.Calculate([(10, 0), (15, null)], 4, 2);
            Assert.That(consumed, Is.EqualTo(_expectedArray));
        }

        [Test]
        public void BarrelRejectsInvalidOutputRatio()
        {
            Assert.Multiple(() =>
            {
                Assert.That(BarrelConsumption.Calculate([(10, 2)], 3, 2), Is.Empty);
                Assert.That(BarrelConsumption.Calculate([(10, -2)], 4, 2), Is.Empty);
            });
        }

        [Test]
        public void VanillaInteractionMarkerMustExplicitlyOptIn()
        {
            Item item = new();
            Assert.That(VanillaInteractionHooks.IsEnabled(item, VanillaInteractionHooks.ITEM_BLOCK_TRIGGER), Is.False);
            item.Attributes = new JsonObject(JObject.Parse("""{"attributeslibInteractions":["attributeslib:item-on-block"]}"""));
            Assert.Multiple(() =>
            {
                Assert.That(VanillaInteractionHooks.IsEnabled(item, VanillaInteractionHooks.ITEM_BLOCK_TRIGGER), Is.True);
                Assert.That(VanillaInteractionHooks.IsEnabled(item, VanillaInteractionHooks.ITEM_TRIGGER), Is.False);
            });
            item.Attributes = new JsonObject(JObject.Parse("""{"attributeslibInteractions":true}"""));
            Assert.That(VanillaInteractionHooks.IsEnabled(item, VanillaInteractionHooks.ITEM_BLOCK_TRIGGER), Is.False);
        }
    }
}

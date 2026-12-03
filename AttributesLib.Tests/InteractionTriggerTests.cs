using AttributesLib.Lifecycle;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class InteractionTriggerTests
    {
        [TestCase(EnumMouseButton.Right, EnumModifierKey.CTRL, true)]
        [TestCase(EnumMouseButton.Right, (EnumModifierKey)0, false)]
        [TestCase(EnumMouseButton.Right, EnumModifierKey.CTRL | EnumModifierKey.SHIFT, false)]
        [TestCase(EnumMouseButton.Right, EnumModifierKey.CTRL | EnumModifierKey.ALT, false)]
        [TestCase(EnumMouseButton.Left, EnumModifierKey.CTRL, false)]
        public void InventoryGestureIsExplicit(EnumMouseButton button, EnumModifierKey modifiers, bool expected) => Assert.That(VanillaInteractionHooks.IsInventoryGesture(button, modifiers), Is.EqualTo(expected));

        [Test]
        public void EntitySelectionTakesPriorityOverBlock()
        {
            Assert.Multiple(() =>
            {
                Assert.That(VanillaInteractionHooks.SelectHeldTrigger(new BlockSelection(), new EntitySelection()), Is.EqualTo(VanillaInteractionHooks.ITEM_ENTITY_TRIGGER));
                Assert.That(VanillaInteractionHooks.SelectHeldTrigger(new BlockSelection(), null), Is.EqualTo(VanillaInteractionHooks.ITEM_BLOCK_TRIGGER));
                Assert.That(VanillaInteractionHooks.SelectHeldTrigger(null, null), Is.EqualTo(VanillaInteractionHooks.ITEM_TRIGGER));
            });
        }

        [Test]
        public void MarkerRequiresExactStringAndArray()
        {
            JObject properties = new()
            {
                ["attributeslibInteractions"] = new JArray(15, VanillaInteractionHooks.ENTITY_TRIGGER)
            };
            Assert.Multiple(() =>
            {
                Assert.That(VanillaInteractionHooks.HasMarker(properties, VanillaInteractionHooks.ENTITY_TRIGGER), Is.True);
                Assert.That(VanillaInteractionHooks.HasMarker(properties, VanillaInteractionHooks.ITEM_ITEM_TRIGGER), Is.False);
            });
            properties["attributeslibInteractions"] = VanillaInteractionHooks.ENTITY_TRIGGER;
            Assert.Multiple(() =>
            {
                Assert.That(VanillaInteractionHooks.HasMarker(properties, VanillaInteractionHooks.ENTITY_TRIGGER), Is.False);
                Assert.That(VanillaInteractionHooks.HasMarker(null, VanillaInteractionHooks.ENTITY_TRIGGER), Is.False);
            });
        }
    }
}

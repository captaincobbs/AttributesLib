using AttributesLib.Lifecycle;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;

namespace AttributesLib.Tests;

public sealed class InteractionTriggerTests
{
    [TestCase(EnumMouseButton.Right, EnumModifierKey.CTRL, true)]
    [TestCase(EnumMouseButton.Right, (EnumModifierKey)0, false)]
    [TestCase(EnumMouseButton.Right, EnumModifierKey.CTRL | EnumModifierKey.SHIFT, false)]
    [TestCase(EnumMouseButton.Right, EnumModifierKey.CTRL | EnumModifierKey.ALT, false)]
    [TestCase(EnumMouseButton.Left, EnumModifierKey.CTRL, false)]
    public void InventoryGestureIsExplicit(EnumMouseButton button, EnumModifierKey modifiers, bool expected)
    {
        Assert.That(VanillaInteractionHooks.IsInventoryGesture(button, modifiers), Is.EqualTo(expected));
    }

    [Test]
    public void EntitySelectionTakesPriorityOverBlock()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VanillaInteractionHooks.SelectHeldTrigger(new BlockSelection(), new EntitySelection()), Is.EqualTo(VanillaInteractionHooks.ItemEntityTrigger));
            Assert.That(VanillaInteractionHooks.SelectHeldTrigger(new BlockSelection(), null), Is.EqualTo(VanillaInteractionHooks.ItemBlockTrigger));
            Assert.That(VanillaInteractionHooks.SelectHeldTrigger(null, null), Is.EqualTo(VanillaInteractionHooks.ItemTrigger));
        });
    }

    [Test]
    public void MarkerRequiresExactStringAndArray()
    {
        JObject properties = new()
        {
            ["attributeslibInteractions"] = new JArray(15, VanillaInteractionHooks.EntityTrigger)
        };
        Assert.Multiple(() =>
        {
            Assert.That(VanillaInteractionHooks.HasMarker(properties, VanillaInteractionHooks.EntityTrigger), Is.True);
            Assert.That(VanillaInteractionHooks.HasMarker(properties, VanillaInteractionHooks.ItemItemTrigger), Is.False);
        });
        properties["attributeslibInteractions"] = VanillaInteractionHooks.EntityTrigger;
        Assert.Multiple(() =>
        {
            Assert.That(VanillaInteractionHooks.HasMarker(properties, VanillaInteractionHooks.EntityTrigger), Is.False);
            Assert.That(VanillaInteractionHooks.HasMarker(null, VanillaInteractionHooks.EntityTrigger), Is.False);
        });
    }
}

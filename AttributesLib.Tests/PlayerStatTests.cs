using AttributesLib.PlayerStats;
using AttributesLib.Storage;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class PlayerStatTests
    {
        [Test]
        public void RemovingTemporaryModifierPreservesOtherSources()
        {
            EntityStats nativeStats = new(new EntityPlayer());
            CharacterAttributeStore stats = new(nativeStats);
            stats.SetModifier(PlayerStatCodes.WALK_SPEED, "other-mod", 0.2f);
            stats.SetModifier(PlayerStatCodes.WALK_SPEED, "cobbsclasses-conditional", 0.1f, persistent: false);

            Vintagestory.API.Datastructures.OrderedDictionary<string, EntityStat<float>> entries = nativeStats.Single(entry => entry.Key == PlayerStatCodes.WALK_SPEED).Value.ValuesByKey;
            Assert.Multiple(() =>
            {
                Assert.That(entries["other-mod"].Persistent, Is.True);
                Assert.That(entries["cobbsclasses-conditional"].Persistent, Is.False);
                Assert.That(stats.GetEffective(PlayerStatCodes.WALK_SPEED), Is.EqualTo(1.3f).Within(0.0001f));

                Assert.That(stats.RemoveModifier(PlayerStatCodes.WALK_SPEED, "cobbsclasses-conditional"), Is.True);
            });
            Assert.That(stats.GetEffective(PlayerStatCodes.WALK_SPEED), Is.EqualTo(1.2f).Within(0.0001f));
        }

        [Test]
        public void DurabilityCombinesEachStatOnce()
        {
            EntityStats stats = new(new EntityPlayer());
            stats.Set(PlayerStatCodes.GLOBAL_DURABILITY_LOSS, "test", -0.25f);
            stats.Set(PlayerStatCodes.TOOL_DURABILITY_LOSS, "test", -0.125f);

            Assert.That(PlayerStatHooks.CombineDurabilityStats(stats,
                [PlayerStatCodes.GLOBAL_DURABILITY_LOSS, PlayerStatCodes.TOOL_DURABILITY_LOSS, PlayerStatCodes.TOOL_DURABILITY_LOSS, null]),
                Is.EqualTo(0.625d));
        }

        [TestCase(0.24, 1)]
        [TestCase(0.26, 0)]
        public void FractionalDurabilityLossUsesRandomRounding(double roll, int expected) => Assert.That(PlayerStatHooks.ScaleDurability(new FixedRandom(roll), 1, 0.25), Is.EqualTo(expected));

        private sealed class FixedRandom(double value) : Random
        {
            public override double NextDouble() => value;
        }
    }
}

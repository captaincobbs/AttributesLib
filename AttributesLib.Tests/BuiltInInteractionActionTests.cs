using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Interactions;
using AttributesLib.Registry;
using AttributesLib.Requirements;
using AttributesLib.Serialization;
using AttributesLib.Storage;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class BuiltInInteractionActionTests
    {
        private AttributeRegistry registry = null!;
        private AttributeSerializerRegistry serializers = null!;
        private AttributeInteractionActionRegistry actions = null!;
        private AttributeDefinition<float> nutrition = null!;
        private AttributeDefinition<bool> seasoned = null!;
        private AttributeDefinition<long> exact = null!;
        private Item item = null!;
        private DummySlot held = null!;
        private DummySlot target = null!;
        private AttributeInteractionContext context = null!;

        [SetUp]
        public void Setup()
        {
            registry = new();
            serializers = new();
            BuiltInSerializers.Register(serializers);
            actions = new();
            nutrition = new("test:nutrition", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, value => value is >= 0f and <= 2f);
            seasoned = new("test:seasoned", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            exact = new("test:exact", 0L, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(nutrition);
            registry.Register(seasoned);
            registry.Register(exact);
            BuiltInInteractionActions.Register(actions, registry, Store);
            item = new Item { ItemId = 123, Code = new AssetLocation("test", "grain"), MaxStackSize = 64 };
            held = new DummySlot(new ItemStack(item, 3));
            target = new DummySlot(new ItemStack(item, 4));
            context = new(new AttributeRequirementContext().AddStore("heldItem", Store(held.Itemstack!)).AddStore("targetItem", Store(target.Itemstack!)))
            {
                HeldItem = held,
                TargetItem = target
            };
        }

        private IAttributeStore Store(ItemStack stack) => new ItemStackAttributeStore(registry, serializers, stack);

        private bool Execute(string action, string parameters) => actions.Bind("attributeslib:" + action, JObject.Parse(parameters)).Execute(context);

        [Test]
        public void SuccessfulSequenceConsumesAndModifies()
        {
            Assert.That(Execute("sequence", """
            {"actions":[
              {"action":"attributeslib:set-attribute","parameters":{"target":"targetItem","attribute":"test:seasoned","value":true}},
              {"action":"attributeslib:modify-attribute","parameters":{"target":"targetItem","attribute":"test:nutrition","operation":"multiply","value":1.15}},
              {"action":"attributeslib:consume-item","parameters":{"target":"heldItem","quantity":1,"code":"test:grain"}}
            ]}
            """), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(held.StackSize, Is.EqualTo(2));
                Assert.That(Store(target.Itemstack!).Get(seasoned), Is.True);
                Assert.That(Store(target.Itemstack!).Get(nutrition), Is.EqualTo(1.15f).Within(0.00001));
            });
        }

        [Test]
        public void InsufficientCombinedQuantityRollsBackAllChanges()
        {
            ItemStack originalHeld = held.Itemstack!;
            ItemStack originalTarget = target.Itemstack!;
            Assert.That(Execute("sequence", """
            {"actions":[
              {"action":"attributeslib:consume-item","parameters":{"target":"heldItem","quantity":2}},
              {"action":"attributeslib:set-attribute","parameters":{"target":"targetItem","attribute":"test:seasoned","value":true}},
              {"action":"attributeslib:consume-item","parameters":{"target":"heldItem","quantity":2}}
            ]}
            """), Is.False);
            Assert.Multiple(() =>
            {
                Assert.That(held.Itemstack, Is.SameAs(originalHeld));
                Assert.That(target.Itemstack, Is.SameAs(originalTarget));
                Assert.That(held.StackSize, Is.EqualTo(3));
                Assert.That(Store(target.Itemstack!).Contains(seasoned.Code), Is.False);
            });
        }

        [Test]
        public void InvalidResultAndDivisionByZeroDecline()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Execute("modify-attribute", """{"target":"targetItem","attribute":"test:nutrition","operation":"add","value":2}"""), Is.False);
                Assert.That(Execute("modify-attribute", """{"target":"targetItem","attribute":"test:nutrition","operation":"divide","value":0}"""), Is.False);
                Assert.That(Store(target.Itemstack!).Contains(nutrition.Code), Is.False);
            });
        }

        [Test]
        public void ExpressionsSeePreviousStagedValues()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Execute("sequence", """
            {"actions":[
              {"action":"attributeslib:set-attribute","parameters":{"target":"heldItem","attribute":"test:nutrition","value":1.5}},
              {"action":"attributeslib:set-attribute","parameters":{"target":"targetItem","attribute":"test:nutrition","value":{"op":"clamp","args":[{"op":"add","args":[{"target":"heldItem","attribute":"test:nutrition"},0.25]},0,2]}}}
            ]}
            """), Is.True);
                Assert.That(Store(target.Itemstack!).Get(nutrition), Is.EqualTo(1.75f));
            });
        }

        [Test]
        public void TransferThenRemovePreservesDefault()
        {
            Store(held.Itemstack!).Set(nutrition, 1.5f);
            Assert.Multiple(() =>
            {
                Assert.That(Execute("transfer-attribute", """{"source":"heldItem","target":"targetItem","attribute":"test:nutrition"}"""), Is.True);
                Assert.That(Store(target.Itemstack!).Get(nutrition), Is.EqualTo(1.5f));
                Assert.That(Execute("remove-attribute", """{"target":"targetItem","attribute":"test:nutrition"}"""), Is.True);
            });
            Assert.That(Store(target.Itemstack!).Get(nutrition), Is.EqualTo(1f));
        }

        [Test]
        public void ExactIntegerAndFractionalRejection()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Execute("set-attribute", """{"target":"targetItem","attribute":"test:exact","value":9007199254740993}"""), Is.True);
                Assert.That(Store(target.Itemstack!).Get(exact), Is.EqualTo(9007199254740993L));
                Assert.That(Execute("set-attribute", """{"target":"targetItem","attribute":"test:exact","value":0.5}"""), Is.False);
            });
        }

        [Test]
        public void LegacyCallbacksCannotJoinSequence()
        {
            actions.Register("test:legacy", _ => new AttributeInteractionAction(_ => true));
            Assert.Throws<ArgumentException>(() => actions.Bind("attributeslib:sequence", JObject.Parse("""
            {"actions":[{"action":"test:legacy"}]}
            """)));
        }

        [Test]
        public void CustomPreparationCanJoinSequenceWithoutLeakingLiveStore()
        {
            IAttributeStore? retained = null;
            actions.Register("test:prepare", _ => AttributeInteractionAction.Staged(transaction =>
            {
                retained = transaction.EditItemAttributes("targetItem");
                retained.Set(seasoned, true);
                return true;
            }));
            Assert.That(Execute("sequence", """{"actions":[{"action":"test:prepare"}]}"""), Is.True);
            retained!.Set(seasoned, false);
            Assert.That(Store(target.Itemstack!).Get(seasoned), Is.True);
        }

        [Test]
        public void MissingSlotAndUnknownReferenceDecline()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Execute("set-attribute", """
            {"target":"targetItem","attribute":"test:nutrition","value":{"target":"missing","attribute":"test:nutrition"}}
            """), Is.False);
                Assert.That(Execute("consume-item", """{"target":"heldItem","quantity":1.5}"""), Is.False);
                Assert.That(held.StackSize, Is.EqualTo(3));
            });
        }

        [Test]
        public void StandaloneExpressionsValidateArguments()
        {
            Assert.Throws<ArgumentException>(() => AttributeExpression.Parse(JObject.Parse("""{"op":"add","args":[1]}""")));
            Assert.Throws<ArgumentException>(() => AttributeExpression.Parse(JObject.Parse("""{"target":"heldItem","attribute":"test:nutrition","characterStat":"test"}""")));
            AttributeExpression expression = AttributeExpression.Parse(JObject.Parse("""{"op":"random","args":[0.25,0.5]}"""));
            Assert.That(expression.Evaluate(context.Requirements, registry, new Random(123)), Is.InRange(0.25m, 0.5m));
        }

        [Test]
        public void ClientActionNeverCommits()
        {
            AttributeInteractionActionRegistry clientActions = new();
            BuiltInInteractionActions.Register(clientActions, registry, Store, EnumAppSide.Client);
            AttributeInteractionAction action = clientActions.Bind("attributeslib:consume-item", JObject.Parse("""{"target":"heldItem","quantity":1}"""));
            Assert.Multiple(() =>
            {
                Assert.That(action.Execute(context), Is.False);
                Assert.That(held.StackSize, Is.EqualTo(3));
            });
        }

        [Test]
        public void JsonLoaderBindsBuiltInSequence()
        {
            AttributeInteractionRegistry interactions = new();
            ModRequirementEvaluator mods = new(_ => false);
            JsonAttributeInteractionLoader loader = new(interactions, actions, mods);
            List<string> warnings = [];
            Assert.That(loader.Load("""
            [{"code":"season","trigger":"attributeslib:item-on-item","action":"attributeslib:sequence","parameters":{"actions":[
            {"action":"attributeslib:set-attribute","parameters":{"target":"targetItem","attribute":"test:seasoned","value":true}},
            {"action":"attributeslib:consume-item","parameters":{"target":"heldItem","quantity":1}}
            ]}}]
            """, "test", warnings.Add), Is.EqualTo(1));
            AttributeInteractionService service = new(interactions, new AttributeRequirementEvaluator(registry, mods), EnumAppSide.Server);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("attributeslib:item-on-item", context), Is.EqualTo(AttributeInteractionResult.Executed));
                Assert.That(warnings, Is.Empty);
                Assert.That(held.StackSize, Is.EqualTo(2));
            });
        }
        [Test]
        public void RequireItemPreventsAccidentalTargetModification()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Execute("sequence", """
            {"actions":[
              {"action":"attributeslib:require-item","parameters":{"target":"targetItem","code":"test:grain","maxQuantity":1}},
              {"action":"attributeslib:set-attribute","parameters":{"target":"targetItem","attribute":"test:seasoned","value":true}}
            ]}
            """), Is.False);
                Assert.That(Store(target.Itemstack!).Get(seasoned), Is.False);
                Assert.That(Execute("require-item", """{"target":"targetItem","code":"test:grain","minQuantity":4,"maxQuantity":4}"""), Is.True);
            });
        }
        [Test]
        public void DamageItemIsStagedAndBreaksOnlyAfterCommit()
        {
            item.Durability = 10;
            held.Itemstack = new ItemStack(item, 1);
            Assert.Multiple(() =>
            {
                Assert.That(Execute("sequence", """
            {"actions":[
              {"action":"attributeslib:damage-item","parameters":{"target":"heldItem","quantity":3}},
              {"action":"attributeslib:consume-item","parameters":{"target":"targetItem","quantity":100}}
            ]}
            """), Is.False);
                Assert.That(item.GetRemainingDurability(held.Itemstack!), Is.EqualTo(10));
                Assert.That(Execute("damage-item", """{"target":"heldItem","quantity":3}"""), Is.True);
                Assert.That(item.GetRemainingDurability(held.Itemstack!), Is.EqualTo(7));
                Assert.That(Execute("damage-item", """{"target":"heldItem","quantity":7}"""), Is.True);
                Assert.That(held.Empty, Is.True);
            });
        }
    }
}
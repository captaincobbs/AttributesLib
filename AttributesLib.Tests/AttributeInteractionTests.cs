using AttributesLib.Interactions;
using AttributesLib.Registry;
using AttributesLib.Requirements;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class AttributeInteractionTests
    {
        private AttributeInteractionRegistry registry = null!;
        private AttributeRequirementEvaluator evaluator = null!;
        private AttributeInteractionContext context = null!;
        private static readonly string[] expected = ["a", "z"];

        [SetUp]
        public void Setup()
        {
            registry = new();
            evaluator = new(new AttributeRegistry(), new ModRequirementEvaluator(_ => false));
            context = new(new AttributeRequirementContext());
        }

        [Test]
        public void CheckDoesNotExecute()
        {
            int calls = 0;
            registry.Register(new("test:prepare", "test:use", _ => { calls++; return true; }));
            AttributeInteractionService service = new(registry, evaluator, EnumAppSide.Server);
            Assert.Multiple(() =>
            {
                Assert.That(service.Check("test:prepare", context), Is.EqualTo(AttributeInteractionResult.Ready));
                Assert.That(calls, Is.Zero);
                Assert.That(service.TryExecute("test:prepare", context), Is.EqualTo(AttributeInteractionResult.Executed));
            });
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void ClientCannotExecute()
        {
            registry.Register(new("test:prepare", "test:use", _ => throw new InvalidOperationException(),
                isApplicable: _ => throw new InvalidOperationException()));
            AttributeInteractionService service = new(registry, evaluator, EnumAppSide.Client);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecute("test:prepare", context), Is.EqualTo(AttributeInteractionResult.NotAuthoritative));
                Assert.That(service.TryExecuteFirst("test:use", context), Is.EqualTo(AttributeInteractionResult.NotAuthoritative));
            });
        }

        [Test]
        public void RequirementsAreRechecked()
        {
            bool allowed = true;
            evaluator.RegisterPredicate("test:allowed", (_, _) => allowed);
            registry.Register(new("test:prepare", "test:use", _ => throw new InvalidOperationException(), new AttributeRequirementGroup { AllOf = [new AttributeRequirement { Predicate = "test:allowed" }] }));
            AttributeInteractionService service = new(registry, evaluator, EnumAppSide.Server);
            Assert.That(service.Check("test:prepare", context), Is.EqualTo(AttributeInteractionResult.Ready));
            allowed = false;
            Assert.That(service.TryExecute("test:prepare", context), Is.EqualTo(AttributeInteractionResult.RequirementsNotMet));
        }

        [Test]
        public void PriorityAndCodeDetermineOrder()
        {
            List<string> calls = [];
            registry.Register(new("test:z", "test:use", _ => { calls.Add("z"); return true; }, priority: 1));
            registry.Register(new("test:a", "test:use", _ => { calls.Add("a"); return false; }, priority: 1));
            registry.Register(new("test:high", "test:use", _ => throw new InvalidOperationException(), isApplicable: _ => false, priority: 2));
            registry.Register(new("test:low", "test:use", _ => throw new InvalidOperationException()));
            AttributeInteractionService service = new(registry, evaluator, EnumAppSide.Server);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", context), Is.EqualTo(AttributeInteractionResult.Executed));
                Assert.That(calls, Is.EqualTo(expected));
            });
        }

        [Test]
        public void ExceptionsDoNotTriggerFallback()
        {
            int calls = 0;
            registry.Register(new("test:a", "test:use", _ => throw new InvalidOperationException()));
            registry.Register(new("test:b", "test:use", _ => { calls++; return true; }));
            AttributeInteractionService service = new(registry, evaluator, EnumAppSide.Server);
            Assert.Throws<InvalidOperationException>(() => service.TryExecuteFirst("test:use", context));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void RegistryRejectsDuplicatesAndLateRegistration()
        {
            AttributeInteractionDefinition definition = new("test:a", "test:use", _ => true);
            registry.Register(definition);
            Assert.Throws<InvalidOperationException>(() => registry.Register(definition));
            registry.Lock();
            Assert.Throws<Exceptions.RegistryLockedException>(() => registry.Register(new("test:b", "test:use", _ => true)));
        }

        [Test]
        public void UnknownAndDeclinedActionsAreDistinguished()
        {
            registry.Register(new("test:a", "test:use", _ => false));
            AttributeInteractionService service = new(registry, evaluator, EnumAppSide.Server);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecute("test:missing", context), Is.EqualTo(AttributeInteractionResult.NotFound));
                Assert.That(service.TryExecuteFirst("test:missing", context), Is.EqualTo(AttributeInteractionResult.NotFound));
                Assert.That(service.TryExecuteFirst("test:use", context), Is.EqualTo(AttributeInteractionResult.Declined));
            });
        }
    }
}

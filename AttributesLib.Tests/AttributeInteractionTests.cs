using AttributesLib.Interactions;
using AttributesLib.Registry;
using AttributesLib.Requirements;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class AttributeInteractionTests
    {
        private AttributeInteractionRegistry _registry = null!;
        private AttributeRequirementEvaluator _evaluator = null!;
        private AttributeInteractionContext _context = null!;
        private static readonly string[] _expected = ["a", "z"];

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _evaluator = new(new AttributeRegistry(), new ModRequirementEvaluator(_ => false));
            _context = new(new AttributeRequirementContext());
        }

        [Test]
        public void CheckDoesNotExecute()
        {
            int calls = 0;
            _registry.Register(new("test:prepare", "test:use", _ => { calls++; return true; }));
            AttributeInteractionService service = new(_registry, _evaluator, EnumAppSide.Server);
            Assert.Multiple(() =>
            {
                Assert.That(service.Check("test:prepare", _context), Is.EqualTo(AttributeInteractionResult.Ready));
                Assert.That(calls, Is.Zero);
                Assert.That(service.TryExecute("test:prepare", _context), Is.EqualTo(AttributeInteractionResult.Executed));
            });
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void ClientCannotExecute()
        {
            _registry.Register(new("test:prepare", "test:use", _ => throw new InvalidOperationException(),
                isApplicable: _ => throw new InvalidOperationException()));
            AttributeInteractionService service = new(_registry, _evaluator, EnumAppSide.Client);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecute("test:prepare", _context), Is.EqualTo(AttributeInteractionResult.NotAuthoritative));
                Assert.That(service.TryExecuteFirst("test:use", _context), Is.EqualTo(AttributeInteractionResult.NotAuthoritative));
            });
        }

        [Test]
        public void RequirementsAreRechecked()
        {
            bool allowed = true;
            _evaluator.RegisterPredicate("test:allowed", (_, _) => allowed);
            _registry.Register(new("test:prepare", "test:use", _ => throw new InvalidOperationException(), new AttributeRequirementGroup { AllOf = [new AttributeRequirement { Predicate = "test:allowed" }] }));
            AttributeInteractionService service = new(_registry, _evaluator, EnumAppSide.Server);
            Assert.That(service.Check("test:prepare", _context), Is.EqualTo(AttributeInteractionResult.Ready));
            allowed = false;
            Assert.That(service.TryExecute("test:prepare", _context), Is.EqualTo(AttributeInteractionResult.RequirementsNotMet));
        }

        [Test]
        public void PriorityAndCodeDetermineOrder()
        {
            List<string> calls = [];
            _registry.Register(new("test:z", "test:use", _ => { calls.Add("z"); return true; }, priority: 1));
            _registry.Register(new("test:a", "test:use", _ => { calls.Add("a"); return false; }, priority: 1));
            _registry.Register(new("test:high", "test:use", _ => throw new InvalidOperationException(), isApplicable: _ => false, priority: 2));
            _registry.Register(new("test:low", "test:use", _ => throw new InvalidOperationException()));
            AttributeInteractionService service = new(_registry, _evaluator, EnumAppSide.Server);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", _context), Is.EqualTo(AttributeInteractionResult.Executed));
                Assert.That(calls, Is.EqualTo(_expected));
            });
        }

        [Test]
        public void ExceptionsDoNotTriggerFallback()
        {
            int calls = 0;
            _registry.Register(new("test:a", "test:use", _ => throw new InvalidOperationException()));
            _registry.Register(new("test:b", "test:use", _ => { calls++; return true; }));
            AttributeInteractionService service = new(_registry, _evaluator, EnumAppSide.Server);
            Assert.Throws<InvalidOperationException>(() => service.TryExecuteFirst("test:use", _context));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void RegistryRejectsDuplicatesAndLateRegistration()
        {
            AttributeInteractionDefinition definition = new("test:a", "test:use", _ => true);
            _registry.Register(definition);
            Assert.Throws<InvalidOperationException>(() => _registry.Register(definition));
            _registry.Lock();
            Assert.Throws<Exceptions.RegistryLockedException>(() => _registry.Register(new("test:b", "test:use", _ => true)));
        }

        [Test]
        public void UnknownAndDeclinedActionsAreDistinguished()
        {
            _registry.Register(new("test:a", "test:use", _ => false));
            AttributeInteractionService service = new(_registry, _evaluator, EnumAppSide.Server);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecute("test:missing", _context), Is.EqualTo(AttributeInteractionResult.NotFound));
                Assert.That(service.TryExecuteFirst("test:missing", _context), Is.EqualTo(AttributeInteractionResult.NotFound));
                Assert.That(service.TryExecuteFirst("test:use", _context), Is.EqualTo(AttributeInteractionResult.Declined));
            });
        }
    }
}

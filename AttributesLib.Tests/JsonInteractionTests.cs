using AttributesLib.Interactions;
using AttributesLib.Registry;
using AttributesLib.Requirements;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class JsonInteractionTests
    {
        private AttributeInteractionRegistry _registry = null!;
        private AttributeInteractionActionRegistry _actions = null!;
        private AttributeRequirementEvaluator _requirements = null!;
        private JsonAttributeInteractionLoader _loader = null!;
        private List<string> _warnings = null!;
        private int _executed;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _actions = new();
            ModRequirementEvaluator mods = new(code => code == "installed");
            _requirements = new(new AttributeRegistry(), mods);
            _loader = new(_registry, _actions, mods);
            _warnings = [];
            _executed = 0;
            _actions.Register("test:increment", parameters =>
            {
                if (parameters["amount"]?.Type != JTokenType.Integer)
                {
                    throw new ArgumentException("amount must be an integer");
                }

                int amount = parameters.Value<int>("amount");
                return new AttributeInteractionAction(_ =>
                {
                    _executed += amount;
                    return true;
                });
            });
        }

        [Test]
        public void NestedModRequirementStillControlsExecution()
        {
            Assert.That(Load("""
                [{"code":"prepare","trigger":"use","action":"increment","parameters":{"amount":1},
                  "requirements":{"requiresMods":"absent"}}]
                """), Is.EqualTo(1));
            AttributeInteractionService service = new(_registry, _requirements, EnumAppSide.Server);

            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", new AttributeInteractionContext(new AttributeRequirementContext())),
                            Is.EqualTo(AttributeInteractionResult.RequirementsNotMet));
                Assert.That(_executed, Is.Zero);
                Assert.That(_warnings, Is.Empty);
            });
        }

        [Test]
        public void ParametersAndRequirementsBindToRegisteredAction()
        {
            bool allowed = false;
            _requirements.RegisterPredicate("test:allowed", (_, value) => allowed && value?.Value<string>() == "chef");
            Assert.That(Load("""
            [{"code":"prepare","trigger":"use","action":"increment","parameters":{"amount":3},
              "priority":10,"requirements":{"allOf":[{"predicate":"test:allowed","value":"chef"}]}}]
            """), Is.EqualTo(1));
            AttributeInteractionService service = new(_registry, _requirements, EnumAppSide.Server);
            AttributeInteractionContext context = new(new AttributeRequirementContext());
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", context), Is.EqualTo(AttributeInteractionResult.RequirementsNotMet));
                Assert.That(_executed, Is.Zero);
            });
            allowed = true;
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", context), Is.EqualTo(AttributeInteractionResult.Executed));
                Assert.That(_executed, Is.EqualTo(3));
                Assert.That(_warnings, Is.Empty);
            });
        }

        [Test]
        public void ModRequirementSkipsUnavailableActionBeforeBinding()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Load("""
            [{"code":"hidden","trigger":"use","action":"missing","requiresMods":{"allOf":["absent"]}},
             {"code":"visible","trigger":"use","action":"increment","parameters":{"amount":1},
              "requiresMods":{"noneOf":["absent"]}}]
            """), Is.EqualTo(1));
                Assert.That(_registry.TryGet("test:hidden", out _), Is.False);
                Assert.That(_warnings, Is.Empty);
            });
        }

        [Test]
        public void MalformedEntriesDoNotDisableValidSiblings()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Load("""
            [
              {"code":"bad","trigger":"use","action":"unknown"},
              {"code":"bad","trigger":"use","action":"increment","parameters":{"amount":"two"}},
              {"code":"bad","trigger":"use","action":"increment","parameters":{"amount":1},"requirements":{"allOf":null}},
              {"code":"bad","trigger":"use","action":"increment","parameters":{"amount":1},"requirements":{"allOf":[{"predicte":"x"}]}},
              {"code":"bad","trigger":"use","action":"increment","parameters":{"amount":1},"requirements":{"requiresMods":{"allOf":null}}},
              {"code":"other:bad","trigger":"use","action":"increment","parameters":{"amount":1}},
              {"code":"good","trigger":"use","action":"increment","parameters":{"amount":1}}
            ]
            """), Is.EqualTo(1));
                Assert.That(_warnings, Has.Count.EqualTo(6));
            });
        }

        [Test]
        public void DuplicateAndLateActionRegistrationRejected()
        {
            Assert.Throws<ArgumentException>(() => _actions.Register("test:increment", _ => new(_ => true)));
            _actions.Lock();
            Assert.Throws<Exceptions.RegistryLockedException>(() =>
                _actions.Register("test:late", _ => new(_ => true)));
        }

        [Test]
        public void ClientCannotExecuteLoadedInteraction()
        {
            Assert.That(Load("""[{"code":"prepare","trigger":"use","action":"increment","parameters":{"amount":1}}]"""), Is.EqualTo(1));
            AttributeInteractionService service = new(_registry, _requirements, EnumAppSide.Client);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", new(new AttributeRequirementContext())), Is.EqualTo(AttributeInteractionResult.NotAuthoritative));
                Assert.That(_executed, Is.Zero);
            });
        }

        private int Load(string json) => _loader.Load(json, "test", _warnings.Add);
    }

}

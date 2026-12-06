using AttributesLib.Interactions;
using AttributesLib.Registry;
using AttributesLib.Requirements;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class JsonInteractionTests
    {
        private AttributeInteractionRegistry registry = null!;
        private AttributeInteractionActionRegistry actions = null!;
        private AttributeRequirementEvaluator requirements = null!;
        private JsonAttributeInteractionLoader loader = null!;
        private List<string> warnings = null!;
        private int executed;

        [SetUp]
        public void Setup()
        {
            registry = new();
            actions = new();
            ModRequirementEvaluator mods = new(code => code == "installed");
            requirements = new(new AttributeRegistry(), mods);
            loader = new(registry, actions, mods);
            warnings = [];
            executed = 0;
            actions.Register("test:increment", parameters =>
            {
                if (parameters["amount"]?.Type != Newtonsoft.Json.Linq.JTokenType.Integer)
                {
                    throw new ArgumentException("amount must be an integer");
                }

                int amount = parameters.Value<int>("amount");
                return new AttributeInteractionAction(_ =>
                {
                    executed += amount;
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
            AttributeInteractionService service = new(registry, requirements, EnumAppSide.Server);

            Assert.That(service.TryExecuteFirst("test:use", new AttributeInteractionContext(new AttributeRequirementContext())),
                Is.EqualTo(AttributeInteractionResult.RequirementsNotMet));
            Assert.That(executed, Is.Zero);
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void ParametersAndRequirementsBindToRegisteredAction()
        {
            bool allowed = false;
            requirements.RegisterPredicate("test:allowed", (_, value) => allowed && value?.Value<string>() == "chef");
            Assert.That(Load("""
            [{"code":"prepare","trigger":"use","action":"increment","parameters":{"amount":3},
              "priority":10,"requirements":{"allOf":[{"predicate":"test:allowed","value":"chef"}]}}]
            """), Is.EqualTo(1));
            AttributeInteractionService service = new(registry, requirements, EnumAppSide.Server);
            AttributeInteractionContext context = new(new AttributeRequirementContext());
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", context), Is.EqualTo(AttributeInteractionResult.RequirementsNotMet));
                Assert.That(executed, Is.Zero);
            });
            allowed = true;
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", context), Is.EqualTo(AttributeInteractionResult.Executed));
                Assert.That(executed, Is.EqualTo(3));
                Assert.That(warnings, Is.Empty);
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
                Assert.That(registry.TryGet("test:hidden", out _), Is.False);
                Assert.That(warnings, Is.Empty);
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
                Assert.That(warnings, Has.Count.EqualTo(6));
            });
        }

        [Test]
        public void DuplicateAndLateActionRegistrationRejected()
        {
            Assert.Throws<ArgumentException>(() => actions.Register("test:increment", _ => new(_ => true)));
            actions.Lock();
            Assert.Throws<Exceptions.RegistryLockedException>(() =>
                actions.Register("test:late", _ => new(_ => true)));
        }

        [Test]
        public void ClientCannotExecuteLoadedInteraction()
        {
            Assert.That(Load("""[{"code":"prepare","trigger":"use","action":"increment","parameters":{"amount":1}}]"""), Is.EqualTo(1));
            AttributeInteractionService service = new(registry, requirements, EnumAppSide.Client);
            Assert.Multiple(() =>
            {
                Assert.That(service.TryExecuteFirst("test:use", new(new AttributeRequirementContext())), Is.EqualTo(AttributeInteractionResult.NotAuthoritative));
                Assert.That(executed, Is.Zero);
            });
        }

        private int Load(string json) => loader.Load(json, "test", warnings.Add);
    }

}

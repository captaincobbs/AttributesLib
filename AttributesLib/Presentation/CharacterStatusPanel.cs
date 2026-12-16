using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using AttributesLib.API;
using AttributesLib.PlayerStats;
using AttributesLib.PlayerStats.Effects;
using AttributesLib.Storage;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.Presentation
{
    /// <summary>Adds a searchable, scrollable modifier list to the character dialog.</summary>
    public sealed class CharacterStatusPanel : ModSystem
    {
        private const string SETTING_KEY = "attributeslibShowStatusPanel";
        // Leave room for the final rich-text baseline and font descenders so the last row is fully visible.
        private const double VIEWPORT_HEIGHT = 316;
        private const double ROW_HEIGHT = 18;
        private const int VISIBLE_ROWS = 17;
        private const double SEARCH_Y = 20;
        private const double SEARCH_WIDTH = 389;
        private const double VIEWPORT_Y = 59;
        private const double VIEWPORT_WIDTH = 360;
        private const string SEARCH_KEY = "attributeslib-status-search";
        private const string ROWS_KEY = "attributeslib-status-rows";
        private const string SCROLLBAR_KEY = "attributeslib-status-scrollbar";

        private ICoreClientAPI? _api;
        private GuiDialogCharacterBase? _dialog;
        private GuiElementRichtext? _rowsText;
        private ElementBounds? _rowsBounds;
        private GuiElementScrollbar? _scrollbar;
        private string _search = string.Empty;
        private float _scroll;
        private bool _settingSearchText;
        private bool _isComposing;
        private bool _isUpdatingRows;
        private bool _registered;
        private long _refreshCallback;
        private double _lastWetnessUpdate;
        private float _lastWetness;
        private double _wetnessDecayPerSecond;
        private GuiTab? _statusTab;

        public override double ExecuteOrder() => 0.55;

        public override void StartClientSide(ICoreClientAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            api.ChatCommands.Create("statuspanel")
                .WithDescription(Lang.Get("attributeslib:status-panel-command"))
                .WithArgs(api.ChatCommands.Parsers.WordRange("state", ["on", "off"]))
                .HandleWith(args =>
                {
                    bool enabled = (string)args[0] == "on";
                    api.Settings.Bool[SETTING_KEY] = enabled;
                    return TextCommandResult.Success(Lang.Get(enabled
                        ? "attributeslib:status-panel-enabled" : "attributeslib:status-panel-disabled"));
                });
            if (!api.Settings.Bool.Get(SETTING_KEY, true))
            {
                return;
            }

            _api = api;
            ScheduleRefresh();
            api.Event.BlockTexturesLoaded += RegisterStatusTab;
        }

        private void RegisterStatusTab()
        {
            if (_api is null || _registered)
            {
                return;
            }

            _api.Event.BlockTexturesLoaded -= RegisterStatusTab;
            _dialog = _api.Gui.LoadedGuis.Find(dialog => dialog is GuiDialogCharacterBase) as GuiDialogCharacterBase;
            if (_dialog is null)
            {
                _api.Logger.Warning("AttributesLib could not find the character dialog to add its status panel.");
                return;
            }

            int tabId = _dialog.Tabs
                .Select(tab => tab.DataInt)
                .DefaultIfEmpty(-1)
                .Max() + 1;
            _statusTab = new GuiTab
            {
                Name = Lang.Get("attributeslib:status-panel-title"),
                DataInt = tabId
            };
            _dialog.Tabs.Add(_statusTab);
            _dialog.RenderTabHandlers.Add(ComposePanel);
            _registered = true;
        }

        private void ComposePanel(GuiComposer composer)
        {
            if (_api is null || _isComposing)
            {
                return;
            }

            _isComposing = true;
            try
            {
                // The character dialog has a ~34px title bar. Keep the search field below it and inside the ~426px-wide tab content area.
                ElementBounds searchBounds = ElementBounds.Fixed(-8, SEARCH_Y, SEARCH_WIDTH, 26);
                ElementBounds viewportBounds = ElementBounds.Fixed(0, VIEWPORT_Y, VIEWPORT_WIDTH, VIEWPORT_HEIGHT);
                ElementBounds scrollbarBounds = ElementBounds.Fixed(VIEWPORT_WIDTH + 4, VIEWPORT_Y - 4, 14, VIEWPORT_HEIGHT - 32);
                List<StatusPanelRow> rows = BuildRows();
                double contentHeight = rows.Count * ROW_HEIGHT;
                double scrollOffset = _scroll * Math.Max(0, contentHeight - VIEWPORT_HEIGHT);
                int firstRow = FirstVisibleRow(rows.Count, _scroll);
                _rowsBounds = ElementBounds.Fixed(0, 0, VIEWPORT_WIDTH, VIEWPORT_HEIGHT);

                composer
                    .AddTextInput(searchBounds, OnSearchChanged, CairoFont.WhiteDetailText(), SEARCH_KEY)
                    .BeginClip(viewportBounds);

                composer.AddRichtext(FormatRows(rows, firstRow), CairoFont.WhiteDetailText(), _rowsBounds, ROWS_KEY);

                HoverAwareScrollbar scrollbarElement = new(_api, OnScrollChanged, scrollbarBounds, _rowsBounds);
                _scrollbar = scrollbarElement;
                composer.EndClip().AddInteractiveElement(scrollbarElement, SCROLLBAR_KEY);
                _rowsText = composer.GetRichtext(ROWS_KEY);
                if (_scrollbar is not null)
                {
                    _scrollbar.SetHeights((float)VIEWPORT_HEIGHT, (float)contentHeight);
                    _scrollbar.CurrentYPosition = (float)scrollOffset;
                }

                if (_search.Length > 0 && composer.GetTextInput(SEARCH_KEY) is { } input)
                {
                    _settingSearchText = true;
                    input.SetValue(_search);
                    _settingSearchText = false;
                }
            }
            finally
            {
                _isComposing = false;
            }
        }

        private List<StatusPanelRow> BuildRows()
        {
            List<StatusPanelRow> rows = [];
            IClientPlayer? player = _api?.World.Player;
            if (player?.Entity is not { Stats: not null } entity)
            {
                return rows;
            }

            AddActiveEffectRows(rows, entity);
            AddTemporalStabilityRows(rows, entity);

            CharacterAttributeStore store = new(entity);
            IEnumerable<(string Code, string Name)> attributes = store.GetAttributeCodes()
                .Append(PlayerStatCodes.HUNGER_RATE).Distinct(StringComparer.Ordinal)
                .Select(code => (Code: code, Display: FindDisplayDefinition(code)))
                .Where(entry => entry.Display?.ShowInStatusPanel != false)
                .Select(entry => (entry.Code, Name: AttributeName(entry.Code, entry.Display)))
                .OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(entry => entry.Code, StringComparer.Ordinal);

            foreach ((string code, string name) in attributes)
            {
                IReadOnlyList<CharacterAttributeModifier> raw = store.GetModifiers(code);
                IReadOnlyList<CharacterAttributeModifier> modifiers = [.. StatusModifiers(entity, code, raw)
                    .Where(modifier => !string.Equals(modifier.Source, "base", StringComparison.OrdinalIgnoreCase))
                    .Where(modifier => modifier.Value != 0f)];
                if (modifiers.Count == 0)
                {
                    continue;
                }

                CharacterAttributeModifier[] matching = [.. modifiers
                    .Where(modifier => MatchesSearch(name, code, SourceName(modifier.Source, entity)))
                    .OrderByDescending(modifier => modifier.Value)
                    .ThenBy(modifier => modifier.Source, StringComparer.Ordinal)];
                if (matching.Length == 0)
                {
                    continue;
                }

                if (rows.Count > 0 && !rows[^1].IsSpacer)
                {
                    rows.Add(new StatusPanelRow(string.Empty, false, true));
                }

                decimal total = code == PlayerStatCodes.HUNGER_RATE
                    ? (decimal)(raw.FirstOrDefault(m => m.Source == "base")?.Value ?? 1f) + modifiers.Sum(m => (decimal)m.Value)
                    : (decimal)store.GetEffective(code);
                string formattedTotal = _api?.ModLoader.GetModSystem<AttributesLibModSystem>()?.Attributes?.Displays.FormatValue(code, total, applyValueOffset: true) ?? total.ToString("0.##", CultureInfo.CurrentCulture);
                rows.Add(new StatusPanelRow($"({formattedTotal}) {name}:", true, Attribute: code));
                rows.AddRange(matching.Select(modifier => new StatusPanelRow(
                    $"{FormatModifier(code, modifier.Value)} {Lang.Get("attributeslib:display-from")} {ModifierSourceName(code, modifier.Source, entity)}{FormatRemaining(modifier.RemainingSeconds)}",
                    false, Attribute: code)));
            }

            return rows;
        }

        private const string EquipmentSource = "attributeslib-equipment-";

        private static IEnumerable<CharacterAttributeModifier> StatusModifiers(EntityPlayer entity, string code,
            IReadOnlyList<CharacterAttributeModifier> raw)
        {
            // Hotbar changes can reach the client before the server's modifier snapshot.
            bool hunger = code == PlayerStatCodes.HUNGER_RATE;
            ItemSlot? left = hunger ? entity.LeftHandItemSlot : null;
            if (left?.Itemstack is { } held)
            {
                JsonObject? custom = held.ItemAttributes?["statModifier"];
                float penalty = custom?.Exists == true ? custom[code].AsFloat(0)
                    : left.Inventory?.GetType().GetProperty("OffHandHungerPenalty")?.GetValue(left.Inventory) is float configured
                        ? configured : raw.FirstOrDefault(m => m.Source == "offhanditem")?.Value ?? 0;
                if (penalty != 0)
                {
                    yield return new(code, "offhanditem", penalty, false);
                }
            }
            foreach (CharacterAttributeModifier modifier in raw)
            {
                if (left != null && modifier.Source == "offhanditem")
                {
                    continue;
                }
                // Butchering's internal carrying calculation is not a character trait.
                if (code == "animalCarryingEfficiencyMul" && modifier.Source.StartsWith("animalcarryingefficency", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (entity.WatchedAttributes.GetTreeAttribute(EquipmentSource + modifier.Source)?.GetTreeAttribute(code)
                    is TreeAttribute items)
                {
                    ITreeAttribute[] parts = items.Select(pair => pair.Value).OfType<ITreeAttribute>().ToArray();
                    float sum = parts.Sum(part => part.GetFloat("value"));
                    if (Math.Abs(sum) > 0.000001f)
                    {
                        // Scale the breakdown to the applied value if the provider caps a stat.
                        foreach (ITreeAttribute part in parts)
                        {
                            yield return modifier with
                            {
                                Source = EquipmentSource + part.GetString("name"),
                                Value = part.GetFloat("value") * (modifier.Value / sum)
                            };
                        }
                        continue;
                    }
                }
                yield return modifier;
            }
        }

        private void AddActiveEffectRows(List<StatusPanelRow> rows, EntityPlayer entity)
        {
            List<string> effects = [];
            float intoxication = entity.WatchedAttributes.GetFloat("intoxication");
            if (intoxication > 0.001f)
            {
                // Vanilla detoxes intoxication at 0.005 per real second, scaled by game speed.
                double detoxRate = 0.005d * entity.World.Calendar.SpeedOfTime * entity.World.Calendar.CalendarSpeedMul / 30d;
                string remaining = detoxRate > 0d ? FormatWetnessDuration(intoxication / detoxRate) : Lang.Get("attributeslib:status-effect-duration-paused");
                effects.Add(Lang.Get("attributeslib:status-effect-intoxication", remaining));
            }

            float psychedelic = entity.WatchedAttributes.GetFloat("psychedelic");
            if (psychedelic > 0.001f)
            {
                double detoxRate = 0.005d * entity.World.Calendar.SpeedOfTime * entity.World.Calendar.CalendarSpeedMul / 30d;
                string remaining = detoxRate > 0d ? FormatWetnessDuration(psychedelic / detoxRate) : Lang.Get("attributeslib:status-effect-duration-paused");
                effects.Add(Lang.Get("attributeslib:status-effect-hallucination", remaining));
            }

            if (entity.GetBehavior<EntityBehaviorHealth>() is { MaxHealth: > 0f } criticalHealth && criticalHealth.Health / criticalHealth.MaxHealth <= 0.30f)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-critical-health"));
            }

            double revivedSeconds = CharacterConditions.JustRevivedRemainingSeconds(entity);
            if (revivedSeconds > 0d)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-just-revived", FormatWetnessDuration(revivedSeconds)));
            }

            if (entity.WatchedAttributes.GetFloat("wetness") is > 0.01f)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-wet", EstimateWetnessRemaining(entity)));
            }

            AddDamageEffectRows(effects, entity);

            AddNutritionRows(effects, entity);

            if (entity.GetBehavior<EntityBehaviorHunger>() is { } statusHunger && statusHunger.Saturation <= 0f)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-starving"));
            }

            if (entity.WatchedAttributes.GetBool("cobbsclassesSated"))
            {
                effects.Add(Lang.Get("cobbsclasses:status-effect-sated"));
            }

            if (entity.WatchedAttributes.GetBool("cobbsclassesStuffed"))
            {
                effects.Remove(Lang.Get("cobbsclasses:status-effect-sated"));
                effects.Add(Lang.Get("cobbsclasses:status-effect-stuffed"));
            }

            float bodyTemp = entity.WatchedAttributes.GetTreeAttribute("bodyTemp")?.GetFloat("bodytemp", 37f) ?? 37f;
            if (bodyTemp is > 0 and < 33.4f)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-cold"));
            }

            IAttributesAPI? attributes = _api?.ModLoader.GetModSystem<AttributesLibModSystem>()?.Attributes;
            if (attributes is not null)
            {
                foreach (ActiveCharacterEffect effect in attributes.CharacterEffects.GetActive(entity)
                    .Where(effect => effect.RemainingSeconds is not null && !IsTemporalStabilityAttribute(effect.Attribute) && !IsArmorAffectedness(effect.Attribute)))
                {
                    string attributeName = AttributeName(effect.Attribute, FindDisplayDefinition(effect.Attribute));
                    effects.Add(Lang.Get("attributeslib:status-effect-timed-modifier", attributeName,
                        SourceName(effect.Source, entity), FormatRemaining(effect.RemainingSeconds)));
                }
            }

            AddHealthRegenRow(effects, entity);
            AddConditionalModifierRows(effects, entity);
            AddColdHungerModifierRow(effects, entity);
            if (effects.Count == 0)
            {
                return;
            }

            rows.Add(new StatusPanelRow(Lang.Get("attributeslib:status-panel-active-effects"), true));
            rows.AddRange(effects.Select(effect => new StatusPanelRow(effect, false)));
            rows.Add(new StatusPanelRow(string.Empty, false, true));
        }

        private static void AddNutritionRows(List<string> effects, EntityPlayer entity)
        {
            if (entity.GetBehavior<EntityBehaviorHunger>() is not { } hunger)
            {
                return;
            }

            float totalNutrition = hunger.FruitLevel + hunger.VegetableLevel + hunger.ProteinLevel + hunger.GrainLevel + hunger.DairyLevel;
            float healthBonus = totalNutrition / 600f;
            if (healthBonus > 0.001f)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-nutrition-total", healthBonus.ToString("+0.##;-0.##", CultureInfo.CurrentCulture)));
            }
        }

        private static void AddTemporalStabilityRows(List<StatusPanelRow> rows, EntityPlayer entity)
        {
            if (entity.GetBehavior<EntityBehaviorTemporalStabilityAffected>() is null)
            {
                return;
            }

            List<string> effects = [];
            double level = entity.GetBehavior<EntityBehaviorTemporalStabilityAffected>()!.OwnStability;
            if (level < 0.07d)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-stability-too-late"));
            }
            else if (level < 0.10d)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-stability-glitched"));
            }
            else if (level < 0.12d)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-stability-critical"));
            }
            else if (level < 0.25d)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-stability-dangerous"));
            }
            else if (level < 0.60d)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-stability-low"));
            }
            else
            {
                effects.Add(Lang.Get("attributeslib:status-effect-stability-high"));
            }

            CharacterAttributeStore store = new(entity);
            if (store.GetModifiers(PlayerStatCodes.ENVIRONMENT_STABILITY_RESISTANCE)
                .Any(modifier => modifier.Source.Contains("conditional/is-underground", StringComparison.Ordinal) && modifier.Value >= 1f))
            {
                effects.Add(Lang.Get("attributeslib:status-effect-no-stability-loss-underground"));
            }

            if (TemporalStabilityPatch.TryGetCurrentRates(entity, out double nativeRate, out double traitRate))
            {
                if (Math.Abs(nativeRate) >= 0.00005d)
                {
                    effects.Add(Lang.Get("attributeslib:status-effect-stability-source", SignedPercentRate(nativeRate), StabilitySource(entity, nativeRate)));
                }

                if (Math.Abs(traitRate) >= 0.00005d)
                {
                    CharacterAttributeModifier? surfaceModifier = store.GetModifiers(PlayerStatCodes.ENVIRONMENT_STABILITY_CHANGE)
                        .FirstOrDefault(modifier => modifier.Source.Contains("conditional/is-surface", StringComparison.Ordinal));
                    string source = surfaceModifier is null
                        ? SourceName("Trait", entity)
                        : $"{SourceName("Trait", entity)} ({ConditionalName(surfaceModifier.Source, entity)})";
                    effects.Add(Lang.Get("attributeslib:status-effect-stability-source", SignedPercentRate(traitRate), source));
                }
            }

            if (effects.Count == 0)
            {
                return;
            }

            rows.Add(new StatusPanelRow(Lang.Get("attributeslib:status-panel-temporal-stability"), true));
            rows.AddRange(effects.Select(effect => new StatusPanelRow(effect, false)));
            rows.Add(new StatusPanelRow(string.Empty, false, true));
        }

        private static string StabilitySource(EntityPlayer entity, double nativeRate)
        {
            if (nativeRate > 0d)
            {
                return Lang.Get("attributeslib:stability-source-stable-region");
            }
            if (IsNearRift(entity))
            {
                return Lang.Get("attributeslib:stability-source-rift");
            }
            if (entity.Api.ModLoader.GetModSystem<SystemTemporalStability>()?.StormData?.nowStormActive == true)
            {
                return Lang.Get("attributeslib:status-effect-temporal-storm");
            }
            BlockPos position = entity.Pos.AsBlockPos;
            if (entity.World.BlockAccessor.GetRainMapHeightAt(position) > position.Y)
            {
                return Lang.Get("attributeslib:stability-source-underground");
            }
            return Lang.Get("attributeslib:stability-source-environment");
        }

        private static string SignedPercentRate(double rate)
            => (rate > 0d ? "+" : "") + (rate * 100d).ToString("0.##", CultureInfo.CurrentCulture) + "%/s";

        private static bool IsTemporalStabilityAttribute(string code)
            => code.Contains("stability", StringComparison.OrdinalIgnoreCase) || code.Contains("temporal", StringComparison.OrdinalIgnoreCase);

        private static void AddHealthRegenRow(List<string> effects, EntityPlayer entity)
        {
            if (entity.GetBehavior<EntityBehaviorHealth>() is not { } health)
            {
                return;
            }

            if (health.Health < health.MaxHealth)
            {
                float healthRegenSpeed = float.TryParse(entity.World.Config.GetString("playerHealthRegenSpeed", "1"), NumberStyles.Float, CultureInfo.InvariantCulture, out float configuredSpeed)
                    ? configuredSpeed
                    : 1f;
                float vanillaPerGameSecond = 0.01f * healthRegenSpeed;
                float flatPerGameSecond = (PlayerStatHooks.ReadStat(entity.Stats, PlayerStatCodes.HEALTH_REGEN_FLAT) - 1f) / 3600f;
                float satiety = entity.GetBehavior<EntityBehaviorHunger>() is { } hunger && hunger.MaxSaturation > 0f
                    ? Math.Clamp(hunger.Saturation / hunger.MaxSaturation, 0f, 1f)
                    : 1f;
                float saturationFactor = Math.Clamp(satiety / 0.75f, 0f, 1f);
                float gameSpeed = entity.World.Calendar.SpeedOfTime * entity.World.Calendar.CalendarSpeedMul / 30f;
                float perSecond = Math.Max(0f, (vanillaPerGameSecond * PlayerStatMath.GetMultiplier(entity.Stats, PlayerStatCodes.HEALTH_REGEN_RATE) + flatPerGameSecond) * saturationFactor * gameSpeed);
                effects.Add(Lang.Get("attributeslib:status-effect-health-regen", SignedRate(perSecond), satiety.ToString("P0", CultureInfo.CurrentCulture)));
            }

            double timedHealingDuration = Math.Max(entity.WatchedAttributes.GetDouble("attributeslibBandageSeconds"), health.ActiveDoTEffects
                .Where(effect => effect.DamageType == EnumDamageType.Heal && effect.TicksLeft > 0 && effect.TickDuration.TotalSeconds > 0d)
                .Select(effect => effect.TicksLeft * effect.TickDuration.TotalSeconds)
                .DefaultIfEmpty(0d)
                .Max());
            if (timedHealingDuration > 0d)
            {
                float remainingHeal = Math.Max(entity.WatchedAttributes.GetFloat("attributeslibBandageHealth"), health.ActiveDoTEffects
                    .Where(effect => effect.DamageType == EnumDamageType.Heal && effect.TicksLeft > 0)
                    .Sum(effect => Math.Max(0f, effect.Damage) * effect.TicksLeft));
                effects.Add(Lang.Get("attributeslib:status-effect-bandage-regen", remainingHeal.ToString("0.##", CultureInfo.CurrentCulture)));
            }
            else if (health.HealthChangeRate > 0f && health.FutureHealth is float futureHealth && futureHealth > health.Health)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-bandage-regen-active"));
            }
        }

        private static string SignedRate(double value) => (value > 0d ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.CurrentCulture) + "/s";

        private static bool IsArmorAffectedness(string code)
            => code.StartsWith("armor", StringComparison.OrdinalIgnoreCase) && code.EndsWith("Affectedness", StringComparison.OrdinalIgnoreCase);

        private static void AddDamageEffectRows(List<string> effects, EntityPlayer entity)
        {
            if (entity.GetBehavior<EntityBehaviorHealth>() is not { } health)
            {
                return;
            }

            float cachedPoisonDamage = entity.WatchedAttributes.GetFloat("attributeslibPoisonDamage");
            if (cachedPoisonDamage > 0f)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-poison", cachedPoisonDamage.ToString("0.##", CultureInfo.CurrentCulture)));
            }

            bool hasPoison = cachedPoisonDamage > 0f;
            foreach (DamageOverTimeEffect? effect in health.ActiveDoTEffects.Where(effect => effect.TicksLeft > 0))
            {
                if (effect.DamageType == EnumDamageType.Poison && !hasPoison)
                {
                    effects.Add(Lang.Get("attributeslib:status-effect-poison", (effect.Damage * effect.TicksLeft).ToString("0.##", CultureInfo.CurrentCulture)));
                }
            }

            if (entity.IsOnFire)
            {
                long remainingMilliseconds = entity.OnFireBeginTotalMs - entity.World.ElapsedMilliseconds;
                if (remainingMilliseconds > 0)
                {
                    effects.Add(Lang.Get("attributeslib:status-effect-burning", FormatWetnessDuration(remainingMilliseconds / 1000d)));
                }
                else
                {
                    effects.Add(Lang.Get("attributeslib:status-effect-burning-active"));
                }
            }
        }

        private void AddConditionalModifierRows(List<string> effects, EntityPlayer entity)
        {
            CharacterAttributeStore store = new(entity);
            foreach (string code in store.GetAttributeCodes())
            {
                if (IsTemporalStabilityAttribute(code))
                {
                    continue;
                }

                string displayCode = ConditionalBaseAttribute(code);
                string name = AttributeName(displayCode, FindDisplayDefinition(displayCode));
                foreach (CharacterAttributeModifier modifier in store.GetModifiers(code)
                    .Where(modifier => modifier.Source.StartsWith("cobbsclasses:conditional/", StringComparison.Ordinal) && modifier.Value != 0f))
                {
                    string condition = ConditionalName(modifier.Source, entity);
                    effects.Add(Lang.Get("attributeslib:status-effect-condition", name, condition));
                }
            }
        }

        private void AddColdHungerModifierRow(List<string> effects, EntityPlayer entity)
        {
            CharacterAttributeModifier? coldPenalty = new CharacterAttributeStore(entity).GetModifiers(PlayerStatCodes.HUNGER_RATE)
                .FirstOrDefault(modifier => string.Equals(modifier.Source, "resistcold", StringComparison.OrdinalIgnoreCase) && modifier.Value != 0f);
            if (coldPenalty is not null)
            {
                effects.Add(Lang.Get("attributeslib:status-effect-condition",
                    AttributeName(PlayerStatCodes.HUNGER_RATE, FindDisplayDefinition(PlayerStatCodes.HUNGER_RATE)),
                    Lang.Get("attributeslib:status-effect-cold-outdoors")));
            }
            else if (entity.GetBehavior<EntityBehaviorHunger>() is not null)
            {
                BlockPos position = entity.Pos.AsBlockPos;
                float ambient = entity.World.BlockAccessor.GetClimateAt(position, EnumGetClimateMode.ForSuppliedDate_TemperatureOnly, entity.World.Calendar.TotalDays).Temperature;
                Room? room = entity.Api.ModLoader.GetModSystem<RoomRegistry>()?.GetRoomForPosition(position);
                if (entity.World.Config.GetBool("harshWinters", true) && ambient < 2f && room is { ExitCount: not 0 })
                {
                    effects.Add(Lang.Get("attributeslib:status-effect-condition",
                        AttributeName(PlayerStatCodes.HUNGER_RATE, FindDisplayDefinition(PlayerStatCodes.HUNGER_RATE)),
                        Lang.Get("attributeslib:status-effect-cold-outdoors")));
                }
            }
        }

        private static bool IsNearRift(EntityPlayer entity)
        {
            ModSystemRifts? rifts = entity.Api.ModLoader.GetModSystem<ModSystemRifts>();
            if (rifts?.nearestRifts is not { Length: > 0 } nearby)
            {
                return false;
            }

            return nearby.Any(rift => rift.Size > 0f
            && Math.Max(0d, Math.Sqrt(rift.Position.SquareDistanceTo(entity.Pos.XYZ)) - 2d - rift.Size / 2d) < 3d);
        }

        private string EstimateWetnessRemaining(EntityPlayer entity)
        {
            BlockPos position = entity.Pos.AsBlockPos;
            Room? room = entity.Api.ModLoader.GetModSystem<RoomRegistry>()?.GetRoomForPosition(position);
            bool sheltered = room is not null && (room.ExitCount == 0 || room.SkylightCount < room.NonSkylightCount);
            bool rainExposed = !sheltered && entity.World.BlockAccessor.GetRainMapHeightAt(position) <= position.Y;
            PrecipitationState? precipitation = entity.Api.ModLoader.GetModSystem<WeatherSystemBase>()?.GetPrecipitationState(entity.Pos.XYZ);
            if (rainExposed && precipitation is { Level: > 0f })
            {
                return Lang.Get("attributeslib:status-effect-wet-raining");
            }

            if (entity.Swimming)
            {
                return Lang.Get("attributeslib:status-effect-wet-water");
            }

            float currentWetness = Math.Clamp(entity.WatchedAttributes.GetFloat("wetness"), 0f, 1f);
            double nowSeconds = entity.World.ElapsedMilliseconds / 1000d;
            if (nowSeconds - _lastWetnessUpdate >= 0.5d && _lastWetnessUpdate > 0d)
            {
                double dt = nowSeconds - _lastWetnessUpdate;
                if (currentWetness < _lastWetness - 0.0001f)
                {
                    _wetnessDecayPerSecond = (_lastWetness - currentWetness) / dt;
                }
                else if (currentWetness > _lastWetness + 0.0001f)
                {
                    _wetnessDecayPerSecond = 0d;
                }
            }

            _lastWetness = currentWetness;
            _lastWetnessUpdate = nowSeconds;
            if (_wetnessDecayPerSecond <= 0.0001d)
            {
                return Lang.Get("attributeslib:status-effect-wet-paused");
            }

            double remainingRealSeconds = currentWetness / _wetnessDecayPerSecond;
            return FormatWetnessDuration(remainingRealSeconds);
        }

        private static string FormatWetnessDuration(double remainingSeconds)
        {
            long totalSeconds = (long)Math.Ceiling(Math.Max(0d, remainingSeconds));
            return $"{totalSeconds / 60}:{totalSeconds % 60:00}s";
        }

        private static string ConditionalName(string source, EntityPlayer entity)
        {
            const string prefix = "cobbsclasses:conditional/";
            if (!source.StartsWith(prefix, StringComparison.Ordinal))
            {
                return SourceName(source, entity);
            }
            string condition = source[prefix.Length..];
            return Lang.GetIfExists("cobbsclasses:condition-" + condition) ?? Humanize(condition);
        }

        private static string ConditionalBaseAttribute(string code)
        {
            foreach (string suffix in new[] { "WhenInjured", "WhenHungry", "WhenWet" })
            {
                if (code.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return code[..^suffix.Length];
                }
            }

            return code;
        }

        private string FormatRows(IReadOnlyList<StatusPanelRow> rows, int startIndex)
        {
            if (rows.Count == 0)
            {
                return Lang.Get(_search.Length == 0
                    ? "attributeslib:status-panel-empty"
                    : "attributeslib:status-panel-no-results");
            }

            int first = Math.Clamp(startIndex, 0, Math.Max(0, rows.Count - 1));
            List<StatusPanelRow> visible = [.. rows.Skip(first).Take(VISIBLE_ROWS)];
            if (visible.Count > 0 && !visible[0].IsHeading)
            {
                StatusPanelRow? heading = rows.Take(first).LastOrDefault(row => row.IsHeading);
                if (heading is not null)
                {
                    visible.Insert(0, heading);
                    if (visible.Count > VISIBLE_ROWS)
                    {
                        visible.RemoveAt(visible.Count - 1);
                    }
                }
            }

            return string.Join("\n", visible.Select(row => row.IsSpacer ? string.Empty : row.IsHeading
                ? $"<strong><font color=\"#E7C783\">{EscapeVtml(row.Text)}</font></strong>"
                : $"<font color=\"{EscapeVtml(ResolveRowColor(row))}\">  • {EscapeVtml(row.Text)}</font>"));
        }

        private string ResolveRowColor(StatusPanelRow row)
        {
            if (row.Attribute is null)
            {
                return "#D8D0C2";
            }

            return FindDisplayDefinition(row.Attribute)?.Color ?? FindDisplayDefinition(ConditionalBaseAttribute(row.Attribute))?.Color ?? "#D8D0C2";
        }

        private static string EscapeVtml(string value)
        {
            return value.Replace("&", "&amp;", StringComparison.Ordinal)
                .Replace("<", "&lt;", StringComparison.Ordinal)
                .Replace(">", "&gt;", StringComparison.Ordinal);
        }

        private AttributeDisplayDefinition? FindDisplayDefinition(string code)
        {
            IReadOnlyCollection<AttributeDisplayDefinition>? definitions = _api?.ModLoader.GetModSystem<AttributesLibModSystem>()?.Attributes?.Displays.Definitions;
            return definitions?.FirstOrDefault(candidate => candidate.Attribute == code ||
                candidate.Attribute == "attributeslib:" + code || candidate.Attribute.EndsWith(":" + code, StringComparison.Ordinal));
        }

        private static string AttributeName(string code, AttributeDisplayDefinition? display)
        {
            if (display is not null)
            {
                return Lang.GetIfExists(display.Name) ?? display.Name;
            }

            string? localized = Lang.GetIfExists("statname-" + code) ?? Lang.GetIfExists("attributeslib:stat-" + code);
            return string.IsNullOrWhiteSpace(localized) ? Humanize(code) : localized;
        }

        private static string SourceName(string source, EntityPlayer entity)
        {
            if (source.StartsWith(EquipmentSource, StringComparison.Ordinal))
            {
                return source[EquipmentSource.Length..];
            }
            string? classCode = entity.WatchedAttributes.GetString("characterClass");
            string className = string.IsNullOrWhiteSpace(classCode)
                ? "Class"
                : Lang.GetIfExists("game:characterclass-" + classCode) ?? Humanize(classCode);

            const string conditionalPrefix = "cobbsclasses:conditional/";
            if (source.StartsWith(conditionalPrefix, StringComparison.Ordinal))
            {
                string condition = source[conditionalPrefix.Length..];
                return Lang.GetIfExists("cobbsclasses:condition-" + condition) ?? Humanize(condition);
            }

            if (string.Equals(source, "Trait", StringComparison.OrdinalIgnoreCase))
            {
                return className;
            }

            string? localized = Lang.GetIfExists("attributeslib:modifier-source-" + source) ??
                Lang.GetIfExists("attributeslib:modifier-source-" + source.ToLowerInvariant());
            return string.IsNullOrWhiteSpace(localized) ? Humanize(source) : localized;
        }

        private static string ModifierSourceName(string attribute, string source, EntityPlayer entity)
        {
            if (string.Equals(source, "Wearablemod", StringComparison.OrdinalIgnoreCase))
            {
                IInventory? inventory = entity.Player?.InventoryManager?.GetOwnInventory("character");
                if (inventory is not null)
                {
                    foreach ((EnumCharacterDressType type, string name) in new[]
                    {
                        (EnumCharacterDressType.ArmorHead, "Head Armor"),
                        (EnumCharacterDressType.ArmorBody, "Body Armor"),
                        (EnumCharacterDressType.ArmorLegs, "Leg Armor")
                    })
                    {
                        int index = (int)type;
                        if (index >= inventory.Count || inventory[index]?.Itemstack is null)
                        {
                            continue;
                        }

                        StatModifiers? wearable = inventory[index]!.Itemstack!.Collectible.GetCollectibleInterface<IWearableStatsSupplier>()?.GetStatModifiers(inventory[index]);
                        bool contributes = wearable is not null && attribute switch
                        {
                            "hungerrate" => wearable.hungerrate != 0f,
                            "healingeffectivness" => wearable.healingeffectivness != 0f,
                            "rangedWeaponsAcc" => wearable.rangedWeaponsAcc != 0f,
                            "rangedWeaponsSpeed" => wearable.rangedWeaponsSpeed != 0f,
                            "walkspeed" => wearable.walkSpeed != 0f,
                            _ => false
                        };
                        if (contributes)
                        {
                            return Lang.Get("attributeslib:status-effect-armor-slot-" + name.Replace(" ", "-").ToLowerInvariant());
                        }
                    }
                }

                return Lang.Get("attributeslib:status-effect-armor");
            }

            return SourceName(source, entity);
        }

        private bool MatchesSearch(string name, string code, string source)
        {
            return _search.Length == 0 || name.Contains(_search, StringComparison.CurrentCultureIgnoreCase) ||
                code.Contains(_search, StringComparison.OrdinalIgnoreCase) || source.Contains(_search, StringComparison.CurrentCultureIgnoreCase);
        }

        private string FormatModifier(string code, float value)
        {
            return _api?.ModLoader.GetModSystem<AttributesLibModSystem>()?.Attributes?.Displays.FormatValue(code, (decimal)value, signed: true) ??
                (value > 0 ? "+" : "") + value.ToString("0.##", CultureInfo.CurrentCulture);
        }

        private static string FormatRemaining(double? remainingSeconds)
        {
            if (remainingSeconds is not double seconds || !double.IsFinite(seconds) || seconds <= 0d)
            {
                return string.Empty;
            }

            long totalSeconds = (long)Math.Ceiling(seconds);
            long minutes = totalSeconds / 60;
            long secondsPart = totalSeconds % 60;
            return $" ({Lang.Get("attributeslib:display-time-remaining", $"{minutes}:{secondsPart:00}")})";
        }

        private static int FirstVisibleRow(int rowCount, float scroll)
        {
            // Rich text clips the final baseline slightly before the viewport edge. Keep one
            // extra row of scroll range so the final entry can be brought fully into view.
            int lastStart = Math.Max(0, rowCount - (VISIBLE_ROWS - 2));
            return (int)Math.Round(Math.Clamp(scroll, 0f, 1f) * lastStart);
        }

        private static string Humanize(string value)
        {
            string normalized = value.Replace(':', ' ').Replace('-', ' ').Replace('_', ' ');
            System.Text.StringBuilder result = new(normalized.Length + 8);
            for (int index = 0; index < normalized.Length; index++)
            {
                char current = normalized[index];
                if (index > 0 && char.IsUpper(current) && char.IsLower(normalized[index - 1]))
                {
                    result.Append(' ');
                }

                result.Append(current);
            }

            string text = result.ToString().Trim();
            return text.Length == 0 ? value : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
        }

        private void OnSearchChanged(string value)
        {
            if (_settingSearchText || _isComposing)
            {
                return;
            }

            _search = value ?? string.Empty;
            _scroll = 0;
            UpdateRows();
        }

        private void OnScrollChanged(float value)
        {
            if (_isComposing || _isUpdatingRows)
            {
                return;
            }

            List<StatusPanelRow> rows = BuildRows();
            double maxScroll = Math.Max(0, rows.Count * ROW_HEIGHT - VIEWPORT_HEIGHT);
            _scroll = maxScroll <= 0 ? 0 : (float)Math.Clamp(value / maxScroll, 0d, 1d);
            UpdateRows();
        }

        private void OnClientTick(float _)
        {
            if (_rowsText is null || _dialog?.IsOpened() != true)
            {
                return;
            }

            UpdateRows();
        }

        private void ScheduleRefresh()
        {
            if (_api is not null)
            {
                _refreshCallback = _api.Event.RegisterCallback(OnRefreshCallback, 1000, permittedWhilePaused: true);
            }
        }

        private void OnRefreshCallback(float deltaTime)
        {
            if (_api is null)
            {
                return;
            }

            OnClientTick(deltaTime);
            ScheduleRefresh();
        }

        private void UpdateRows()
        {
            if (_rowsText is null || _rowsBounds is null)
            {
                return;
            }

            _isUpdatingRows = true;
            try
            {
                List<StatusPanelRow> rows = BuildRows();
                double contentHeight = rows.Count * ROW_HEIGHT;
                double maxScroll = Math.Max(0, contentHeight - VIEWPORT_HEIGHT);
                double scrollOffset = _scroll * maxScroll;
                int firstRow = FirstVisibleRow(rows.Count, _scroll);
                _scrollbar?.SetHeights((float)VIEWPORT_HEIGHT, (float)contentHeight);
                if (_scrollbar is { } scrollbar)
                {
                    scrollbar.CurrentYPosition = (float)scrollOffset;
                }

                _rowsText.SetNewText(FormatRows(rows, firstRow), CairoFont.WhiteDetailText(), null);
                _rowsText.RecomposeText();
            }
            finally
            {
                _isUpdatingRows = false;
            }
        }

        public override void Dispose()
        {
            if (_api is { } api)
            {
                _api.Event.BlockTexturesLoaded -= RegisterStatusTab;
                api.Event.UnregisterCallback(_refreshCallback);
            }

            if (_dialog is not null)
            {
                if (_statusTab is not null)
                {
                    _dialog.Tabs.Remove(_statusTab);
                }
                if (_dialog.RenderTabHandlers.Contains(ComposePanel))
                {
                    _dialog.RenderTabHandlers.Remove(ComposePanel);
                }
            }

            _rowsText = null;
            _rowsBounds = null;
            _scrollbar = null;
            _statusTab = null;
            _dialog = null;
            _api = null;
            base.Dispose();
        }

        private sealed record StatusPanelRow(string Text, bool IsHeading, bool IsSpacer = false, string? Attribute = null);

        private sealed class HoverAwareScrollbar : GuiElementScrollbar
        {
            private readonly ElementBounds? _contentBounds;

            public HoverAwareScrollbar(ICoreClientAPI api, Action<float> onChanged, ElementBounds bounds, ElementBounds? contentBounds)
                : base(api, onChanged, bounds)
            {
                _contentBounds = contentBounds;
            }

            public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
            {
                bool overScrollbar = Bounds.PointInside(api.Input.MouseX, api.Input.MouseY);
                bool overContent = false;
                if (_contentBounds is not null)
                {
                    try
                    {
                        overContent = _contentBounds.PointInside(api.Input.MouseX, api.Input.MouseY);
                    }
                    catch (NullReferenceException)
                    {
                        // The clip's relative bounds can be unresolved during early GUI composition.
                    }
                }

                if (!overScrollbar && !overContent)
                {
                    return;
                }

                int value = args.value;
                float preciseValue = args.valuePrecise;
                args.value = -value;
                args.valuePrecise = -preciseValue;
                try
                {
                    base.OnMouseWheel(api, args);
                }
                finally
                {
                    args.value = value;
                    args.valuePrecise = preciseValue;
                }
            }
        }
    }
}

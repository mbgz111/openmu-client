#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Skills;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets;

namespace Client.Main.Controls.UI.Game.MuHelper
{
    /// <summary>
    /// The game's own MU Helper window (Original interface): <c>mcMacroMain</c> of
    /// <c>Data/Interface/GFx/MacroMain</c> with its three tabs (hunting, obtaining, other), filled from the helper
    /// data of the character. The skill slots open the list of learned skills the file keeps beside the window.
    /// </summary>
    internal sealed partial class OriginalMuHelperWindow : UIControl
    {
        private const string MovieName = "MacroMain";

        // Stage pixels of the file, relative to the window: the tabs' content starts at (20, 112).
        private static readonly Point StageSize = new(327, 639);
        private static readonly Rectangle SecondsBox = new(94, 284, 28, 17);
        private static readonly Rectangle ItemNameBox = new(77, 363, 146, 17);
        private const int Ranges = 8;
        private const int NameRows = 5;
        private const float NameRowPitch = 16f;

        private const int TabHunt = 0, TabItem = 1, TabEtc = 2;

        private static bool? _available;

        private readonly Panel _panel;
        private readonly SubWindow[] _subWindows;
        private readonly TextFieldControl _seconds;
        private readonly TextFieldControl _itemName;
        private MuHelperConfig _edit = new();
        private int _tab;
        private int _selectedName = -1;
        private int _nameScroll;
        private Action<int>? _pickTarget;

        public OriginalMuHelperWindow()
        {
            AutoViewSize = false;
            Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, StageSize.X, StageSize.Y));
            ControlSize = new Point(size.Width, size.Height);
            ViewSize = ControlSize;
            Interactive = true;
            Visible = false;

            Picker = new SkillPicker(this) { Visible = false };
            _subWindows = new[] { SubRecovery, SubParty, SubSkill1, SubSkill2 }.Select(kind => new SubWindow(this, kind)).ToArray();
            _panel = new Panel(this);
            Controls.Add(_panel);

            _seconds = TextFieldControl.Create();
            GfxTextInput.Place(_seconds, SecondsBox, new Color(215, 188, 101));
            _seconds.ValueChanged += (_, _) =>
            {
                string digits = Digits(_seconds.Value);
                if (digits != _seconds.Value)
                    _seconds.Value = digits;
                _edit.MaxSecondsAway = int.TryParse(digits, out int seconds) ? seconds : 0;
            };
            _seconds.Click += (_, _) => _seconds.OnFocus();
            Controls.Add(_seconds);

            _itemName = TextFieldControl.Create();
            GfxTextInput.Place(_itemName, ItemNameBox, new Color(215, 188, 101));
            _itemName.ValueChanged += (_, _) =>
            {
                string value = new string((_itemName.Value ?? string.Empty).Where(c => c >= 32 && c < 127)
                    .Take(MuHelperConfig.MaxExtraItemNameLength).ToArray());
                if (value != _itemName.Value)
                    _itemName.Value = value;
            };
            _itemName.EnterKeyPressed += (_, _) => MuGame.ScheduleOnMainThread(AddName);
            _itemName.Click += (_, _) => _itemName.OnFocus();
            Controls.Add(_itemName);
        }

        /// <summary>The number typed in a seconds box: digits only, no leading zero, three at most.</summary>
        private static string Digits(string? typed)
        {
            string digits = new string((typed ?? string.Empty).Where(char.IsDigit).ToArray());
            string trimmed = digits.TrimStart('0');
            if (trimmed.Length == 0 && digits.Length > 0)
                trimmed = "0";
            return trimmed.Length > 3 ? trimmed[..3] : trimmed;
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>The list of learned skills shown left of the window while a slot is being filled.</summary>
        public SkillPicker Picker { get; }

        private static CharacterState? State => MuGame.Network?.GetCharacterState();

        public void Show()
        {
            _edit = MuHelperState.GetConfig(State?.Name).Clone();
            _seconds.Value = _edit.MaxSecondsAway.ToString();
            _itemName.Value = string.Empty;
            _selectedName = -1;
            _nameScroll = 0;

            // The right side of the screen, like the other windows of the game; the skill list opens on its left.
            Point screen = UiScaler.VirtualSize;
            X = screen.X - ControlSize.X - 8;
            Y = 56;
            Picker.X = X - (int)MathF.Round(Picker.ControlSize.X * GfxMovie.InterfaceScale);
            Picker.Y = Y + (int)MathF.Round(194f * GfxMovie.InterfaceScale);

            Visible = true;
            BringToFront();
            SelectTab(_tab);
        }

        public void Hide()
        {
            ClosePicker();
            CloseSubs(false);
            Blur();
            Visible = false;
        }

        public void Toggle()
        {
            if (Visible)
                Hide();
            else
                Show();
        }

        private void Blur()
        {
            foreach (TextFieldControl field in new[] { _seconds, _itemName })
            {
                field.Blur();
                if (Scene?.FocusControl == field)
                    Scene.FocusControl = null;
            }
        }

        private void SelectTab(int tab)
        {
            _tab = tab;
            ClosePicker();
            CloseSubs(true);
            Blur();
            _seconds.Visible = tab == TabHunt;
            _itemName.Visible = tab == TabItem;
        }

        private void Save()
        {
            _ = MuGame.Network?.GetCharacterService()?.SendMuHelperSaveDataAsync(_edit.ToBytes());
        }

        private void Reset()
        {
            CloseSubs(true);
            _edit = new MuHelperConfig();
            _seconds.Value = _edit.MaxSecondsAway.ToString();
            _selectedName = -1;
            _nameScroll = 0;
        }

        private List<string> Names() => _edit.ExtraItemNames.Where(name => !string.IsNullOrEmpty(name)).ToList();

        private void AddName()
        {
            string name = (_itemName.Value ?? string.Empty).Trim();
            int free = Array.IndexOf(_edit.ExtraItemNames, string.Empty);
            if (name.Length == 0 || free < 0 || _edit.ExtraItemNames.Contains(name, StringComparer.OrdinalIgnoreCase))
                return;
            _edit.ExtraItemNames[free] = name;
            _edit.PickExtraItems = true;
            _itemName.Value = string.Empty;
        }

        private void RemoveName()
        {
            List<string> names = Names();
            if (names.Count == 0)
                return;
            int index = _selectedName >= 0 && _selectedName < names.Count ? _selectedName : names.Count - 1;
            names.RemoveAt(index);
            for (int i = 0; i < MuHelperConfig.ExtraItemCount; i++)
                _edit.ExtraItemNames[i] = i < names.Count ? names[i] : string.Empty;
            _selectedName = -1;
            _nameScroll = Math.Clamp(_nameScroll, 0, Math.Max(0, names.Count - NameRows));
        }

        private void OpenPicker(Action<int> assign)
        {
            CloseSubs(true);
            _pickTarget = assign;
            Picker.Open();
        }

        private void ClosePicker()
        {
            _pickTarget = null;
            Picker.Visible = false;
        }

        private void Picked(int skillId)
        {
            _pickTarget?.Invoke(skillId);
            ClosePicker();
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Visible || Status != GameControlStatus.Ready)
                return;

            if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
            {
                if (Picker.Visible)
                    ClosePicker();
                else if (_subWindows.Any(sub => sub.Visible))
                    CloseSubs(false);
                else
                    Hide();
            }
        }

        public override bool ProcessMouseScroll(int scrollDelta)
        {
            if (!Visible || _tab != TabItem)
                return false;
            _nameScroll = Math.Clamp(_nameScroll - Math.Sign(scrollDelta), 0, Math.Max(0, Names().Count - NameRows));
            return true;
        }

        public override bool OnClick()
        {
            base.OnClick();
            return true;
        }

        private static void DrawSkillIcon(SpriteBatch spriteBatch, Rectangle slot, int skillId, float alpha)
        {
            if (skillId <= 0)
                return;
            var definition = SkillDatabase.GetSkillDefinition((ushort)skillId);
            if (!SkillIconAtlas.TryResolve((ushort)skillId, definition, out var frame))
                return;
            Texture2D? texture = SkillIconRenderer.GetIconTexture(frame.TexturePath, false, out Color tint);
            if (texture == null)
                return;

            float scale = MathF.Min((slot.Width - 4) / (float)SkillIconAtlas.IconWidth, (slot.Height - 4) / (float)SkillIconAtlas.IconHeight);
            int width = Math.Max(1, (int)MathF.Round(SkillIconAtlas.IconWidth * scale));
            int height = Math.Max(1, (int)MathF.Round(SkillIconAtlas.IconHeight * scale));
            spriteBatch.Draw(texture, new Rectangle(slot.Center.X - width / 2, slot.Center.Y - height / 2, width, height),
                frame.SourceRectangle, tint * alpha);
        }

        private sealed class Panel : GfxWindowControl
        {
            private const string Hunt = "mcTapHunt.", Item = "mcTapItem.", Etc = "mcTapEtc.";

            private readonly OriginalMuHelperWindow _owner;
            private readonly List<(GfxWindowButton Button, Func<bool> Value)> _checks = new();
            private readonly List<(string Path, Func<int> Skill)> _slots = new();
            private readonly GfxWindowButton[] _tabs = new GfxWindowButton[3];
            private readonly GfxWindowButton[] _huntRange = new GfxWindowButton[Ranges];
            private readonly GfxWindowButton[] _getRange = new GfxWindowButton[Ranges];
            private readonly GfxWindowButton[] _ravenModes = new GfxWindowButton[3];
            private GfxWindowButton? _autoHeal, _drainLife;
            private Rectangle _nameArea;

            public Panel(OriginalMuHelperWindow owner)
                : base(MovieName, "g_mcMacroMain.mcMacroMain", StageSize)
            {
                _owner = owner;
                Solo = true;

                SetText("tfTitle.textField", "MU Helper");
                AddButton("btnClose", null, owner.Hide);
                AddButton("btnInit", "Initialization", owner.Reset);
                AddButton("btnSave", "Save Setting", owner.Save);
                _tabs[TabHunt] = AddButton("btnTapHunt", "Hunting", () => owner.SelectTab(TabHunt));
                _tabs[TabItem] = AddButton("btnTapGet", "Obtaining", () => owner.SelectTab(TabItem));
                _tabs[TabEtc] = AddButton("btnTapEtc", "Other", () => owner.SelectTab(TabEtc));
                Hide("mcAreaLimitsCaution");
                Hide("mcTabLimitsCaution");

                BuildHunt();
                BuildItem();
                BuildEtc();
            }

            private MuHelperConfig Config => _owner._edit;

            private GfxWindowButton Check(string path, string caption, Func<bool>? get, Action<bool>? set)
            {
                GfxWindowButton button = AddButton(path, caption, null);
                if (get == null || set == null)
                {
                    // An option of the later seasons the helper data of this server does not hold.
                    button.Enabled = false;
                    return button;
                }

                button.OnClick = () => set(!get());
                _checks.Add((button, get));
                return button;
            }

            private void Slot(string path, Func<int> get, Action<int> set)
            {
                GfxWindowButton button = AddButton(path, null, () => _owner.OpenPicker(set));
                button.OnRightClick = () => set(0);
                _slots.Add((path, get));
            }

            private void BuildHunt()
            {
                SetText(Hunt + "tfHuntArea.textField", "Range");
                for (int i = 0; i < Ranges; i++)
                {
                    int range = i + 1;
                    _huntRange[i] = AddButton(Hunt + "mcHuntArea.btnArea" + range, range.ToString(), () => Config.HuntingRange = range);
                }

                Check(Hunt + "cbNormalAttack", "Basic Attack", () => Config.FallbackBasicAttack, v => Config.FallbackBasicAttack = v);
                Check(Hunt + "cbDenseMonsterTarget", "Dense Monsters", null, null);
                Check(Hunt + "cbCloseRangeSkill", "Self Defense", () => Config.UseSelfDefense, v => Config.UseSelfDefense = v);
                Check(Hunt + "cbLongRangeCounter", "Counter Attack", () => Config.LongRangeCounterAttack, v => Config.LongRangeCounterAttack = v);
                Check(Hunt + "cbReturnPoint", "Original Position", () => Config.ReturnToOriginalPosition, v => Config.ReturnToOriginalPosition = v);
                Hide(Hunt + "cbTemporaryForcedLongRangeCounter");
                Hide(Hunt + "cbTemporaryForcedReturnPoint");
                SetText(Hunt + "tfReturn_timeUnit.textField", "sec");

                Check(Hunt + "cbAutoPotion", "Potion", () => Config.UseHealPotion, v => Config.UseHealPotion = v);
                _autoHeal = Check(Hunt + "cbAutoHeal", "Auto Heal", () => Config.AutoHeal, v => Config.AutoHeal = v);
                _drainLife = Check(Hunt + "cbDrainLife", "Drain Life", () => Config.UseDrainLife, v => Config.UseDrainLife = v);
                Check(Hunt + "cbSupportParty", "Party", () => Config.SupportParty, v => Config.SupportParty = v);
                // The gear buttons open the small windows of the file beside this one.
                AddButton(Hunt + "btnAutoPotionMenu", null, () => _owner.OpenSub(SubRecovery));
                AddButton(Hunt + "btnSupportPartyMenu", null, () => _owner.OpenSub(SubParty));
                AddButton(Hunt + "btnSkill1_conditionMenu", null, () => _owner.OpenSub(SubSkill1));
                AddButton(Hunt + "btnSkill2_conditionMenu", null, () => _owner.OpenSub(SubSkill2));

                SetText(Hunt + "tfBasicSkill.textField", "Basic Skill");
                SetText(Hunt + "tfSkill1.textField", "Skill 1");
                SetText(Hunt + "tfSkill2.textField", "Skill 2");
                Slot(Hunt + "mcBasicSkill", () => Config.BasicSkillId, v => Config.BasicSkillId = v);
                Slot(Hunt + "mcSkill1", () => Config.ActivationSkill1Id, v => Config.ActivationSkill1Id = v);
                Slot(Hunt + "mcSkill2", () => Config.ActivationSkill2Id, v => Config.ActivationSkill2Id = v);

                Check(Hunt + "mcSubSkill.cbCombo", "Combo", () => Config.UseCombo, v => Config.UseCombo = v);
                Check(Hunt + "mcDarkSpirit.cbUseDarkSpirit", "Dark Spirit", () => Config.UseDarkRaven, v => Config.UseDarkRaven = v);
                _ravenModes[0] = AddButton(Hunt + "mcDarkSpirit.rbNoneAttack", "Cease", () => Config.DarkRavenMode = 0);
                _ravenModes[1] = AddButton(Hunt + "mcDarkSpirit.rbAutoAttack", "Auto Attack", () => Config.DarkRavenMode = 1);
                _ravenModes[2] = AddButton(Hunt + "mcDarkSpirit.rbWithAttack", "Attack With Owner", () => Config.DarkRavenMode = 2);
                Hide(Hunt + "mcSlayer");

                Check(Hunt + "mcBuffSkillSlots.cbBuff", "Buff Duration", () => Config.BuffOnDuration, v => Config.BuffOnDuration = v);
                for (int i = 0; i < 6; i++)
                {
                    string path = Hunt + "mcBuffSkillSlots.mcBuff" + (i + 1);
                    if (i >= Config.BuffSkillIds.Length)
                    {
                        Hide(path);
                        continue;
                    }

                    int slot = i;
                    Slot(path, () => Config.BuffSkillIds[slot], v => Config.BuffSkillIds[slot] = v);
                }

                Check(Hunt + "mcBuffItemSlots.cbBuffItem", "Buff Item", null, null);
            }

            private void BuildItem()
            {
                SetText(Item + "tfGetArea.textField", "Range");
                for (int i = 0; i < Ranges; i++)
                {
                    int range = i + 1;
                    _getRange[i] = AddButton(Item + "mcGetArea.btnArea" + range, range.ToString(), () => Config.ObtainRange = range);
                }

                Check(Item + "cbItemRepair", "Repair Item", () => Config.RepairItem, v => Config.RepairItem = v);
                Check(Item + "cbRepairMuun", "Repair Muun", null, null);
                Check(Item + "cbRepairGuardian", "Repair Guardian", null, null);
                Check(Item + "cbGetAllItem", "Pick All Near Items", () => Config.PickAllItems, v =>
                {
                    Config.PickAllItems = v;
                    if (v)
                        Config.PickSelectItems = false;
                });
                Check(Item + "cbSelectiveGetItem", "Pick Selected Items", () => Config.PickSelectItems, v =>
                {
                    Config.PickSelectItems = v;
                    if (v)
                        Config.PickAllItems = false;
                });
                Check(Item + "cbJewelItem", "Jewel/Gem", () => Config.PickJewel, v => Config.PickJewel = v);
                Check(Item + "cbSetItem", "Set Item", () => Config.PickAncient, v => Config.PickAncient = v);
                Check(Item + "cbZen", "Zen", () => Config.PickZen, v => Config.PickZen = v);
                Check(Item + "cbExcellentItem", "Excellent Item", () => Config.PickExcellent, v => Config.PickExcellent = v);
                Check(Item + "cbEtcGetItem", "Add Extra Item", () => Config.PickExtraItems, v => Config.PickExtraItems = v);
                Check(Item + "cbEventInvenItem", "Event Item", null, null);

                AddButton(Item + "btnRegItem", "Add", _owner.AddName);
                AddButton(Item + "btnUnRegItem", "Delete", _owner.RemoveName);
                SetText(Item + "tfRegItemList.textField", "Extra Item List");
                AddButton(Item + "mcRegList.sbRegList.upArrow", null, () => Scroll(-1));
                AddButton(Item + "mcRegList.sbRegList.downArrow", null, () => Scroll(1));
            }

            private void BuildEtc()
            {
                Check(Etc + "cbAcceptParty_friend", "Auto accept: Friend", () => Config.AutoAcceptFriend, v => Config.AutoAcceptFriend = v);
                Check(Etc + "cbAcceptParty_guild", "Auto accept: Guild Member", () => Config.AutoAcceptGuild, v => Config.AutoAcceptGuild = v);
                Check(Etc + "cbUseEliteManaPotion", "Use Elite Mana Potion", null, null);
            }

            private void Scroll(int rows) =>
                _owner._nameScroll = Math.Clamp(_owner._nameScroll + rows, 0, Math.Max(0, _owner.Names().Count - NameRows));

            public override void Update(GameTime gameTime)
            {
                foreach ((GfxWindowButton button, Func<bool> value) in _checks)
                    button.Selected = value();
                for (int i = 0; i < _tabs.Length; i++)
                    _tabs[i].Selected = i == _owner._tab;
                for (int i = 0; i < Ranges; i++)
                {
                    _huntRange[i].Selected = i + 1 == Math.Clamp(Config.HuntingRange, 1, Ranges);
                    _getRange[i].Selected = i + 1 == Math.Clamp(Config.ObtainRange, 1, Ranges);
                }

                for (int i = 0; i < _ravenModes.Length; i++)
                    _ravenModes[i].Selected = Config.DarkRavenMode == i;

                // Heal belongs to the elf and drain life to the summoner.
                CharacterClassNumber @class = State?.Class ?? CharacterClassNumber.DarkWizard;
                if (_autoHeal != null)
                    _autoHeal.Visible = IsElf(@class);
                if (_drainLife != null)
                    _drainLife.Visible = IsSummoner(@class);

                base.Update(gameTime);
                if (!Visible || Window == null)
                    return;

                // A click on a name of the list selects it for the Delete button.
                var mouse = MuGame.Instance.UiMouseState;
                if (_owner._tab == TabItem && mouse.LeftButton == ButtonState.Released
                    && MuGame.Instance.PrevUiMouseState.LeftButton == ButtonState.Pressed)
                {
                    Point pointer = PointerForHitTest(mouse.Position);
                    if (_nameArea.Contains(pointer) && _nameArea.Height > 0)
                    {
                        int row = (pointer.Y - _nameArea.Y) * NameRows / _nameArea.Height + _owner._nameScroll;
                        _owner._selectedName = row < _owner.Names().Count ? row : -1;
                    }
                }
            }

            protected override void OnBeforeDraw()
            {
                if (Window == null)
                    return;

                Show("mcTapHunt", _owner._tab == TabHunt);
                Show("mcTapItem", _owner._tab == TabItem);
                Show("mcTapEtc", _owner._tab == TabEtc);

                // The bars under the numbers are lit up to the chosen range.
                LightRange(Hunt + "mcHuntArea", Config.HuntingRange);
                LightRange(Item + "mcGetArea", Config.ObtainRange);

                // Only the classes that have them see the combo and the Dark Spirit options.
                CharacterClassNumber @class = State?.Class ?? CharacterClassNumber.DarkWizard;
                bool knight = @class is CharacterClassNumber.DarkKnight or CharacterClassNumber.BladeKnight or CharacterClassNumber.BladeMaster;
                bool lord = @class is CharacterClassNumber.DarkLord or CharacterClassNumber.LordEmperor;
                Show(Hunt + "mcSubSkill", knight);
                Show(Hunt + "mcDarkSpirit", lord);

                if (Resolve(Hunt + "tfSkill1_Condition.textField") is { } first)
                    first.Text = Condition(Config.Skill1UseTimer, Config.Skill1UseCondition);
                if (Resolve(Hunt + "tfSkill2_Condition.textField") is { } second)
                    second.Text = Condition(Config.Skill2UseTimer, Config.Skill2UseCondition);

                // The list is drawn row by row after the window.
                Show(Item + "mcRegList.slRegList", false);
            }

            private static string? Condition(bool timer, bool condition) => timer ? "Delay" : condition ? "Con" : null;

            private void Show(string path, bool visible)
            {
                if (Resolve(path) is { } node)
                    node.Visible = visible;
            }

            private void LightRange(string path, int range)
            {
                for (int i = 1; i <= Ranges; i++)
                    Resolve(path + ".mcArea" + i)?.GotoFrame(i <= range ? 1 : 0);
            }

            public override void Draw(GameTime gameTime)
            {
                base.Draw(gameTime);
                if (Status != GameControlStatus.Ready || !Visible || Movie == null || Window == null)
                    return;

                SpriteBatch spriteBatch = GraphicsManager.Instance.Sprite;
                if (_owner._tab == TabHunt)
                {
                    using var scope = new SpriteBatchScope(spriteBatch, SpriteSortMode.Deferred, BlendState.AlphaBlend,
                        SamplerState.LinearClamp, transform: UiScaler.SpriteTransform);
                    foreach ((string path, Func<int> skill) in _slots)
                    {
                        if (Resolve(path) is { } node)
                            DrawSkillIcon(spriteBatch, GfxMovie.BoundsOf(node, StageTransform), skill(), Alpha);
                    }

                    if (Resolve(Hunt + "mcDarkSpirit") is { Visible: true })
                    {
                        foreach (GfxWindowButton mode in _ravenModes)
                        {
                            if (mode.Node != null)
                                GfxRadioMark.Draw(spriteBatch, mode.Node, StageTransform, mode.Selected, Alpha);
                        }
                    }
                }
                else if (_owner._tab == TabItem)
                {
                    DrawNames(spriteBatch);
                }
            }

            private void DrawNames(SpriteBatch spriteBatch)
            {
                if (Movie == null || Resolve(Item + "mcRegList.slRegList") is not { } list || list.Find("textField") is not { } field)
                    return;

                GfxMatrix place = GfxMatrix.Multiply(StageTransform, list.Parent!.StageMatrix());
                (float left, float top) = place.Apply(list.X, list.Y);
                float scale = StageTransform.A;
                _nameArea = new Rectangle((int)left, (int)top, (int)(232f * scale), (int)(NameRows * NameRowPitch * scale));

                List<string> names = _owner.Names();
                using var context = new GfxDrawContext(Movie, spriteBatch);
                for (int row = 0; row < NameRows; row++)
                {
                    int index = row + _owner._nameScroll;
                    if (index >= names.Count)
                        break;
                    float y = top + row * NameRowPitch * scale;
                    if (index == _owner._selectedName)
                    {
                        context.FillBox(GfxMatrix.Identity, new GfxRect(left, y, left + 232f * scale, y + NameRowPitch * scale),
                            new Color(255, 214, 128) * (0.18f * Alpha));
                    }

                    field.Text = names[index];
                    field.Visible = true;
                    list.Visible = true;
                    context.DrawNode(list, new GfxMatrix(scale, 0f, 0f, scale, left, y), Alpha, null);
                }

                list.Visible = false;
            }
        }

        /// <summary>The grid of learned skills of the file (<c>mcSkillSlot</c>), shown while a slot is being filled.</summary>
        internal sealed class SkillPicker : GfxWindowControl
        {
            private const int Cells = 32;

            private readonly OriginalMuHelperWindow _owner;
            private readonly GfxWindowButton[] _cells = new GfxWindowButton[Cells];
            private readonly List<int> _skills = new();

            public SkillPicker(OriginalMuHelperWindow owner)
                : base(MovieName, "g_mcMacroMain.mcSkillSlot", new Point(132, 336))
            {
                _owner = owner;
                Solo = true;
                for (int i = 0; i < Cells; i++)
                {
                    int index = i;
                    _cells[i] = AddButton("mcSkill_" + i, null, () =>
                    {
                        if (index < _skills.Count)
                            _owner.Picked(_skills[index]);
                    });
                }
            }

            public void Open()
            {
                _skills.Clear();
                if (State != null)
                    _skills.AddRange(State.GetSkills().Select(skill => (int)skill.SkillId).Distinct().OrderBy(id => id).Take(Cells));
                for (int i = 0; i < Cells; i++)
                    _cells[i].Visible = i < _skills.Count;
                Visible = true;
                BringToFront();
            }

            public override void Draw(GameTime gameTime)
            {
                base.Draw(gameTime);
                if (Status != GameControlStatus.Ready || !Visible || Window == null)
                    return;

                SpriteBatch spriteBatch = GraphicsManager.Instance.Sprite;
                using var scope = new SpriteBatchScope(spriteBatch, SpriteSortMode.Deferred, BlendState.AlphaBlend,
                    SamplerState.LinearClamp, transform: UiScaler.SpriteTransform);
                for (int i = 0; i < _skills.Count && i < Cells; i++)
                {
                    if (_cells[i].Node != null)
                        DrawSkillIcon(spriteBatch, _cells[i].Bounds, _skills[i], Alpha);
                }
            }
        }
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Models;
using Client.Main.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets;

namespace Client.Main.Controls.UI.Game.MuHelper
{
    internal sealed partial class OriginalMuHelperWindow
    {
        private const int SubRecovery = 0, SubParty = 1, SubSkill1 = 2, SubSkill2 = 3;

        /// <summary>
        /// A small window of <c>Data/Interface/GFx/MacroSub</c> the gear buttons of the hunting tab open: the life
        /// levels of potion, heal and drain life, the party support and the conditions of the two activation skills.
        /// It edits the same data as the main window; Close puts its part back as it was when it was opened.
        /// </summary>
        internal sealed class SubWindow : UIControl
        {
            private const string SubMovie = "MacroSub";
            private static readonly Rectangle DelayBox = new(33, 88, 28, 17);
            private static readonly Rectangle IntervalBox = new(243, 83, 29, 17);

            private readonly OriginalMuHelperWindow _owner;
            private readonly int _kind;
            private readonly TextFieldControl? _number;
            private MuHelperConfig _before = new();

            public SubWindow(OriginalMuHelperWindow owner, int kind)
            {
                _owner = owner;
                _kind = kind;
                Point stage = kind is SubSkill1 or SubSkill2 ? new Point(306, 541) : new Point(306, 342);
                AutoViewSize = false;
                Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, stage.X, stage.Y));
                ControlSize = new Point(size.Width, size.Height);
                ViewSize = ControlSize;
                Interactive = true;
                Visible = false;

                Controls.Add(new SubPanel(this, stage));
                if (kind == SubRecovery)
                    return;

                _number = TextFieldControl.Create();
                GfxTextInput.Place(_number, kind == SubParty ? IntervalBox : DelayBox, new Color(215, 188, 101));
                _number.ValueChanged += (_, _) =>
                {
                    string digits = Digits(_number.Value);
                    if (digits != _number.Value)
                        _number.Value = digits;
                    Number = int.TryParse(digits, out int seconds) ? seconds : 0;
                };
                _number.Click += (_, _) => _number.OnFocus();
                Controls.Add(_number);
            }

            private MuHelperConfig Config => _owner._edit;

            /// <summary>The seconds typed in the window: the buff interval or the delay of the skill.</summary>
            private int Number
            {
                get => _kind switch
                {
                    SubParty => Config.BuffIntervalSeconds,
                    SubSkill1 => Config.DelaySkill1,
                    SubSkill2 => Config.DelaySkill2,
                    _ => 0,
                };
                set
                {
                    switch (_kind)
                    {
                        case SubParty: Config.BuffIntervalSeconds = value; break;
                        case SubSkill1: Config.DelaySkill1 = value; break;
                        case SubSkill2: Config.DelaySkill2 = value; break;
                    }
                }
            }

            public void Open()
            {
                _before = Config.Clone();
                ShowNumber();

                // Left of the main window, where the list of skills opens too.
                X = Math.Max(0, _owner.X - ControlSize.X - 4);
                Y = _owner.Y + 40;
                Visible = true;
                BringToFront();
            }

            /// <summary>Closes the window; without <paramref name="keep"/> its part of the data is put back.</summary>
            public void Close(bool keep)
            {
                if (!Visible)
                    return;
                if (!keep)
                    CopyPart(_before, Config);
                if (_number != null)
                {
                    _number.Blur();
                    if (Scene?.FocusControl == _number)
                        Scene.FocusControl = null;
                }

                Visible = false;
            }

            private void Reset()
            {
                CopyPart(new MuHelperConfig(), Config);
                ShowNumber();
            }

            private void ShowNumber()
            {
                if (_number != null)
                    _number.Value = Number.ToString();
            }

            private void CopyPart(MuHelperConfig from, MuHelperConfig to)
            {
                switch (_kind)
                {
                    case SubRecovery:
                        to.PotionThreshold = from.PotionThreshold;
                        to.HealThreshold = from.HealThreshold;
                        to.DrainLifeThreshold = from.DrainLifeThreshold;
                        break;
                    case SubParty:
                        to.BuffDurationForParty = from.BuffDurationForParty;
                        to.BuffIntervalSeconds = from.BuffIntervalSeconds;
                        to.AutoHealParty = from.AutoHealParty;
                        to.HealPartyThreshold = from.HealPartyThreshold;
                        break;
                    case SubSkill1:
                        to.DelaySkill1 = from.DelaySkill1;
                        to.Skill1UseTimer = from.Skill1UseTimer;
                        to.Skill1UseCondition = from.Skill1UseCondition;
                        to.Skill1ConditionAttacking = from.Skill1ConditionAttacking;
                        to.Skill1SubCondition = from.Skill1SubCondition;
                        break;
                    case SubSkill2:
                        to.DelaySkill2 = from.DelaySkill2;
                        to.Skill2UseTimer = from.Skill2UseTimer;
                        to.Skill2UseCondition = from.Skill2UseCondition;
                        to.Skill2ConditionAttacking = from.Skill2ConditionAttacking;
                        to.Skill2SubCondition = from.Skill2SubCondition;
                        break;
                }
            }

            public override bool OnClick()
            {
                base.OnClick();
                return true;
            }

            private sealed class SubPanel : GfxWindowControl
            {
                private const int Steps = 10;

                private readonly SubWindow _sub;
                private readonly List<(GfxWindowButton Button, Func<bool> Value)> _checks = new();
                private readonly List<(string Group, Func<int> Value)> _ratios = new();
                private readonly List<GfxWindowButton> _radios = new();

                public SubPanel(SubWindow sub, Point stage)
                    : base(SubMovie, "g_mcMacroSub." + PathOf(sub._kind), stage)
                {
                    _sub = sub;
                    Solo = true;

                    AddButton("btnReset", "Reset", sub.Reset);
                    AddButton("btnSave", "Save", () => sub.Close(true));
                    AddButton("btnClose", "Close", () => sub.Close(false));

                    switch (sub._kind)
                    {
                        case SubRecovery:
                            BuildRecovery();
                            break;
                        case SubParty:
                            BuildParty();
                            break;
                        case SubSkill1:
                            BuildSkill("Skill 1", () => Config.Skill1UseTimer, v => Config.Skill1UseTimer = v,
                                () => Config.Skill1UseCondition, v => Config.Skill1UseCondition = v,
                                () => Config.Skill1ConditionAttacking, v => Config.Skill1ConditionAttacking = v,
                                () => Config.Skill1SubCondition, v => Config.Skill1SubCondition = v);
                            break;
                        default:
                            BuildSkill("Skill 2", () => Config.Skill2UseTimer, v => Config.Skill2UseTimer = v,
                                () => Config.Skill2UseCondition, v => Config.Skill2UseCondition = v,
                                () => Config.Skill2ConditionAttacking, v => Config.Skill2ConditionAttacking = v,
                                () => Config.Skill2SubCondition, v => Config.Skill2SubCondition = v);
                            break;
                    }
                }

                private MuHelperConfig Config => _sub.Config;

                private static string PathOf(int kind) => kind switch
                {
                    SubRecovery => "mcHeal",
                    SubParty => "mcParty",
                    SubSkill1 => "mcSkill1",
                    _ => "mcSkill2",
                };

                private void Check(string path, string caption, Func<bool>? get, Action<bool>? set)
                {
                    GfxWindowButton button = AddButton(path, caption, null);
                    if (get == null || set == null)
                    {
                        // An option of the later seasons the helper data of this server does not hold.
                        button.Enabled = false;
                        return;
                    }

                    button.OnClick = () => set(!get());
                    _checks.Add((button, get));
                }

                /// <summary>The ten steps of a life level: a click on a step sets 10 to 100 percent.</summary>
                private void Ratio(string group, string head, Func<int> get, Action<int> set)
                {
                    SetText(group + ".tfHead.textField", head);
                    for (int i = 1; i <= Steps; i++)
                    {
                        int percent = i * 10;
                        AddButton(group + ".mcRatio.button" + i, null, () => set(percent));
                    }

                    _ratios.Add((group, get));
                }

                private void BuildRecovery()
                {
                    SetText("tfTitle.textField", "Auto Recovery");
                    Ratio("mcAutoPotion", "Potion", () => Config.PotionThreshold, v => Config.PotionThreshold = v);
                    Ratio("mcAutoHeal", "Auto Heal", () => Config.HealThreshold, v => Config.HealThreshold = v);
                    Ratio("mcDrainLife", "Drain Life", () => Config.DrainLifeThreshold, v => Config.DrainLifeThreshold = v);
                }

                private void BuildParty()
                {
                    SetText("tfTitle.textField", "Party");
                    SetText("tfBuff.textField", "Buff Support");
                    Check("cbBuff", "Buff Duration", () => Config.BuffDurationForParty, v => Config.BuffDurationForParty = v);
                    SetText("tfBuffInterval.textField", "Casting Interval");
                    SetText("tfBuffTimeUnit.textField", "sec");
                    Check("cbBuffRange", "Buff Range", null, null);
                    for (int i = 1; i <= 8; i++)
                        AddButton("mcBuffRange.btnArea" + i, i.ToString(), null).Enabled = false;

                    Ratio("mcHeal", "Heal Support", () => Config.HealPartyThreshold, v => Config.HealPartyThreshold = v);
                    Check("mcHeal.cbHealFirst", "Auto Heal", () => Config.AutoHealParty, v => Config.AutoHealParty = v);
                    Hide("mcHeal.btnSupportPartyMenu");
                }

                private void BuildSkill(string title, Func<bool> timer, Action<bool> setTimer, Func<bool> condition,
                    Action<bool> setCondition, Func<bool> attacking, Action<bool> setAttacking, Func<int> count, Action<int> setCount)
                {
                    SetText("tfTitle.textField", title);

                    // Delay and condition exclude each other, as in the game.
                    Check("cbDelayCondition", "Delay", timer, v =>
                    {
                        setTimer(v);
                        if (v)
                            setCondition(false);
                    });
                    SetText("tfAttack_Delay.textField", "sec");
                    Check("cbMonsterCondition", "Condition", condition, v =>
                    {
                        setCondition(v);
                        if (v)
                            setTimer(false);
                    });

                    SetText("tfHead1.textField", "Pre-con");
                    Radio("rbInTheRange", "Hunting Range", () => !attacking(), () => setAttacking(false));
                    Radio("rbHitMe", "Attacking Me", attacking, () => setAttacking(true));

                    SetText("tfHead2.textField", "Sub-con");
                    string[] names = { "rbTwoMonsters", "rbThreeMonsters", "rbFourMonsters", "rbFiveMonsters" };
                    for (int i = 0; i < names.Length; i++)
                    {
                        int index = i;
                        Radio(names[i], (i + 2) + " or more", () => count() == index, () => setCount(index));
                    }

                    Check("cbExplosionCondition", "Explosion", null, null);
                    Radio("rbInstantExplosion", "Instant", () => false, null).Enabled = false;
                    Radio("rbDelayExplosion", null, () => false, null).Enabled = false;
                    SetText("tiExplosionDelay.textField", null);
                }

                private GfxWindowButton Radio(string path, string? caption, Func<bool> get, Action? set)
                {
                    GfxWindowButton button = AddButton(path, caption, set);
                    _checks.Add((button, get));
                    _radios.Add(button);
                    return button;
                }

                public override void Update(GameTime gameTime)
                {
                    foreach ((GfxWindowButton button, Func<bool> value) in _checks)
                        button.Selected = value();
                    base.Update(gameTime);
                }

                protected override void OnBeforeDraw()
                {
                    if (Window == null)
                        return;

                    if (_sub._kind == SubRecovery)
                    {
                        // Heal belongs to the elf and drain life to the summoner; they share one place of the window.
                        CharacterClassNumber @class = State?.Class ?? CharacterClassNumber.DarkWizard;
                        Show("mcAutoHeal", IsElf(@class));
                        Show("mcDrainLife", IsSummoner(@class));
                    }

                    foreach ((string group, Func<int> value) in _ratios)
                    {
                        int percent = Math.Clamp(value() / 10, 0, Steps) * 10;
                        // The bar of the file has one drawing every five frames: none, then one to ten steps lit.
                        Resolve(group + ".mcRatio.statusIndicator")?.GotoFrame(percent / 2);
                        if (Resolve(group + ".tfMent.textField") is { } text)
                            text.Text = "HP Status " + percent + "%";
                    }
                }

                private void Show(string path, bool visible)
                {
                    if (Resolve(path) is { } node)
                        node.Visible = visible;
                }

                public override void Draw(GameTime gameTime)
                {
                    base.Draw(gameTime);
                    if (Status != GameControlStatus.Ready || !Visible || Window == null || _radios.Count == 0)
                        return;

                    SpriteBatch spriteBatch = GraphicsManager.Instance.Sprite;
                    using var scope = new SpriteBatchScope(spriteBatch, SpriteSortMode.Deferred, BlendState.AlphaBlend,
                        SamplerState.LinearClamp, transform: UiScaler.SpriteTransform);
                    foreach (GfxWindowButton radio in _radios)
                    {
                        if (radio.Node != null)
                            GfxRadioMark.Draw(spriteBatch, radio.Node, StageTransform, radio.Selected, Alpha * (radio.Enabled ? 1f : 0.45f));
                    }
                }
            }
        }

        private static bool IsElf(CharacterClassNumber @class) =>
            @class is CharacterClassNumber.FairyElf or CharacterClassNumber.MuseElf or CharacterClassNumber.HighElf;

        private static bool IsSummoner(CharacterClassNumber @class) =>
            @class is CharacterClassNumber.Summoner or CharacterClassNumber.BloodySummoner or CharacterClassNumber.DimensionMaster;

        /// <summary>The four small windows; the scene adds them beside the main one.</summary>
        public IReadOnlyList<SubWindow> SubWindows => _subWindows;

        private void OpenSub(int kind)
        {
            bool reopen = !_subWindows[kind].Visible;
            ClosePicker();
            CloseSubs(true);
            if (reopen)
                _subWindows[kind].Open();
        }

        private void CloseSubs(bool keep)
        {
            foreach (SubWindow sub in _subWindows)
                sub.Close(keep);
        }
    }
}

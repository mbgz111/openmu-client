#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Game.Skills;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>
    /// The game's own main bar: the layout and art of <c>Data/Interface/GFx/main</c> filled with the character's
    /// values. Slots, hotkeys and assignments are the ones of the HUD; only the drawing and the hit boxes differ.
    /// </summary>
    public sealed partial class ModernBottomHud
    {
        private const float OriginalScale = GfxMovie.InterfaceScale;
        private const int OriginalItemSlots = 4;
        private const int OriginalSkillsPerPage = 5;

        private static readonly string[] OriginalItemSlotNames = { "_itemSlotQ", "_itemSlotW", "_itemSlotE", "_itemSlotR" };
        private static readonly Keys[] OriginalItemKeys = { Keys.Q, Keys.W, Keys.E, Keys.R };

        // shop, character, inventory | quest, community, system
        private static readonly string[] OriginalButtonNames = { "_btIngameShop", "_btCharacterInfo", "_btInventory", "_btQuest", "_btCommunity", "_btSystem" };
        private static readonly string[] OriginalButtonKeys = { "X", "C", "I", "T", "F", "Esc" };
        private const int FriendsButton = 4;
        private static readonly string[] OriginalButtonHints = { "Shop", "Character", "Inventory", "Quest", "Friends", "System" };

        private GfxMovie? _original;
        private Task<GfxMovie?>? _originalLoad;
        private GfxMatrix _originalTransform = GfxMatrix.Identity;
        private bool _layoutOriginal;

        private readonly GfxNode?[] _originalButtons = new GfxNode?[6];
        private readonly Rectangle[] _originalButtonRects = new Rectangle[6];
        private readonly Rectangle[] _originalItemRects = new Rectangle[OriginalItemSlots];
        private readonly GfxNode?[] _originalItemSlots = new GfxNode?[OriginalItemSlots];
        private readonly GfxNode?[] _originalSkillSlots = new GfxNode?[OriginalSkillsPerPage * 2];
        private readonly GfxNode?[] _originalPageButtons = new GfxNode?[2];
        private readonly Rectangle[] _originalPageButtonRects = new Rectangle[2];
        private GfxNode? _originalSelected, _originalTooltip, _originalBackground;
        private int _originalSkillPage;
        private int _originalHoverButton = -1, _originalHoverPage = -1;
        private Texture2D? _hpGauge, _hpPoisonGauge, _mpGauge;

        /// <summary>True while the game's own main bar is the one drawn.</summary>
        public bool IsOriginalRenderer => UiThemeManager.CurrentId == UiThemeId.Original && _original != null;

        private int ItemSlotLimit => IsOriginalRenderer ? OriginalItemSlots : PotionSlotCount;

        private Rectangle ItemSlotRect(int index) =>
            IsOriginalRenderer
                ? (index >= 0 && index < OriginalItemSlots ? _originalItemRects[index] : Rectangle.Empty)
                : (index >= 0 && index < _slotRects.Length ? _slotRects[index] : Rectangle.Empty);

        private void EnsureOriginalMovie()
        {
            if (UiThemeManager.CurrentId != UiThemeId.Original || _original != null)
                return;

            _originalLoad ??= GfxMovie.LoadAsync("main");
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            GfxMovie movie = _originalLoad.Result;
            BindOriginal(movie);
            _original = movie;
        }

        private void BindOriginal(GfxMovie movie)
        {
            GfxNode? bar = movie.Find("mc");
            if (bar == null)
                return;

            // Parts the scripts of the file only show for a mount, a quest alarm or a tooltip.
            foreach (string hidden in new[] { "_Stamina", "_QuestAlarm", "mcRide", "mcGiantRide", "mcGiantRidePreview", "_tooltipMainButton", "mcExpBar._tooltipHit" })
            {
                if (bar.Find(hidden) is { } node)
                    node.Visible = false;
            }

            _originalBackground = bar.Find("_bg");
            _originalTooltip = bar.Find("_tooltipMainButton");
            for (int i = 0; i < OriginalButtonNames.Length; i++)
                _originalButtons[i] = bar.Find(OriginalButtonNames[i]);

            if (bar.Find("_HPbar._Gauges") is { } hp)
                hp.Painter = (context, _, world, alpha) => PaintGauge(context, world, alpha, IsPoisoned() ? _hpPoisonGauge ?? _hpGauge : _hpGauge, _displayHpPct);
            if (bar.Find("_MPbar._Gauges") is { } mp)
                mp.Painter = (context, _, world, alpha) => PaintGauge(context, world, alpha, _mpGauge, _displayMpPct);

            for (int i = 0; i < OriginalItemSlots; i++)
            {
                int slot = i;
                GfxNode? node = bar.Find("mcItemHotKey." + OriginalItemSlotNames[i]);
                _originalItemSlots[i] = node;
                if (node?.Find("_icon") is { } icon)
                    icon.Painter = (context, _, world, alpha) => PaintItemIcon(context, world, alpha, slot);
            }

            for (int i = 0; i < _originalSkillSlots.Length; i++)
            {
                int slot = i;
                int page = i / OriginalSkillsPerPage;
                GfxNode? node = bar.Find($"mcSkillHotKey._page{page + 1}._slot{i}");
                _originalSkillSlots[i] = node;
                PrepareSkillSlot(node, () => _slotSkills[PotionSlotCount + slot]);
            }

            for (int page = 0; page < 2; page++)
                _originalPageButtons[page] = bar.Find($"mcSkillHotKey._page{page + 1}._btPageChange");

            _originalSelected = bar.Find("mcSkillHotKey._selectSlot");
            PrepareSkillSlot(_originalSelected, () => SelectedSkill);
        }

        private void PrepareSkillSlot(GfxNode? slot, Func<SkillEntryState?> skill)
        {
            if (slot == null)
                return;
            foreach (string hidden in new[] { "_mcIconDisabled", "_mcDelay", "_damageType", "_stamp" })
            {
                if (slot.Find(hidden) is { } node)
                    node.Visible = false;
            }

            if (slot.Find("_mcIcon") is { } icon)
                icon.Painter = (context, _, world, alpha) => PaintSkillIcon(context, world, alpha, skill());
        }

        private void RefreshOriginalLayout(Point virtualSize)
        {
            GfxMovie movie = _original!;
            int vw = virtualSize.X, vh = virtualSize.Y;

            // The bar art spans x -4..917 and ends at y 102 on its stage; it stands on the bottom edge, centred.
            Vector2 origin = UiScaler.SnapToPixel(new Vector2(vw * 0.5f - 456.5f * OriginalScale, vh - 102f * OriginalScale));
            _originalTransform = new GfxMatrix(OriginalScale, 0f, 0f, OriginalScale, origin.X, origin.Y);

            _hpGauge = movie.ExportedTexture("guege_hp-nopack");
            _hpPoisonGauge = movie.ExportedTexture("guege_hp_green-nopack");
            _mpGauge = movie.ExportedTexture("guege_mp-nopack");

            GfxNode bar = movie.Find("mc")!;
            Rectangle Box(string path) => bar.Find(path) is { } node ? GfxMovie.BoundsOf(node, _originalTransform) : Rectangle.Empty;

            _bandRect = _originalBackground != null ? GfxMovie.BoundsOf(_originalBackground, _originalTransform) : Rectangle.Empty;
            // The wings of the frame are empty above the buttons: clicks there go to the world.
            _bandRect = new Rectangle(_bandRect.X, _bandRect.Y + _bandRect.Height * 2 / 5, _bandRect.Width, _bandRect.Height * 3 / 5);
            _panelRect = _bandRect;
            _hpOrbRect = _hpBarRect = _hpRingRect = Box("_HPbar");
            _mpOrbRect = _mpBarRect = _mpRingRect = Box("_MPbar");
            _sdBarRect = Box("_SDbar");
            _agBarRect = Box("_AGbar");
            _expBarRect = Box("mcExpBar");
            _leftTrayRect = _rightTrayRect = Rectangle.Empty;

            for (int i = 0; i < _originalButtons.Length; i++)
                _originalButtonRects[i] = _originalButtons[i] is { } node ? GfxMovie.BoundsOf(node, _originalTransform) : Rectangle.Empty;

            // The shared hit boxes: the buttons the HUD already knows (menu, character, inventory, friends)...
            _btnRects = new Rectangle[ButtonLabels.Length];
            _btnRects[0] = _originalButtonRects[5];
            _btnRects[1] = _originalButtonRects[1];
            _btnRects[2] = _originalButtonRects[2];
            _btnRects[5] = _originalButtonRects[4];

            // ...and the ten skill slots; the four item slots have their own boxes.
            _slotRects = new Rectangle[SlotCount];
            for (int i = 0; i < OriginalItemSlots; i++)
                _originalItemRects[i] = SlotBox(_originalItemSlots[i], 30f, 30f);
            RefreshOriginalSkillBoxes();

            int top = Math.Min(_hpOrbRect.Y, _bandRect.Y) - 30;
            X = 0;
            Y = top;
            ControlSize = new Point(vw, vh - top);
            ViewSize = ControlSize;
        }

        private Rectangle SlotBox(GfxNode? slot, float width, float height)
        {
            if (slot == null)
                return Rectangle.Empty;
            GfxMatrix world = GfxMatrix.Multiply(_originalTransform, slot.StageMatrix());
            return GfxDrawContext.ScreenBox(world, new GfxRect(0f, 0f, width, height));
        }

        private void RefreshOriginalSkillBoxes()
        {
            for (int i = 0; i < _originalSkillSlots.Length; i++)
            {
                bool shown = i / OriginalSkillsPerPage == _originalSkillPage;
                _slotRects[PotionSlotCount + i] = shown ? SlotBox(_originalSkillSlots[i], 26f, 36f) : Rectangle.Empty;
            }

            for (int page = 0; page < 2; page++)
            {
                _originalPageButtonRects[page] = page == _originalSkillPage && _originalPageButtons[page] is { } node
                    ? GfxMovie.BoundsOf(node, _originalTransform)
                    : Rectangle.Empty;
            }
        }

        private void SetOriginalSkillPage(int page)
        {
            page = Math.Clamp(page, 0, 1);
            if (page == _originalSkillPage)
                return;
            _originalSkillPage = page;
            RefreshOriginalSkillBoxes();
        }

        private void UpdateOriginal()
        {
            var mouse = MuGame.Instance.UiMouseState;
            Point pointer = PointerForHitTest(mouse.Position);
            bool pressed = mouse.LeftButton == ButtonState.Pressed;

            // Unread letters: the friends button of the bar blinks, as the game's own bar tells of new mail.
            bool mail = (MuGame.Network?.GetFriendManager()?.UnreadLetterCount ?? 0) > 0;
            bool mailLit = mail && Environment.TickCount64 / 500 % 2 == 0;

            _originalHoverButton = -1;
            for (int i = 0; i < _originalButtonRects.Length; i++)
            {
                bool over = _originalButtonRects[i].Contains(pointer);
                if (over)
                    _originalHoverButton = i;
                bool lit = over || (i == FriendsButton && mailLit);
                _originalButtons[i]?.GotoLabel(lit ? (over && pressed ? "down" : "over") : "up");
            }

            _originalHoverPage = -1;
            for (int page = 0; page < 2; page++)
            {
                bool over = _originalPageButtonRects[page].Contains(pointer);
                if (over)
                    _originalHoverPage = page;
                _originalPageButtons[page]?.GotoLabel(over ? (pressed ? "down" : "over") : "up");
            }

            // The row of slots follows the selected skill: keys 6-0 are on the second page.
            var keyboard = MuGame.Instance.Keyboard;
            var previous = MuGame.Instance.PrevKeyboard;
            if (Scene?.IsTextInputActive != true)
            {
                for (int i = PotionSlotCount; i < SlotCount; i++)
                {
                    if (keyboard.IsKeyDown(SlotKeys[i]) && !previous.IsKeyDown(SlotKeys[i]))
                        SetOriginalSkillPage((i - PotionSlotCount) / OriginalSkillsPerPage);
                }

                if (keyboard.IsKeyDown(Keys.R) && !previous.IsKeyDown(Keys.R))
                    ConsumePotionInSlot(3);
            }
        }

        /// <summary>Clicks on the parts only the original bar has. Returns true when the click was used.</summary>
        private bool OnOriginalClick(Point mouse)
        {
            for (int i = 0; i < OriginalItemSlots; i++)
            {
                if (_originalItemRects[i].Contains(mouse))
                {
                    OpenPotionPicker(i);
                    return true;
                }
            }

            for (int page = 0; page < 2; page++)
            {
                if (_originalPageButtonRects[page].Contains(mouse))
                {
                    SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                    SetOriginalSkillPage(1 - _originalSkillPage);
                    return true;
                }
            }

            if (MuGame.Instance?.ActiveScene is Scenes.GameScene scene)
            {
                if (_originalButtonRects[0].Contains(mouse))
                {
                    SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                    scene.CashShopWindow?.ToggleShop();
                    return true;
                }

                if (_originalButtonRects[3].Contains(mouse))
                {
                    SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                    scene.QuestJournal?.Toggle();
                    return true;
                }
            }

            return false;
        }

        private bool IsOverOriginalFrame(Point p) =>
            _bandRect.Contains(p) || InCircle(_hpOrbRect, p) || InCircle(_mpOrbRect, p) || _expBarRect.Contains(p);

        private void DrawOriginal(SpriteBatch sb)
        {
            GfxMovie movie = _original!;
            GfxNode? bar = movie.Find("mc");
            if (bar == null)
                return;

            SetText(bar, "_textHP", _state.MaximumHealth > 0 ? $"{_state.CurrentHealth}/{_state.MaximumHealth}" : null);
            SetText(bar, "_textMP", _state.MaximumMana > 0 ? $"{_state.CurrentMana}/{_state.MaximumMana}" : null);
            SetBar(bar, "_SDbar", _displaySdPct, _state.MaximumShield > 0 ? $"{_state.CurrentShield} / {_state.MaximumShield}" : null);
            SetBar(bar, "_AGbar", _displayAgPct, _state.MaximumAbility > 0 ? $"{_state.CurrentAbility} / {_state.MaximumAbility}" : null);
            ApplyExperience(bar);

            for (int i = 0; i < OriginalItemSlots; i++)
                ApplyItemCount(_originalItemSlots[i], i);

            for (int i = 0; i < _originalSkillSlots.Length; i++)
            {
                if (_originalSkillSlots[i]?.Find("_select") is { } select)
                    select.Visible = PotionSlotCount + i == _activeSkillSlot;
            }

            if (bar.Find("mcSkillHotKey._page1") is { } page1)
                page1.Visible = _originalSkillPage == 0;
            if (bar.Find("mcSkillHotKey._page2") is { } page2)
                page2.Visible = _originalSkillPage == 1;

            ApplyTooltip();
            movie.Draw(sb, _originalTransform, Alpha);
        }

        /// <summary>The game's skill box over the skill slot under the pointer.</summary>
        private void DrawOriginalSkillTip(SpriteBatch sb)
        {
            if (_hoveredSlot < PotionSlotCount || _hoveredSlot >= _slotSkills.Length || _skillPanel.Visible)
                return;
            if (_slotSkills[_hoveredSlot] is { } skill)
                Skills.OriginalSkillTip.Draw(sb, skill, SlotKeyLabels[_hoveredSlot], _slotRects[_hoveredSlot], above: true);
        }

        private bool IsPoisoned() =>
            MuGame.Network?.GetBuffManager()?.HasBuff(_state.Id, BuffEffectId.Poison) == true;

        private static void SetText(GfxNode parent, string path, string? text)
        {
            if (parent.Find(path) is { } node)
                node.Text = text;
        }

        private static void SetBar(GfxNode parent, string path, float fraction, string? text)
        {
            if (parent.Find(path) is not { } bar)
                return;
            if (bar.Find("mcValue") is { } value)
            {
                value.Visible = fraction > 0.001f;
                value.SetScale(Math.Clamp(fraction, 0f, 1f), 1f);
            }

            if (bar.Find("txtValue") is { } label)
                label.Text = text;
        }

        private void ApplyExperience(GfxNode bar)
        {
            if (bar.Find("mcExpBar") is not { } exp)
                return;

            bool master = _state.MasterLevel > 0;
            double fraction = master
                ? (_state.MasterExperienceForNextLevel > 0 ? Math.Clamp(_state.MasterExperience / (double)_state.MasterExperienceForNextLevel, 0.0, 1.0) : 0.0)
                : ExperiencePercent() / 100.0;

            // The bar shows one tenth of the level at a time; the number at its right end says which.
            double tenths = Math.Min(fraction * 10.0, 9.9999);
            int line = (int)Math.Floor(tenths);
            float inLine = (float)(tenths - line);

            ShowExpBar(exp, "_Expbar", !master, inLine);
            ShowExpBar(exp, "_MasterExpbar", master, inLine);
            ShowExpBar(exp, "_4thExpbar", false, 0f);
            ShowExpBar(exp, "_5thExpbar", false, 0f);

            SetText(exp, "tfCurrentEXP", (master ? _state.MasterExperience : _state.Experience).ToString());
            SetText(exp, "tfNeedEXP", (master ? _state.MasterExperienceForNextLevel : _state.ExperienceForNextLevel).ToString());
            SetText(exp, "tfEXPLineNum", line.ToString());
            SetText(exp, "tfEXPplusNum", ((int)Math.Floor(fraction * 100.0)).ToString());
            foreach (GfxNode child in exp.Children)
            {
                // The unnamed text field between the two numbers.
                if (child.Name == null && child.Character is GfxEditText)
                    child.Text = "/";
            }
        }

        private static void ShowExpBar(GfxNode exp, string name, bool visible, float fraction)
        {
            if (exp.Find(name) is not { } bar)
                return;
            bar.Visible = visible;
            if (!visible || bar.Find("mcValue") is not { } value)
                return;

            // The fill is a narrow strip stretched to the full width of the bar by the file itself.
            if (value.Tag is not float full)
            {
                full = value.Matrix.A;
                value.Tag = full;
            }

            value.Visible = fraction > 0.0005f;
            value.SetScale(full * Math.Clamp(fraction, 0f, 1f), 1f);
        }

        private void ApplyItemCount(GfxNode? slot, int index)
        {
            if (slot?.Find("_imgCount") is not { } digits)
                return;

            var assignment = _potionAssignments[index];
            int count = assignment.HasValue ? Math.Min(9999, CountPotionInInventory(assignment.Value.Group, assignment.Value.Id)) : 0;
            digits.Visible = assignment.HasValue && count > 0;
            if (!digits.Visible)
                return;

            ShowDigit(digits, "_n1000", count >= 1000, count / 1000 % 10);
            ShowDigit(digits, "_n100", count >= 100, count / 100 % 10);
            ShowDigit(digits, "_n10", count >= 10, count / 10 % 10);
            ShowDigit(digits, "_n1", true, count % 10);
        }

        private static void ShowDigit(GfxNode digits, string name, bool visible, int digit)
        {
            if (digits.Find(name) is not { } node)
                return;
            node.Visible = visible;
            if (visible)
                node.GotoFrame(digit);
        }

        private void ApplyTooltip()
        {
            if (_originalTooltip == null)
                return;

            int hover = _potionPickerOpen ? -1 : _originalHoverButton;
            _originalTooltip.Visible = hover >= 0 && _originalButtons[hover] != null;
            if (!_originalTooltip.Visible)
                return;

            // The file keeps the tooltip above the first button; the same offset is used for the others.
            GfxNode button = _originalButtons[hover]!;
            GfxNode first = _originalButtons[0] ?? button;
            if (_originalTooltip.Tag is not Vector2 offset)
            {
                offset = new Vector2(_originalTooltip.X - first.X, _originalTooltip.Y - first.Y);
                _originalTooltip.Tag = offset;
            }

            float x = Math.Min(button.X + offset.X, 921f - 92f);
            _originalTooltip.MoveTo(x, button.Y + offset.Y);
            SetText(_originalTooltip, "txtKey", OriginalButtonKeys[hover]);
            SetText(_originalTooltip, "textField", OriginalButtonHints[hover]);
        }

        private static void PaintGauge(GfxDrawContext context, in GfxMatrix world, float alpha, Texture2D? texture, float fraction)
        {
            if (texture == null)
                return;
            fraction = Math.Clamp(fraction, 0f, 1f);
            if (fraction <= 0.001f)
                return;

            // The liquid drains from the top: the lower part of the picture stays in place.
            const float size = 89f;
            int top = (int)MathF.Round(texture.Height * (1f - fraction));
            var source = new Rectangle(0, top, texture.Width, texture.Height - top);
            context.DrawTexture(texture, world, new GfxRect(0f, size * top / texture.Height, size, size), source,
                new Color(255, 255, 255, (int)(255f * alpha)), straightAlpha: true);
        }

        private void PaintItemIcon(GfxDrawContext context, in GfxMatrix world, float alpha, int slot)
        {
            var assignment = _potionAssignments[slot];
            if (!assignment.HasValue)
                return;

            ItemDefinition? definition = ItemDatabase.GetItemDefinition(assignment.Value.Group, (short)assignment.Value.Id);
            Texture2D? texture = ResolveItemIcon(definition);
            if (texture == null)
                return;

            // Like the game: an assigned item is shown only while the inventory holds one.
            if (CountPotionInInventory(assignment.Value.Group, assignment.Value.Id) <= 0)
                return;
            context.DrawTexture(texture, world, new GfxRect(0f, 0f, 20f, 20f), null, Color.White * alpha, straightAlpha: false);
        }

        /// <summary>
        /// The list of items that can go on an item key, in the game's own tooltip box: the bar file has no part
        /// for it (the game binds an item with the key pressed over it in the inventory).
        /// </summary>
        private void DrawOriginalPotionPicker(SpriteBatch sb, Texture2D pixel)
        {
            const float textSize = 12f * OriginalScale * 0.86f;
            GfxTooltip.DrawFrame(sb, _potionPickerRect);
            for (int i = 0; i < _potionCandidates.Count; i++)
            {
                PotionCandidate candidate = _potionCandidates[i];
                Rectangle row = _potionPickerItemRects[i];
                bool hovered = i == _hoveredPotionCandidate;
                if (hovered)
                    sb.Draw(pixel, row, new Color(255, 204, 102) * 0.18f);

                int iconSize = Math.Min(row.Height - 4, 22);
                var icon = new Rectangle(row.X + 2, row.Y + (row.Height - iconSize) / 2, iconSize, iconSize);
                if (ResolveItemIcon(ItemDatabase.GetItemDefinition(candidate.Group, (short)candidate.Id)) is { } texture)
                    sb.Draw(texture, icon, Color.White);

                float y = row.Y + (row.Height - PlayerShopUi.Measure("A", textSize).Y) / 2f;
                string count = "x" + candidate.Count;
                float countWidth = PlayerShopUi.Measure(count, textSize).X;
                string name = PlayerShopUi.Ellipsize(candidate.Name, textSize, row.Right - icon.Right - 14 - countWidth);
                PlayerShopUi.DrawText(sb, name, new Vector2(icon.Right + 5, y), hovered ? new Color(255, 204, 102) : new Color(230, 230, 230), textSize);
                PlayerShopUi.DrawText(sb, count, new Vector2(row.Right - countWidth - 2, y), new Color(171, 171, 171), textSize);
            }
        }

        private void PaintSkillIcon(GfxDrawContext context, in GfxMatrix world, float alpha, SkillEntryState? skill)
        {
            if (skill == null)
                return;

            var definition = SkillDatabase.GetSkillDefinition(skill.SkillId);
            if (!SkillIconAtlas.TryResolve(skill.SkillId, definition, out var frame))
                return;

            bool unusable = !SkillManager.MeetsDemandConditions(skill.SkillId);
            Texture2D? texture = SkillIconRenderer.GetIconTexture(frame.TexturePath, unusable, out Color tint);
            if (texture == null)
                return;

            // The icon holder of the file is one skill icon (20x28) large.
            var box = new GfxRect(0f, 0f, SkillIconAtlas.IconWidth, SkillIconAtlas.IconHeight);
            context.DrawTexture(texture, world, box, frame.SourceRectangle, tint * alpha, straightAlpha: false);

            double now = MuGame.Instance?.GameTime?.TotalGameTime.TotalMilliseconds ?? Environment.TickCount64;
            float cooldown = SkillCooldownTracker.GetCooldownRatio(skill.SkillId, now);
            if (cooldown > 0f)
                context.FillBox(world, new GfxRect(0f, 0f, box.Right, box.Bottom * Math.Clamp(cooldown, 0f, 1f)), new Color(0, 0, 0, 170) * alpha);
        }
    }
}

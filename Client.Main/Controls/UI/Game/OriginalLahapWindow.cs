#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own jewel window of Lahap (Original interface): <c>mcMixStone</c> of
    /// <c>Data/Interface/GFx/MixStone</c>. Four pages share the place: the choice between combining and
    /// dismantling, the jewel to combine, how many of it, and the list of packs to dismantle.
    /// </summary>
    internal sealed class OriginalLahapWindow : GfxWindowControl
    {
        private const string MovieName = "MixStone";

        private const string PageSelect = "mcSelectMenu", PageJewel = "mcMixAttach", PageCount = "mcMixUnit", PageDismantle = "mcMixDetach";
        private static readonly string[] Pages = { PageSelect, PageJewel, PageCount, PageDismantle };

        // The list of packs: an area of text of the file, shown at its real size.
        private const int ListRows = 5;
        private const float ListX = 18f, ListY = 81f, ListWidth = 254f, ListLine = 16f;
        private const float BarHeight = 83f, ArrowHeight = 14f, ThumbArtHeight = 41f, TrackArtHeight = 40f;

        private static readonly Color HoverFill = new Color(255, 255, 255) * 0.08f;
        private static readonly Color SelectedFill = new Color(255, 192, 0) * 0.16f;

        private static bool? _available;

        private readonly LahapJewelMixControl _owner;
        private readonly GfxWindowButton[] _jewels = new GfxWindowButton[10];
        private readonly GfxWindowButton[] _counts = new GfxWindowButton[3];
        private readonly GfxWindowButton _dismantle;

        private string _page = PageSelect;
        private int _jewel;
        private int _scroll;
        private byte _selectedSlot = 0xFF;
        private int _hoveredRow = -1;

        public OriginalLahapWindow(LahapJewelMixControl owner)
            // The pages are 309 wide; the two long ones are 410 high.
            : base(MovieName, "g_mcMixStone.mcMixStone", new Point(309, 410))
        {
            _owner = owner;
            Visible = false;

            AddButton(PageSelect + ".mcSelectBtns.btnSelectAttach", Text(1801, "Jewel combination"), () => Go(PageJewel));
            AddButton(PageSelect + ".mcSelectBtns.btnSelectDetach", Text(1800, "Dismantle jewel"), () => Go(PageDismantle));
            AddButton(PageSelect + ".btnSelectClose", "Close", owner.CloseWindow);
            Hide(PageSelect + ".mcSelectBtns.btnMixAttScalp");

            for (int i = 0; i < _jewels.Length; i++)
            {
                int row = i;
                _jewels[i] = AddButton(PageJewel + ".btnAttach" + (i + 1), ShortName(row), () => { _jewel = row; Go(PageCount); });
                _jewels[i].Visible = i < LahapJewelMixControl.JewelCount;
            }

            AddButton(PageJewel + ".btnAttachClose", "Close", () => Go(PageSelect));

            for (int i = 0; i < _counts.Length; i++)
            {
                int button = i;
                _counts[i] = AddButton(PageCount + ".btnUnit" + (i + 1), "x " + (i + 1) * 10, () => AskCombine(button));
            }

            AddButton(PageCount + ".btnUnitClose", "Close", () => Go(PageJewel));

            _dismantle = AddButton(PageDismantle + ".btnDetachRun", "Dismantle", AskDismantle);
            AddButton(PageDismantle + ".btnDetachClose", "Close", () => Go(PageSelect));
            AddButton(PageDismantle + ".sbList.upArrow", null, () => _scroll--);
            AddButton(PageDismantle + ".sbList.downArrow", null, () => _scroll++);
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        public void Open()
        {
            _page = PageSelect;
            _scroll = 0;
            _selectedSlot = 0xFF;
            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, (screen.X - DisplaySize.X) / 2);
            Y = Math.Max(0, (screen.Y - DisplaySize.Y) / 2);
            Visible = true;
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
        }

        private static string Text(int key, string fallback)
        {
            string text = GlobalText.Get(key);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        private static string Format(int key, string fallback, params object[] args)
        {
            // The texts of the game are C format strings.
            string text = Text(key, fallback);
            int next = 0;
            var result = new System.Text.StringBuilder(text.Length + 16);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '%' && i + 1 < text.Length && (text[i + 1] == 'd' || text[i + 1] == 's') && next < args.Length)
                {
                    result.Append(Convert.ToString(args[next++], CultureInfo.InvariantCulture));
                    i++;
                }
                else
                {
                    result.Append(text[i]);
                }
            }

            return result.ToString();
        }

        private static string Zen(uint value) => value.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>The buttons of the file are narrow: "Jewel of Bless" shows as "Bless".</summary>
        private static string ShortName(int row)
        {
            if (row >= LahapJewelMixControl.JewelCount)
                return string.Empty;
            string name = LahapJewelMixControl.JewelName(row);
            if (name.StartsWith("Jewel of ", StringComparison.Ordinal)) name = name["Jewel of ".Length..];
            if (name.EndsWith(" Stone", StringComparison.Ordinal)) name = name[..^" Stone".Length];
            return name;
        }

        private void Go(string page)
        {
            _page = page;
            _scroll = 0;
            _selectedSlot = 0xFF;
        }

        // ─────────────────────────────── Requests ───────────────────────────────

        private void AskCombine(int button)
        {
            int row = _jewel;
            if (!_owner.CanCombine(row, button))
                return;

            int count = (button + 1) * 10;
            RequestDialog.Show(
                Format(1809, "Are you sure to combine %s x %d?", LahapJewelMixControl.JewelName(row), count) + "\n" +
                Format(1810, "Combination cost: %d zen", Zen(LahapJewelMixControl.CombineFee(button))),
                onAccept: () => _owner.Combine(row, button));
        }

        private void AskDismantle()
        {
            if (FindSelected() is not { } pack)
                return;

            if (_owner.Zen < LahapJewelMixControl.DismantleFee)
            {
                RequestDialog.ShowInfo(Text(1811, "Zen is insufficient."));
                return;
            }

            // The server takes the fee before it looks at the free room: do not ask without it.
            if (_owner.FreeSlots < pack.Pieces)
            {
                RequestDialog.ShowInfo(Text(1815, "Inventory space is insufficient."));
                return;
            }

            RequestDialog.Show(
                Format(1813, "Are you sure to disband %s %d?", LahapJewelMixControl.JewelName(pack.Row), pack.Pieces) + "\n" +
                Format(1814, "Dissolving cost: %d zen", Zen(LahapJewelMixControl.DismantleFee)),
                onAccept: () => _owner.Dismantle(pack.Row, pack.Slot));
        }

        private (int Row, byte Slot, int Pieces)? FindSelected()
        {
            foreach (var pack in _owner.PackList)
            {
                if (pack.Slot == _selectedSlot)
                    return pack;
            }

            return null;
        }

        // ─────────────────────────────── Frame ───────────────────────────────

        protected override void OnLoaded()
        {
            if (Window == null)
                return;

            // Areas of text the file stretches or squeezes: shown at their real size, with the lines wrapped.
            foreach (string area in new[] { PageSelect + ".taSelectMent", PageJewel + ".taAttachMent" })
            {
                if (Resolve(area) is not { } node)
                    continue;
                node.SetScale(1f, 1f);
                if (node.Find("textField") is { } text)
                    text.TextWrap = true;
            }

            if (Resolve(PageDismantle + ".scrollList") is { } list)
            {
                list.SetScale(1f, 1f);
                list.Painter = PaintListBands;
                if (list.Find("textField") is { } lines)
                {
                    // The field is squeezed as well, and holds several lines: not a caption to shrink into it.
                    lines.SetScale(1f, 1f);
                    lines.TextWrap = true;
                }
            }

            // The bar of the file is squeezed to the height of its list; its scripts straighten it.
            if (Resolve(PageDismantle + ".sbList") is { } bar)
            {
                bar.SetScale(1f, 1f);
                bar.Find("downArrow")?.MoveTo(0f, BarHeight - ArrowHeight);
                if (bar.Find("track") is { } track)
                    track.SetScale(1f, (BarHeight - 2f * ArrowHeight + 6f) / TrackArtHeight);
            }
        }

        private void PaintListBands(GfxDrawContext context, GfxNode node, GfxMatrix world, float alpha)
        {
            var packs = _owner.PackList;
            for (int i = 0; i < ListRows && _scroll + i < packs.Count; i++)
            {
                bool selected = packs[_scroll + i].Slot == _selectedSlot;
                if (!selected && i != _hoveredRow)
                    continue;
                float x = ListX - node.X, y = ListY - node.Y + ListLine * i;
                context.FillBox(world, new GfxRect(x, y, x + ListWidth, y + ListLine - 1f), (selected ? SelectedFill : HoverFill) * alpha);
            }
        }

        /// <summary>Row of the pack list under the pointer, or -1.</summary>
        private int RowAt(Point pointer)
        {
            const float scale = GfxMovie.InterfaceScale;
            float x = (pointer.X - DisplayRectangle.X) / scale, y = (pointer.Y - DisplayRectangle.Y) / scale;
            if (x < ListX || x >= ListX + ListWidth || y < ListY)
                return -1;
            int row = (int)((y - ListY) / ListLine);
            return row < ListRows && _scroll + row < _owner.PackList.Count ? row : -1;
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                // The conversation ended (the hero walked away): the server ignores what the window would ask.
                if (MuGame.Network?.GetCharacterService()?.IsNpcDialogOpen != true)
                {
                    Visible = false;
                    return;
                }

                if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                {
                    Scene?.ConsumeKeyboardEscape();
                    _owner.CloseWindow();
                    return;
                }

                _owner.RefreshIfDirty();
                Refresh();
            }

            base.Update(gameTime);
        }

        private void Refresh()
        {
            var packs = _owner.PackList;
            if (_page == PageDismantle)
            {
                var mouse = MuGame.Instance.UiMouseState;
                var previous = MuGame.Instance.PrevUiMouseState;
                Point pointer = InputEnabled ? PointerForHitTest(mouse.Position) : new Point(-100000, -100000);

                int wheel = Math.Sign(mouse.ScrollWheelValue - previous.ScrollWheelValue);
                if (wheel != 0 && DisplayRectangle.Contains(pointer))
                    _scroll -= wheel;
                _scroll = Math.Clamp(_scroll, 0, Math.Max(0, packs.Count - ListRows));

                _hoveredRow = RowAt(pointer);
                if (_hoveredRow >= 0 && mouse.LeftButton == ButtonState.Pressed && previous.LeftButton == ButtonState.Released)
                {
                    _selectedSlot = packs[_scroll + _hoveredRow].Slot;
                    PlayClickSound();
                }

                if (FindSelected() == null)
                    _selectedSlot = 0xFF;
            }
            else
            {
                _hoveredRow = -1;
            }

            _dismantle.Enabled = _selectedSlot != 0xFF;
            for (int i = 0; i < _counts.Length; i++)
                _counts[i].Enabled = _owner.CanCombine(_jewel, i);

            string combine = Text(1801, "Jewel combination"), dismantle = Text(1800, "Dismantle jewel");
            SetText(PageSelect + ".tfSelectTitle.textField", "Lahap");
            SetText(PageSelect + ".taSelectMent.textField", Text(1803, "Can combine or dismantle the") + " jewels.");

            SetText(PageJewel + ".tfAttachTitle.textField", combine);
            SetText(PageJewel + ".taAttachMent.textField", Text(1804, "Select the jewel to combine"));

            string jewel = LahapJewelMixControl.JewelName(_jewel);
            SetText(PageCount + ".tfUnitTitle.textField", combine);
            SetText(PageCount + ".tfUnitMent.textField", jewel + " x " + _owner.Singles(_jewel));
            for (int i = 0; i < _counts.Length; i++)
            {
                SetText(PageCount + ".tfUnitMent" + (i + 1) + ".textField",
                    Format(1808, "Combine %d (%d zen is required)", (i + 1) * 10, Zen(LahapJewelMixControl.CombineFee(i))));
            }

            SetText(PageDismantle + ".tfDetachTitle.textField", dismantle);
            var lines = new List<string>(ListRows);
            for (int i = 0; i < ListRows && _scroll + i < packs.Count; i++)
            {
                var pack = packs[_scroll + i];
                lines.Add(LahapJewelMixControl.JewelName(pack.Row) + " x " + pack.Pieces);
            }

            SetText(PageDismantle + ".scrollList.textField", string.Join("\n", lines));
        }

        protected override void OnBeforeDraw()
        {
            if (Window == null)
                return;

            foreach (string page in Pages)
            {
                if (Resolve(page) is { } node)
                    node.Visible = page == _page;
            }

            if (_page != PageDismantle || Resolve(PageDismantle) is not { } panel)
                return;

            // The line above the list has no name in the file.
            foreach (var child in panel.Children)
            {
                if (string.IsNullOrEmpty(child.Name) && Math.Abs(child.Y - 54f) < 1f && child.Find("textField") is { } text)
                    text.Text = Text(1822, "After selecting press the 'Dismantle' button.");
            }

            int total = _owner.PackList.Count;
            if (panel.Find("sbList.thumb") is { } thumb)
            {
                thumb.Visible = total > ListRows;
                if (thumb.Visible)
                {
                    float track = BarHeight - 2f * ArrowHeight;
                    float height = Math.Clamp(track * ListRows / total, 12f, track);
                    thumb.SetScale(1f, height / ThumbArtHeight);
                    thumb.MoveTo(thumb.X, ArrowHeight + (track - height) * _scroll / Math.Max(1, total - ListRows));
                }
            }
        }
    }
}

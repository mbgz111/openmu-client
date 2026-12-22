#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets.ServerToClient;

namespace Client.Main.Controls.UI.Game.Trade
{
    /// <summary>
    /// The game's own trade window: frame, the two item grids, names, Zen rows and buttons of
    /// <c>Data/Interface/GFx/Trade</c>. The control keeps its layout units (one cell =
    /// <see cref="TRADE_SQUARE_WIDTH"/>); the window of the file, whose cells are 26 pixels, is enlarged to them and
    /// the whole control is then drawn at the interface scale.
    /// </summary>
    public partial class TradeControl
    {
        private const string OriginalMovieName = "Trade";
        private const float OriginalCell = 26f;

        /// <summary>Layout units per stage pixel.</summary>
        private const float OriginalUnits = TRADE_SQUARE_WIDTH / OriginalCell;

        private const float OriginalWindowScale = GfxMovie.InterfaceScale / OriginalUnits;

        // The frame art of the file is 327x639 stage pixels; its stage places it at (55, 32).
        private static int OriginalWidth => (int)MathF.Ceiling(327f * OriginalUnits);
        private static int OriginalHeight => (int)MathF.Ceiling(639f * OriginalUnits);

        private static bool? _originalAvailable;

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalWindow;

        /// <summary>True when the window is the game's own (Original interface and the file is in the game data).</summary>
        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        /// <summary>The window in layout units (it is drawn at <see cref="GameControl.Scale"/>).</summary>
        private Rectangle LayoutRectangle => new(DisplayRectangle.Location, ViewSize);

        /// <summary>A screen (virtual UI) position in the window's layout units.</summary>
        private Point ToLayout(Point screen)
        {
            Point origin = DisplayRectangle.Location;
            float scale = MathF.Max(Scale, 0.01f);
            return new Point(
                origin.X + (int)MathF.Floor((screen.X - origin.X) / scale),
                origin.Y + (int)MathF.Floor((screen.Y - origin.Y) / scale));
        }

        /// <summary>A rectangle in layout units on screen.</summary>
        private Rectangle ToScreen(Rectangle layout)
        {
            Point origin = DisplayRectangle.Location;
            float scale = Scale;
            return new Rectangle(
                origin.X + (int)MathF.Round((layout.X - origin.X) * scale),
                origin.Y + (int)MathF.Round((layout.Y - origin.Y) * scale),
                (int)MathF.Round(layout.Width * scale),
                (int)MathF.Round(layout.Height * scale));
        }

        private static Rectangle OriginalRect(float x, float y, float width, float height) => new(
            (int)MathF.Round(x * OriginalUnits),
            (int)MathF.Round(y * OriginalUnits),
            (int)MathF.Round(width * OriginalUnits),
            (int)MathF.Round(height * OriginalUnits));

        private void BuildOriginalLayout()
        {
            _headerRect = OriginalRect(10f, 25f, 258f, 48f);
            _closeButtonRect = OriginalRect(272f, 42f, 27f, 27f);

            Rectangle partner = OriginalRect(60f, 163f, 0f, 0f);
            _partnerGridRect = new Rectangle(partner.X, partner.Y, TRADE_COLUMNS * TRADE_SQUARE_WIDTH, TRADE_ROWS * TRADE_SQUARE_HEIGHT);
            _partnerGridFrameRect = OriginalRect(57f, 161f, 214f, 110f);
            Rectangle mine = OriginalRect(60f, 410f, 0f, 0f);
            _myGridRect = new Rectangle(mine.X, mine.Y, TRADE_COLUMNS * TRADE_SQUARE_WIDTH, TRADE_ROWS * TRADE_SQUARE_HEIGHT);
            _myGridFrameRect = OriginalRect(57f, 408f, 214f, 110f);

            _partnerInfoRect = OriginalRect(24f, 86f, 280f, 56f);
            _partnerMoneyRect = OriginalRect(70f, 293f, 150f, 24f);
            _dividerRect = OriginalRect(13f, 330f, 300f, 28f);
            _myInfoRect = OriginalRect(24f, 362f, 280f, 24f);

            // The Zen row and the button beside it both start typing the amount.
            _myMoneyInputRect = OriginalRect(70f, 537f, 218f, 30f);
            _tradeButtonRect = OriginalRect(126f, 581f, 75f, 35f);
        }

        /// <summary>The window opens where the stage of the file has it: on the left, below the top bar.</summary>
        private void PlaceOriginalWindow()
        {
            Align = ControlAlign.None;
            X = (int)MathF.Round(55f * GfxMovie.InterfaceScale);
            Y = (int)MathF.Round(32f * GfxMovie.InterfaceScale);
        }

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || !IsOriginal)
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            _originalMovie = _originalLoad.Result;
            _originalMovie.Find("g_mcTrade")?.MoveTo(0f, 0f);
            _originalWindow = _originalMovie.Find("g_mcTrade.mcTrade");
            if (_originalWindow == null)
                return;

            // The file tints these two boxes over a grid whose side has confirmed; the tint is drawn by the control.
            foreach (string name in new[] { "mcMyInvenBG", "mcOtherInvenBG" })
            {
                if (_originalWindow.Find(name) is { } box)
                    box.Visible = false;
            }
        }

        private void SetOriginalText(string path, string? text)
        {
            if (_originalWindow?.Find(path) is { } node)
                node.Text = text;
        }

        private void DrawOriginalFrame(SpriteBatch spriteBatch)
        {
            EnsureOriginalMovie();
            GfxMovie? movie = _originalMovie;
            GfxNode? window = _originalWindow;
            if (movie == null || window == null)
                return;

            bool pressed = MuGame.Instance.UiMouseState.LeftButton == ButtonState.Pressed;
            bool cooling = IsMyButtonCoolingDown;

            window.Find("btnClose")?.GotoLabel(_closeHovered ? (pressed ? "down" : "over") : "up");
            window.Find("btnInputZen")?.GotoLabel(IsMyTradeLocked ? "disabled" : _isMoneyInputActive ? "down"
                : _moneyInputHovered ? (pressed ? "down" : "over") : "up");
            // After the other side changes the offer the button waits a moment; once pressed it stays down.
            window.Find("btnTrade")?.GotoLabel(cooling ? "disabled" : IsMyTradeLocked ? "down"
                : _tradeButtonHovered ? (pressed ? "down" : "over") : "up");

            // A button that changes its frame gets a new caption field, so the captions are set on every draw.
            SetOriginalText("tfTitle.textField", "Trade");
            SetOriginalText("tfTradeOther.textField", "Name");
            SetOriginalText("tfTradeOtherValue.textField", _partnerName);
            SetOriginalText("tfGuild.textField", "Guild");
            SetOriginalText("tfGuildValue.textField", _partnerGuild);
            SetOriginalText("tfLevel.textField", "Level");
            SetOriginalText("tfLevelValue.textField", _partnerLevel > 0 ? _partnerLevel.ToString() : null);
            SetOriginalText("tfOtherZen.textField", OrnateItemUi.FormatZen(_partnerMoney));
            SetOriginalText("tfCaution.textField", "Caution");
            SetOriginalText("tfCautionText.textField", "Check the items before you accept.");
            SetOriginalText("tfMyName.textField", "Name");
            SetOriginalText("tfMyNameValue.textField", _characterState?.Name);
            SetOriginalText("tfMyZen.textField", _isMoneyInputActive
                ? (_moneyInputText.Length == 0 ? "0" : _moneyInputText) + (_moneyInputShowCursor ? "|" : string.Empty)
                : OrnateItemUi.FormatZen(_myMoney));
            SetOriginalText("btnInputZen.textField", "Zen");
            SetOriginalText("btnTrade.textField", IsMyTradeLocked ? "Cancel" : "Trade");
            SetOriginalText("btnDrag.textField", null);
            SetOriginalText("btnOtherZenInfo.textField", null);
            SetOriginalText("btnMyZenInfo.textField", null);

            SetOriginalText("tfMyConfirm.textField", null);
            SetOriginalText("tfOtherConfirm.textField", null);

            Point origin = LayoutRectangle.Location;
            movie.Draw(spriteBatch, new GfxMatrix(OriginalUnits, 0f, 0f, OriginalUnits, origin.X, origin.Y), Alpha);
        }

        /// <summary>
        /// A side that has confirmed gets its grid darkened and the confirm line of the file over it; drawn after the
        /// items so they stay visible underneath.
        /// </summary>
        private void DrawOriginalLocks(SpriteBatch spriteBatch)
        {
            GfxMovie? movie = _originalMovie;
            GfxNode? window = _originalWindow;
            Texture2D? pixel = GraphicsManager.Instance.Pixel;
            if (movie == null || window == null || pixel == null)
                return;

            DrawOriginalLock(spriteBatch, movie, window, pixel, "tfMyConfirm", _myGridRect, _myButtonState, _myLockEndTime, "Confirmed");
            DrawOriginalLock(spriteBatch, movie, window, pixel, "tfOtherConfirm", _partnerGridRect, _partnerButtonState, _partnerLockEndTime, "Confirmed");
        }

        private void DrawOriginalLock(SpriteBatch spriteBatch, GfxMovie movie, GfxNode window, Texture2D pixel, string line,
            Rectangle grid, TradeButtonStateChanged.TradeButtonState state, DateTime lockEnd, string confirmed)
        {
            bool waiting = state == TradeButtonStateChanged.TradeButtonState.Red && lockEnd > DateTime.UtcNow;
            if (state != TradeButtonStateChanged.TradeButtonState.Checked && !waiting)
                return;

            spriteBatch.Draw(pixel, Translate(grid), (waiting ? new Color(60, 0, 0) : Color.Black) * (0.5f * Alpha));
            if (window.Find(line) is not { } node || node.Find("textField") is not { } field)
                return;

            field.Text = waiting ? "Wait " + GetRemainingSeconds(lockEnd) : confirmed;
            Point origin = LayoutRectangle.Location;
            using var context = new GfxDrawContext(movie, spriteBatch);
            GfxMatrix place = GfxMatrix.Multiply(new GfxMatrix(OriginalUnits, 0f, 0f, OriginalUnits, origin.X, origin.Y), node.Parent!.StageMatrix());
            (float x, float y) = place.Apply(node.X, node.Y);
            context.DrawNode(node, new GfxMatrix(OriginalUnits, 0f, 0f, OriginalUnits, x, y), Alpha, null);
            field.Text = null;
        }

        private void DrawOriginalTooltip(SpriteBatch spriteBatch, List<(string Text, Color Color)> lines)
        {
            if (_hoveredItem == null)
                return;

            Rectangle grid = _hoverIsPartnerGrid ? _partnerGridRect : _myGridRect;
            Rectangle hovered = ToScreen(new Rectangle(
                LayoutRectangle.X + grid.X + _hoveredItem.GridPosition.X * TRADE_SQUARE_WIDTH,
                LayoutRectangle.Y + grid.Y + _hoveredItem.GridPosition.Y * TRADE_SQUARE_HEIGHT,
                _hoveredItem.Definition.Width * TRADE_SQUARE_WIDTH,
                _hoveredItem.Definition.Height * TRADE_SQUARE_HEIGHT));
            OrnateItemUi.Tooltip(spriteBatch, lines, OrnateStyle.TextLight, hovered, MuGame.Instance.UiMouseState.Position);
        }
    }
}

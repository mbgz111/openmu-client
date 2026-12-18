#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own menu of commands on another player (Original interface): <c>mcQuickCommand</c> of
    /// <c>Data/Interface/GFx/QuickCommand</c>, the name of the player above a column of commands. The rows of
    /// the file that have no counterpart here (hostile guild, hunting record, helper mandate) are left out and
    /// the frame is shortened to the rows in use.
    /// </summary>
    public partial class PlayerContextMenu
    {
        private const string MovieName = "QuickCommand";

        // Stage pixels of the file: rows of 135x20 from (6, 39), frame 145 wide.
        private const float RowX = 6f, RowY = 39f, RowWidth = 135f, RowPitch = 20f, FrameWidth = 145f, FrameArtHeight = 187f;

        // Rows of the file, top to bottom, with the command each one carries here.
        private static readonly string[] RowButtons =
        {
            "btnTrade", "btnPurchase", "btnParty", "btnFollow", "btnDuel", "btnGuildJoin", "btnHostileGuild",
        };

        private static readonly string[] UnusedButtons = { "btnHuntRecord", "btnMacroMandate", "_testBtn" };

        private static float FrameHeight => RowY + RowPitch * RowButtons.Length + 7f;

        private static bool? _originalAvailable;

        private GfxMovie? _movie;
        private Task<GfxMovie?>? _movieLoad;
        private GfxNode? _window;
        private string[]? _rowCaptions;
        private int _hoveredRow = -1;
        private bool _originalLayout;

        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(MovieName));

        private static string GameText(int key, string fallback)
        {
            string text = GlobalText.Get(key);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        /// <summary>Size and look of the control for the interface in use.</summary>
        private void ApplyLayout()
        {
            bool original = IsOriginal;
            if (original == _originalLayout && (original || ControlSize.X == 170))
                return;

            _originalLayout = original;
            const float scale = GfxMovie.InterfaceScale;
            ControlSize = original
                ? new Point((int)MathF.Ceiling(FrameWidth * scale), (int)MathF.Ceiling(FrameHeight * scale))
                : new Point(170, 206);
            ViewSize = ControlSize;
            BackgroundColor = original ? Color.Transparent : new Color(30, 30, 50, 240);
            BorderThickness = original ? 0 : 1;
            foreach (var button in new[] { _partyButton, _tradeButton, _duelButton, _storeButton, _whisperButton, _friendButton, _guildButton })
                button.Visible = !original;
        }

        private void EnsureMovie()
        {
            if (_movie != null)
                return;
            _movieLoad ??= GfxMovie.LoadAsync(MovieName);
            if (!_movieLoad.IsCompletedSuccessfully || _movieLoad.Result == null)
                return;

            _movie = _movieLoad.Result;
            _movie.Find("g_mcQuickCommand")?.MoveTo(0f, 0f);
            _window = _movie.Find("g_mcQuickCommand.mcQuickCommand");
            if (_window == null)
                return;

            foreach (string name in UnusedButtons)
            {
                if (_window.Find(name) is { } unused)
                    unused.Visible = false;
            }

            // The frame is the first, unnamed part of the window, stretched over the nine rows of the file.
            if (_window.Children.Count > 0 && string.IsNullOrEmpty(_window.Children[0].Name))
                _window.Children[0].SetScale(1f, FrameHeight / FrameArtHeight);

            _rowCaptions = new[]
            {
                GameText(943, "Trade"), GameText(1124, "Buy"), GameText(944, "Party"), GameText(945, "Whisper"),
                GameText(949, "Duel"), GameText(946, "Guild"), GameText(947, "Add Friend"),
            };
        }

        private bool RowEnabled(int row) => row != 4 || _duelButton.Enabled;

        private void RunRow(int row)
        {
            switch (row)
            {
                case 0: OnTradeRequestClicked(this, EventArgs.Empty); break;
                case 1: OnStoreRequestClicked(this, EventArgs.Empty); break;
                case 2: OnPartyInviteClicked(this, EventArgs.Empty); break;
                case 3: OnWhisperClicked(this, EventArgs.Empty); break;
                case 4: OnDuelRequestClicked(this, EventArgs.Empty); break;
                case 5: OnGuildJoinClicked(this, EventArgs.Empty); break;
                case 6: OnAddFriendClicked(this, EventArgs.Empty); break;
            }
        }

        private Rectangle RowRect(int row)
        {
            const float scale = GfxMovie.InterfaceScale;
            Rectangle rect = DisplayRectangle;
            return new Rectangle(
                rect.X + (int)(RowX * scale),
                rect.Y + (int)((RowY + RowPitch * row) * scale),
                (int)(RowWidth * scale),
                (int)(RowPitch * scale));
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Visible || !_originalLayout)
                return;

            var mouse = MuGame.Instance.UiMouseState;
            var previous = MuGame.Instance.PrevUiMouseState;
            _hoveredRow = -1;
            for (int i = 0; i < RowButtons.Length; i++)
            {
                if (RowEnabled(i) && RowRect(i).Contains(mouse.Position))
                    _hoveredRow = i;
            }

            if (!DisplayRectangle.Contains(mouse.Position))
                return;

            bool pressed = mouse.LeftButton == ButtonState.Pressed && previous.LeftButton == ButtonState.Released;
            if (mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed)
                Scene?.SetMouseInputConsumed();
            if (pressed && _hoveredRow >= 0)
            {
                SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                RunRow(_hoveredRow);
            }
        }

        public override void Draw(GameTime gameTime)
        {
            if (!Visible || !_originalLayout)
            {
                base.Draw(gameTime);
                return;
            }

            if (Status != GameControlStatus.Ready)
                return;
            EnsureMovie();
            var spriteBatch = GraphicsManager.Instance.Sprite;
            if (_movie == null || _window == null || _rowCaptions == null || spriteBatch == null)
                return;

            bool down = MuGame.Instance.UiMouseState.LeftButton == ButtonState.Pressed;
            for (int i = 0; i < RowButtons.Length; i++)
            {
                if (_window.Find(RowButtons[i]) is not { } row)
                    continue;
                // The rows keep the places of the file; a frame change renews the caption field of a row.
                row.GotoLabel(!RowEnabled(i) ? "disabled" : i == _hoveredRow ? (down ? "down" : "over") : "up");
                if (row.Find("textField") is { } caption)
                    caption.Text = _rowCaptions[i];
            }

            if (_window.Find("tfTitle.textField") is { } title)
                title.Text = _targetPlayerName ?? string.Empty;

            Rectangle rect = DisplayRectangle;
            const float scale = GfxMovie.InterfaceScale;
            SpriteBatchScope? scope = SpriteBatchScope.BatchIsBegun
                ? null
                : new SpriteBatchScope(spriteBatch, SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, transform: UiScaler.SpriteTransform);
            try
            {
                _movie.Draw(spriteBatch, new GfxMatrix(scale, 0f, 0f, scale, rect.X, rect.Y), Alpha);
            }
            finally
            {
                scope?.Dispose();
            }
        }
    }
}

#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Inventory
{
    /// <summary>
    /// The game's own personal store window (Original interface): frame, name row, 8x4 cells and the Open and
    /// Close buttons of <c>Data/Interface/GFx/PrivateStoreFrame</c>. Drawn by the two store windows, which keep
    /// their own logic. A cell of the file is 26 stage pixels and is drawn <see cref="Cell"/> units wide.
    /// </summary>
    internal sealed class OriginalStoreFrame
    {
        private const string MovieName = "PrivateStoreFrame";

        /// <summary>Side of a cell in UI units.</summary>
        public const int Cell = 21;

        /// <summary>UI units per stage pixel.</summary>
        public const float Units = Cell / 26f;

        private static bool? _available;

        private GfxMovie? _movie;
        private Task<GfxMovie?>? _load;
        private GfxNode? _window;

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>Box in UI units of the window from a box in stage pixels of the file.</summary>
        public static Rectangle Rect(float x, float y, float width, float height) => new(
            (int)MathF.Round(x * Units),
            (int)MathF.Round(y * Units),
            (int)MathF.Round(width * Units),
            (int)MathF.Round(height * Units));

        // The frame art of the file is 327x287 stage pixels.
        public static Point Size => new((int)MathF.Ceiling(327f * Units), (int)MathF.Ceiling(287f * Units));
        public static Rectangle Header => Rect(10f, 25f, 258f, 48f);
        public static Rectangle Close => Rect(268f, 38f, 27f, 27f);
        public static Rectangle Grid
        {
            get
            {
                Rectangle origin = Rect(58.5f, 118.5f, 0f, 0f);
                return new Rectangle(origin.X, origin.Y, PlayerShopUi.Columns * Cell, PlayerShopUi.Rows * Cell);
            }
        }

        public static Rectangle OpenButton => Rect(94f, 234f, 62f, 28f);
        public static Rectangle CloseButton => Rect(161f, 234f, 62f, 28f);

        /// <summary>The box where the name of the store is typed or shown.</summary>
        public static Rectangle NameBox => Rect(121f, 92f, 139f, 15f);

        private void EnsureMovie()
        {
            if (_movie != null || !Usable)
                return;

            _load ??= GfxMovie.LoadAsync(MovieName);
            if (!_load.IsCompletedSuccessfully || _load.Result == null)
                return;

            _movie = _load.Result;
            // The stage of the file places the window at (21, 40); the control places it itself.
            _movie.Find("g_mcPrivateStore")?.MoveTo(0f, 0f);
            _window = _movie.Find("g_mcPrivateStore.mcPrivateStoreFrame");
        }

        private static string Frame(bool enabled, bool hovered, bool pressed) =>
            !enabled ? "disabled" : hovered ? (pressed ? "down" : "over") : "up";

        private void SetText(string path, string? text)
        {
            if (_window?.Find(path) is { } node)
                node.Text = text;
        }

        /// <param name="name">Name of the store shown in the name row; null when a text field stands there.</param>
        /// <param name="open">State of the Open button; null hides it (another player's store).</param>
        /// <param name="close">State of the Close button; null hides it.</param>
        public void Draw(SpriteBatch spriteBatch, Point origin, float alpha, string title, string? name,
            bool closeHovered, (bool Enabled, bool Hovered)? open, (bool Enabled, bool Hovered)? close)
        {
            EnsureMovie();
            if (_movie == null || _window == null)
                return;

            bool pressed = MuGame.Instance.UiMouseState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
            _window.Find("btnClose")?.GotoLabel(Frame(true, closeHovered, pressed));
            if (_window.Find("btnShopOpen") is { } openButton)
            {
                openButton.Visible = open.HasValue;
                if (open is { } state)
                    openButton.GotoLabel(Frame(state.Enabled, state.Hovered, pressed));
            }

            if (_window.Find("btnShopClose") is { } closeButton)
            {
                closeButton.Visible = close.HasValue;
                if (close is { } state)
                    closeButton.GotoLabel(Frame(state.Enabled, state.Hovered, pressed));
            }

            // A button that changes its frame gets a new caption field, so the captions are set on every draw.
            SetText("tfTitle.textField", title);
            SetText("tfShopName.textField", "Name");
            SetText("tiShopNameValue.textField", name ?? string.Empty);
            SetText("btnShopOpen.textField", "Open");
            SetText("btnShopClose.textField", "Close");

            _movie.Draw(spriteBatch, new GfxMatrix(Units, 0f, 0f, Units, origin.X, origin.Y), alpha);
        }
    }
}

#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets.ClientToServer;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own vault window: frame, item cells, Zen rows and buttons of
    /// <c>Data/Interface/GFx/StorageInven</c>. The control keeps its layout units (one cell =
    /// <see cref="VAULT_SQUARE_WIDTH"/>); the window of the file, whose cells are 26 pixels, is enlarged to them and
    /// the whole control is then drawn at the interface scale.
    /// </summary>
    public partial class VaultControl
    {
        private const string OriginalMovieName = "StorageInven";
        private const float OriginalCell = 26f;

        /// <summary>Layout units per stage pixel.</summary>
        private const float OriginalUnits = VAULT_SQUARE_WIDTH / OriginalCell;

        private const float OriginalWindowScale = GfxMovie.InterfaceScale / OriginalUnits;

        // The frame art of the file is 327x639 stage pixels.
        private static int OriginalWidth => (int)MathF.Ceiling(327f * OriginalUnits);
        private static int OriginalHeight => (int)MathF.Ceiling(639f * OriginalUnits);

        private static bool? _originalAvailable;

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalWindow;

        /// <summary>True when the window is the game's own (Original interface and the file is in the game data).</summary>
        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        private static Rectangle OriginalRect(float x, float y, float width, float height) => new(
            (int)MathF.Round(x * OriginalUnits),
            (int)MathF.Round(y * OriginalUnits),
            (int)MathF.Round(width * OriginalUnits),
            (int)MathF.Round(height * OriginalUnits));

        private void BuildOriginalLayout()
        {
            _headerRect = OriginalRect(10f, 25f, 258f, 48f);
            _closeButtonRect = OriginalRect(268f, 38f, 27f, 27f);
            Rectangle gridOrigin = OriginalRect(60f, 102f, 0f, 0f);
            _gridRect = new Rectangle(gridOrigin.X, gridOrigin.Y, Columns * VAULT_SQUARE_WIDTH, Rows * VAULT_SQUARE_HEIGHT);
            _gridFrameRect = OriginalRect(57f, 99f, 214f, 396f);
            _footerRect = OriginalRect(19f, 509f, 290f, 110f);
            _zenFieldRect = OriginalRect(155f, 513f, 98f, 24f);
            _depositButtonRect = OriginalRect(23f, 583f, 70f, 30f);
            _withdrawButtonRect = OriginalRect(92f, 583f, 70f, 30f);
            _pagePreviousRect = Rectangle.Empty;
            _pageNextRect = Rectangle.Empty;
        }

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || !IsOriginal)
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            _originalMovie = _originalLoad.Result;
            // The stage of the file places the window at (55, 32); the control places it itself.
            _originalMovie.Find("g_mcStorageInven")?.MoveTo(0f, 0f);
            _originalWindow = _originalMovie.Find("g_mcStorageInven.mcStorageInven");
            if (_originalWindow == null)
                return;

            // The file shows either the four Zen buttons or one Exit button in their place, and has a row for
            // vaults rented for a time: neither is used here.
            if (_originalWindow.Find("btnExit") is { } exit)
                exit.Visible = false;
            if (_originalWindow.Find("mcPeriodStorage") is { } period)
                period.Visible = false;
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
            bool depositing = _isZenInputActive && _zenMoveDirection == VaultMoveMoneyRequest.VaultMoneyMoveDirection.InventoryToVault;
            bool withdrawing = _isZenInputActive && _zenMoveDirection == VaultMoveMoneyRequest.VaultMoneyMoveDirection.VaultToInventory;

            window.Find("btnClose")?.GotoLabel(_closeHovered ? (pressed ? "down" : "over") : "up");
            window.Find("mcCharge.btnDeposit")?.GotoLabel(depositing ? "down" : _depositHovered ? (pressed ? "down" : "over") : "up");
            window.Find("mcCharge.btnWithDraw")?.GotoLabel(withdrawing ? "down" : _withdrawHovered ? (pressed ? "down" : "over") : "up");
            // Locking the vault with a password and renting more room are not on the server yet.
            window.Find("mcCharge.btnLift")?.GotoLabel("disabled");
            window.Find("mcCharge.btnExtend")?.GotoLabel("disabled");

            // A button that changes its frame gets a new caption field, so the captions are set on every draw.
            SetOriginalText("tfTitle.textField", "Vault");
            SetOriginalText("mcCharge.btnDeposit.textField", "Deposit");
            SetOriginalText("mcCharge.btnWithDraw.textField", "Withdraw");
            SetOriginalText("mcCharge.btnLift.textField", "Lock");
            SetOriginalText("mcCharge.btnExtend.textField", "Expand");
            SetOriginalText("mcCharge.tfCharge.textField", "Fee");
            SetOriginalText("mcCharge.tfChargeValue.textField", "0");

            if (_isZenInputActive)
            {
                // Typing an amount: the Zen row shows what is being moved.
                SetOriginalText("mcCharge.tfKeepZen.textField", depositing ? "Deposit" : "Withdraw");
                SetOriginalText("mcCharge.tfKeepZenValue.textField",
                    (_zenInputText.Length == 0 ? "0" : _zenInputText) + (_zenInputShowCursor ? "|" : string.Empty));
            }
            else
            {
                SetOriginalText("mcCharge.tfKeepZen.textField", "Zen");
                SetOriginalText("mcCharge.tfKeepZenValue.textField", OrnateItemUi.FormatZen(_vaultZen));
            }

            Point origin = LayoutRectangle.Location;
            movie.Draw(spriteBatch, new GfxMatrix(OriginalUnits, 0f, 0f, OriginalUnits, origin.X, origin.Y), Alpha);
        }
    }
}

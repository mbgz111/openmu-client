#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Inventory
{
    /// <summary>
    /// The game's own inventory window: frame, slots and buttons of <c>Data/Interface/GFx/InventoryFrame</c>.
    /// The control keeps its layout units (one cell = <see cref="INVENTORY_SQUARE_WIDTH"/>); the window of the file,
    /// whose cells are 26 pixels, is enlarged to them and the whole control is then drawn at the interface scale.
    /// </summary>
    public partial class InventoryControl
    {
        private const string OriginalMovieName = "InventoryFrame";
        private const float OriginalCell = 26f;

        /// <summary>Layout units per stage pixel.</summary>
        private const float OriginalUnits = INVENTORY_SQUARE_WIDTH / OriginalCell;

        private const float OriginalWindowScale = GfxMovie.InterfaceScale / OriginalUnits;

        // Positions on the stage of the file, relative to its "g_mcInventory" window (the frame art is 327x639).
        private const float OriginalFrameX = 1.5f;
        private static int OriginalWidth => (int)MathF.Ceiling(330f * OriginalUnits);
        private static int OriginalHeight => (int)MathF.Ceiling(640f * OriginalUnits);

        private static bool? _originalAvailable;

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalWindow;

        /// <summary>True when the window is the game's own (Original interface and the file is in the game data).</summary>
        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        private static Rectangle OriginalRect(float x, float y, float width, float height) => new(
            (int)MathF.Round((x + OriginalFrameX) * OriginalUnits),
            (int)MathF.Round(y * OriginalUnits),
            (int)MathF.Round(width * OriginalUnits),
            (int)MathF.Round(height * OriginalUnits));

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || !IsOriginal)
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            _originalMovie = _originalLoad.Result;
            _originalWindow = _originalMovie.Find("g_mcInventory.mcInventoryFrame");
            if (_originalWindow == null)
                return;

            // Functions of later seasons the server does not have yet.
            foreach (string name in new[] { "btnDisassemble", "btnBundle", "btnDivide", "btnExtensionBag" })
                _originalWindow.Find(name)?.GotoLabel("disabled");
        }

        /// <summary>Captions of the window. A button that changes its frame gets a new caption field, so they are set on every draw.</summary>
        private void ApplyOriginalTexts()
        {
            SetOriginalText("tfTitle.textField", "Inventory");
            SetOriginalText("btnRepair.textField", "Repair");
            SetOriginalText("btnPrivateStore.textField", "Store");
            SetOriginalText("btnDisassemble.textField", "Dismantle");
            SetOriginalText("btnBundle.textField", "Bundle");
            SetOriginalText("btnDivide.textField", "Divide");
            SetOriginalText("btnExtensionBag.textField", "Expand");
            SetOriginalText("tfRuud.textField", "0");
            SetOriginalText("tfZen.textField", OrnateItemUi.FormatZen(ZenAmount));
        }

        private void SetOriginalText(string path, string text)
        {
            if (_originalWindow?.Find(path) is { } node)
                node.Text = text;
        }

        private void BuildOriginalLayout()
        {
            _equipSlots.Clear();
            AddOriginalSlot(8, 22f, 79f, 64f, 64f, 2, 2, "PET");
            AddOriginalSlot(9, 87f, 99f, 43f, 43f, 1, 1, "PEND");
            AddOriginalSlot(2, 132f, 79f, 64f, 64f, 2, 2, "HELM");
            AddOriginalSlot(7, 204f, 80f, 101f, 62f, 3, 2, "WINGS");
            AddOriginalSlot(0, 23f, 142f, 62f, 88f, 2, 3, "L.HAND");
            AddOriginalSlot(3, 133f, 142f, 62f, 88f, 2, 3, "ARMOR");
            AddOriginalSlot(1, 242f, 142f, 62f, 88f, 2, 3, "R.HAND");
            AddOriginalSlot(5, 22f, 229f, 64f, 64f, 2, 2, "GLOVES");
            AddOriginalSlot(4, 132f, 229f, 64f, 64f, 2, 2, "PANTS");
            AddOriginalSlot(6, 241f, 229f, 64f, 64f, 2, 2, "BOOTS");
            AddOriginalSlot(10, 87f, 249f, 43f, 43f, 1, 1, "RING");
            AddOriginalSlot(11, 197f, 249f, 43f, 43f, 1, 1, "RING");

            _headerRect = OriginalRect(10f, 25f, 258f, 48f);
            _paperdollPanelRect = OriginalRect(21f, 72f, 285f, 266f);
            Rectangle gridOrigin = OriginalRect(24.75f, 370f, 0f, 0f);
            _gridRect = new Rectangle(gridOrigin.X, gridOrigin.Y, Columns * INVENTORY_SQUARE_WIDTH, Rows * INVENTORY_SQUARE_HEIGHT);
            _gridFrameRect = OriginalRect(21.5f, 367f, 214f, 214f);
            _footerRect = OriginalRect(13f, 590f, 300f, 30f);
            _zenIconRect = OriginalRect(29f, 593f, 24f, 23f);
            _zenFieldRect = OriginalRect(57f, 595f, 100f, 24f);
            _closeButtonRect = OriginalRect(268f, 38f, 27f, 27f);
            _footerRightButtonRect = OriginalRect(234f, 370f, 70f, 30f);   // repair
            _footerLeftButtonRect = OriginalRect(234f, 490f, 70f, 30f);    // personal store
            _beamRect = Rectangle.Empty;
        }

        private void AddOriginalSlot(byte slot, float x, float y, float width, float height, int cellsWide, int cellsHigh, string label)
        {
            // The picture frame of the slot is a little larger than the item shown in it.
            Rectangle rect = OriginalRect(x + 3f, y + 3f, width - 6f, height - 6f);
            _equipSlots[slot] = new EquipSlotLayout(slot, rect, new Point(cellsWide, cellsHigh), label);
        }

        private void DrawOriginalFrame(SpriteBatch spriteBatch)
        {
            GfxMovie? movie = _originalMovie;
            GfxNode? window = _originalWindow;
            if (movie == null || window == null)
                return;

            var state = _networkManager?.GetCharacterState();
            bool canRepair = state?.Level >= _repairEnableLevel;
            bool pressed = MuGame.Instance.UiMouseState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

            window.Find("btnClose")?.GotoLabel(_closeHovered ? (pressed ? "down" : "over") : "up");
            window.Find("btnRepair")?.GotoLabel(
                !canRepair ? "disabled" :
                _isRepairMode ? (_rightFooterHovered ? "selected_over" : "selected_up") :
                _rightFooterHovered ? (pressed ? "down" : "over") : "up");
            window.Find("btnPrivateStore")?.GotoLabel(
                state?.IsPlayerShopOpen == true ? (_leftFooterHovered ? "selected_over" : "selected_up") :
                _leftFooterHovered ? (pressed ? "down" : "over") : "up");

            ApplyOriginalTexts();

            Point origin = LayoutRectangle.Location;
            var transform = new GfxMatrix(OriginalUnits, 0f, 0f, OriginalUnits, origin.X, origin.Y);
            // The stage of the file places the window at (348, 40); the control places it itself.
            if (movie.Find("g_mcInventory") is { } root)
                root.MoveTo(0f, 0f);
            movie.Draw(spriteBatch, transform, Alpha);
        }
    }
}

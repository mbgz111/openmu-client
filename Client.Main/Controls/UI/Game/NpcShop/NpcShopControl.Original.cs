#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own NPC shop: frame, item cells and buttons of <c>Data/Interface/GFx/NpcShop</c>, drawn at the
    /// interface scale. The cells of the file are 26 stage pixels, so the item boxes are placed by that grid
    /// instead of the whole-unit cells of the other themes.
    /// </summary>
    public partial class NpcShopControl
    {
        private const string OriginalMovieName = "NpcShop";
        private const float OriginalCell = 26f;
        private const float OriginalGridX = 59.5f, OriginalGridY = 122.5f;

        private static bool? _originalAvailable;

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalWindow;

        /// <summary>True when the window is the game's own (Original interface and the file is in the game data).</summary>
        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        // The frame art of the file is 327x639 stage pixels.
        private static int OriginalWidth => (int)MathF.Ceiling(327f * GfxMovie.InterfaceScale);
        private static int OriginalHeight => (int)MathF.Ceiling(639f * GfxMovie.InterfaceScale);

        /// <summary>Box of the window in stage pixels as a box of the control (virtual UI units).</summary>
        private static Rectangle OriginalRect(float x, float y, float width, float height)
        {
            float scale = GfxMovie.InterfaceScale;
            int left = (int)MathF.Round(x * scale), top = (int)MathF.Round(y * scale);
            return new Rectangle(left, top, (int)MathF.Round((x + width) * scale) - left, (int)MathF.Round((y + height) * scale) - top);
        }

        /// <summary>Box of cells of the item grid on screen.</summary>
        private Rectangle OriginalCellRect(int column, int row, int columns, int rows)
        {
            Rectangle box = OriginalRect(OriginalGridX + column * OriginalCell, OriginalGridY + row * OriginalCell,
                columns * OriginalCell, rows * OriginalCell);
            box.Offset(DisplayRectangle.Location);
            return box;
        }

        private Rectangle OriginalItemRect(InventoryItem item) =>
            OriginalCellRect(item.GridPosition.X, item.GridPosition.Y, item.Definition.Width, item.Definition.Height);

        private Point OriginalSlotAt(Point pointer)
        {
            float scale = GfxMovie.InterfaceScale;
            float x = (pointer.X - DisplayRectangle.X) / scale - OriginalGridX;
            float y = (pointer.Y - DisplayRectangle.Y) / scale - OriginalGridY;
            if (x < 0f || y < 0f)
                return new Point(-1, -1);
            int column = (int)(x / OriginalCell), row = (int)(y / OriginalCell);
            return column >= SHOP_COLUMNS || row >= SHOP_ROWS ? new Point(-1, -1) : new Point(column, row);
        }

        private InventoryItem? OriginalItemAt(Point pointer)
        {
            foreach (var item in _items)
            {
                if (item.GridPosition.Y >= 0 && item.GridPosition.Y < SHOP_ROWS && OriginalItemRect(item).Contains(pointer))
                    return item;
            }

            return null;
        }

        private void BuildOriginalLayout()
        {
            _headerRect = OriginalRect(10f, 25f, 258f, 48f);
            _closeButtonRect = OriginalRect(268f, 38f, 27f, 27f);
            _gridRect = OriginalRect(OriginalGridX, OriginalGridY, SHOP_COLUMNS * OriginalCell, SHOP_ROWS * OriginalCell);
            _gridFrameRect = OriginalRect(58f, 121f, 214f, 396f);
            _footerRect = OriginalRect(22f, 569f, 287f, 50f);
            if (_isRepairShop)
            {
                _repairButtonRect = OriginalRect(84f, 577f, 75f, 35f);
                _repairAllButtonRect = OriginalRect(165f, 577f, 75f, 35f);
                _buttonAreaRect = OriginalRect(84f, 577f, 156f, 35f);
            }
            else
            {
                _repairButtonRect = Rectangle.Empty;
                _repairAllButtonRect = Rectangle.Empty;
                _buttonAreaRect = Rectangle.Empty;
            }
        }

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || !IsOriginal)
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            _originalMovie = _originalLoad.Result;
            // The stage of the file places the window at (45, 21); the control places it itself.
            _originalMovie.Find("g_mcNpcShop")?.MoveTo(0f, 0f);
            _originalWindow = _originalMovie.Find("g_mcNpcShop.mcNPCShop");
        }

        private void SetOriginalText(string path, string? text)
        {
            if (_originalWindow?.Find(path) is { } node)
                node.Text = text;
        }

        private static string ButtonFrame(bool hovered, bool pressed) => hovered ? (pressed ? "down" : "over") : "up";

        private void DrawOriginalShop(SpriteBatch spriteBatch)
        {
            EnsureOriginalMovie();
            GfxMovie? movie = _originalMovie;
            GfxNode? window = _originalWindow;
            if (movie == null || window == null)
                return;

            bool pressed = MuGame.Instance.UiMouseState.LeftButton == ButtonState.Pressed;
            bool repairing = _shopMode == ShopMode.Repair;

            window.Find("btnClose")?.GotoLabel(ButtonFrame(_closeHovered, pressed));

            // One page of goods: the first tab is the open one, the other pages do not exist on this server.
            for (int tab = 1; tab <= 5; tab++)
            {
                if (window.Find("btnTab" + tab) is not { } button)
                    continue;
                button.GotoLabel(tab == 1 ? "selected_up" : "disabled");
                if (button.Find("textField") is { } caption)
                    caption.Text = tab.ToString();
            }

            // Repairing NPCs show the repair buttons; the others the buy-back button, which the server does not have yet.
            if (window.Find("mcRepair") is { } repair)
            {
                repair.Visible = _isRepairShop;
                if (_isRepairShop)
                {
                    repair.Find("btnRepair")?.GotoLabel(repairing && !_repairButtonHovered ? "down" : ButtonFrame(_repairButtonHovered, pressed));
                    repair.Find("btnRepairAll")?.GotoLabel(ButtonFrame(_repairAllButtonHovered, pressed));
                    SetOriginalText("mcRepair.btnRepair.textField", "Repair");
                    SetOriginalText("mcRepair.btnRepairAll.textField", "Repair All");
                    SetOriginalText("mcRepair.tfKeepZen.textField", "Zen");
                    SetOriginalText("mcRepair.tfKeepZenValue.textField", OrnateItemUi.FormatZen(_characterState?.InventoryZen ?? 0));
                }
            }

            if (window.Find("mcRetract") is { } retract)
            {
                retract.Visible = !_isRepairShop;
                if (!_isRepairShop)
                {
                    retract.Find("btnRebuy")?.GotoLabel("disabled");
                    SetOriginalText("mcRetract.btnRebuy.textField", "Buy Back");
                }
            }

            SetOriginalText("tfTitle.textField", repairing ? "Repair" : "Shop");
            SetOriginalText("tfTax.textField", null);

            Point origin = DisplayRectangle.Location;
            float scale = GfxMovie.InterfaceScale;
            movie.Draw(spriteBatch, new GfxMatrix(scale, 0f, 0f, scale, origin.X, origin.Y), Alpha);

            DrawOriginalItems(spriteBatch);
        }

        private void DrawOriginalItems(SpriteBatch spriteBatch)
        {
            var font = _font ?? GraphicsManager.Instance.Font;
            var pixel = GraphicsManager.Instance.Pixel;
            _jewelEntries.Clear();

            if (_hoveredItem == null && _hoveredSlot.X >= 0 && pixel != null)
                spriteBatch.Draw(pixel, OriginalCellRect(_hoveredSlot.X, _hoveredSlot.Y, 1, 1), new Color(255, 214, 128) * (0.10f * Alpha));

            foreach (var item in _items)
            {
                if (item.GridPosition.Y < 0 || item.GridPosition.Y >= SHOP_ROWS)
                    continue;

                Rectangle rect = OriginalItemRect(item);
                bool hovered = item == _hoveredItem;
                if (hovered && pixel != null)
                    spriteBatch.Draw(pixel, rect, new Color(255, 214, 128) * (0.14f * Alpha));

                Texture2D texture = ResolveItemTexture(item, rect.Width, rect.Height, hovered);
                if (texture != null)
                {
                    spriteBatch.Draw(texture, rect, Color.White * Alpha);
                    if (JewelShineOverlay.ShouldShine(item))
                        _jewelEntries.Add((item, rect));
                }

                if (font != null && item.Definition.BaseDurability == 0 && item.Definition.MagicDurability == 0 && item.Durability > 1)
                    ItemGridRenderHelper.DrawItemStackCount(spriteBatch, font, rect, item.Durability, Theme.TextGold, Alpha);
            }

            if (_jewelEntries.Count > 0)
                JewelShineOverlay.DrawBatch(spriteBatch, _jewelEntries, _currentGameTime, Alpha, UiScaler.SpriteTransform);
        }
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// The game's own tooltip box (<c>Data/Interface/GFx/Tooltip</c>): its frame stretched to the text by the scaling
    /// grid of the file, and the lines centred in it.
    /// </summary>
    public static class GfxTooltip
    {
        private const string MovieName = "Tooltip";
        private const float Scale = GfxMovie.InterfaceScale;

        // Size of the frame art on its stage (it is a sprite with a scaling grid).
        private const float ArtWidth = 158f, ArtHeight = 96f;

        private const float FontSize = 12f * Scale * 0.86f;
        private const int LineSpacing = 2, PadX = 10, PadY = 8;

        private static bool? _available;
        private static GfxMovie? _movie;
        private static Task<GfxMovie?>? _load;
        private static GfxNode? _frame;

        /// <summary>True when the Original interface is active and the box is ready to draw.</summary>
        public static bool Ready
        {
            get
            {
                if (UiThemeManager.CurrentId != UiThemeId.Original || !(_available ??= GfxMovie.Exists(MovieName)))
                    return false;
                if (_frame != null)
                    return true;

                _load ??= GfxMovie.LoadAsync(MovieName);
                if (!_load.IsCompletedSuccessfully || _load.Result == null)
                    return false;

                _movie = _load.Result;
                GfxNode? tip = _movie.Find("_TooltipMax");
                if (tip?.Find("_LinkItem") is { } link)
                    link.Visible = false;
                if (tip?.Find("_textToolTip._txt") is { } text)
                    text.Visible = false;
                _frame = tip?.Find("_textToolTip._bg");
                if (_frame == null)
                    _available = false;
                return _frame != null;
            }
        }

        /// <summary>Draws the empty box. <paramref name="rect"/> is in virtual UI units.</summary>
        public static void DrawFrame(SpriteBatch spriteBatch, Rectangle rect, float alpha = 1f)
        {
            if (!Ready || rect.Width <= 0 || rect.Height <= 0)
                return;
            _frame!.Matrix = new GfxMatrix(rect.Width / Scale / ArtWidth, 0f, 0f, rect.Height / Scale / ArtHeight, 0f, 0f);
            _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, rect.X, rect.Y), alpha);
        }

        /// <summary>
        /// Draws lines of text in the box, beside <paramref name="avoid"/> (or at <paramref name="near"/>) and kept on
        /// screen. Returns false when the box of the game is not available, so the caller draws its own.
        /// </summary>
        public static bool Draw(SpriteBatch spriteBatch, IReadOnlyList<(string Text, Color Color)> lines, Rectangle avoid, Point? near = null)
        {
            if (lines == null || lines.Count == 0 || !Ready)
                return false;

            int width = 0, height = 0;
            foreach (var (text, _) in lines)
            {
                Vector2 measured = OrnateDraw.Measure(text.Length == 0 ? " " : text, FontSize);
                width = Math.Max(width, (int)MathF.Ceiling(measured.X));
                height += (int)MathF.Ceiling(measured.Y) + LineSpacing;
            }

            var rect = new Rectangle(avoid.Right + 10, avoid.Y, width + PadX * 2, height - LineSpacing + PadY * 2);
            if (near is Point mouse)
                rect.Location = new Point(mouse.X + 18, mouse.Y + 18);

            Point screen = UiScaler.VirtualSize;
            if (rect.Intersects(avoid) || rect.Right > screen.X - 8)
                rect.X = avoid.X - rect.Width - 10;
            if (rect.X < 8)
                rect.X = Math.Min(avoid.Right + 10, screen.X - rect.Width - 8);
            rect.X = Math.Clamp(rect.X, 8, Math.Max(8, screen.X - rect.Width - 8));
            rect.Y = Math.Clamp(rect.Y, 8, Math.Max(8, screen.Y - rect.Height - 8));

            DrawFrame(spriteBatch, rect);

            int y = rect.Y + PadY;
            for (int i = 0; i < lines.Count; i++)
            {
                var (text, color) = lines[i];
                Vector2 measured = OrnateDraw.Measure(text.Length == 0 ? " " : text, FontSize);
                if (text.Length > 0)
                {
                    ItemTooltipRowStyle style = ItemTooltipLines.StyleOf(lines, i);
                    if (style.Background is Color background)
                        spriteBatch.Draw(GraphicsManager.Instance.Pixel, new Rectangle(rect.X + 5, y, rect.Width - 10, (int)MathF.Ceiling(measured.Y)), background);
                    OrnateDraw.Text(spriteBatch, text, new Vector2(rect.X + (rect.Width - measured.X) / 2f, y), FontSize, color, 1f,
                        bold: lines is ItemTooltipLines ? style.Bold : i == 0);
                }

                y += (int)MathF.Ceiling(measured.Y) + LineSpacing;
            }

            return true;
        }
    }
}

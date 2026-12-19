#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// The game's own box for a skill (<c>Data/Interface/GFx/SkillInfoPopup</c>): the name of the skill centred in
    /// the colour of the file, the lines about it below, written from the left. The box is as wide as in the file
    /// and grows with the text.
    /// </summary>
    public static class GfxSkillTooltip
    {
        private const string MovieName = "SkillInfoPopup";
        private const float Scale = GfxMovie.InterfaceScale;

        // Stage pixels of the file: the frame art with its scaling grid, the box as the file places it, the texts.
        private const float ArtWidth = 158f, ArtHeight = 96f;
        private const float BoxWidth = 270f;
        private const float PadX = 8f, PadY = 6.5f, TitleGap = 5f;

        private const float FontSize = 12f * Scale * 0.86f;
        private const int LineSpacing = 2;

        /// <summary>Colour of the skill name in the file.</summary>
        public static readonly Color TitleColor = new(203, 149, 247);

        /// <summary>Colour of the text in the file.</summary>
        public static readonly Color TextColor = new(171, 171, 171);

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
                GfxNode? stage = _movie.Find("g_mcSkillInfoPopup");
                GfxNode? window = stage?.Find("mcSkillInfoPopup");
                if (stage != null && window != null)
                {
                    stage.Matrix = GfxMatrix.Identity;
                    window.Matrix = GfxMatrix.Identity;
                    // The texts are written by the code; the mark of the element has no data behind it yet.
                    foreach (string part in new[] { "mcBg2", "mcAttribute", "tfTitle", "taInfo" })
                    {
                        if (window.Find(part) is { } node)
                            node.Visible = false;
                    }

                    _frame = window.Find("mcBg");
                }

                if (_frame == null)
                    _available = false;
                return _frame != null;
            }
        }

        /// <summary>
        /// Draws the box beside <paramref name="avoid"/>, kept on screen. Returns false when the box of the game
        /// is not available, so the caller draws its own.
        /// </summary>
        /// <param name="above">Places the box over <paramref name="avoid"/> instead of beside it (the slots of the bar).</param>
        public static bool Draw(SpriteBatch spriteBatch, string title, IReadOnlyList<(string Text, Color Color)> lines, Rectangle avoid, bool above = false)
        {
            if (!Ready || string.IsNullOrEmpty(title))
                return false;

            int padX = (int)MathF.Round(PadX * Scale), padY = (int)MathF.Round(PadY * Scale), gap = (int)MathF.Round(TitleGap * Scale);
            Vector2 titleSize = OrnateDraw.Measure(title, FontSize);
            int width = (int)MathF.Ceiling(titleSize.X);
            int height = (int)MathF.Ceiling(titleSize.Y);
            for (int i = 0; i < lines.Count; i++)
            {
                Vector2 measured = OrnateDraw.Measure(lines[i].Text.Length == 0 ? " " : lines[i].Text, FontSize);
                width = Math.Max(width, (int)MathF.Ceiling(measured.X));
                height += (i == 0 ? gap : LineSpacing) + (int)MathF.Ceiling(measured.Y);
            }

            var rect = new Rectangle(avoid.Right + 10, avoid.Y,
                Math.Max((int)MathF.Round(BoxWidth * Scale), width + padX * 2), height + padY * 2);
            Point screen = UiScaler.VirtualSize;
            if (above)
                rect.Location = new Point(avoid.Center.X - rect.Width / 2, avoid.Y - rect.Height - 8);
            else if (rect.Right > screen.X - 8)
                rect.X = avoid.X - rect.Width - 10;
            rect.X = Math.Clamp(rect.X, 8, Math.Max(8, screen.X - rect.Width - 8));
            rect.Y = Math.Clamp(rect.Y, 8, Math.Max(8, screen.Y - rect.Height - 8));

            _frame!.Matrix = new GfxMatrix(rect.Width / Scale / ArtWidth, 0f, 0f, rect.Height / Scale / ArtHeight, 0f, 0f);
            _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, rect.X, rect.Y), 1f);

            int y = rect.Y + padY;
            OrnateDraw.Text(spriteBatch, title, new Vector2(rect.X + (rect.Width - titleSize.X) / 2f, y), FontSize, TitleColor, 1f, bold: true);
            y += (int)MathF.Ceiling(titleSize.Y);
            for (int i = 0; i < lines.Count; i++)
            {
                var (text, color) = lines[i];
                y += i == 0 ? gap : LineSpacing;
                if (text.Length > 0)
                    OrnateDraw.Text(spriteBatch, text, new Vector2(rect.X + padX, y), FontSize, color, 1f);
                y += (int)MathF.Ceiling(OrnateDraw.Measure(text.Length == 0 ? " " : text, FontSize).Y);
            }

            return true;
        }
    }
}

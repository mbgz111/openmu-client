#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>
    /// Score of two sides on top of the screen in the Original interface (duel, guild war, battle soccer). The files
    /// of the game have no panel for it, so it is the text box of the game with the names, the score and, for a
    /// duel, the life bar of a player of <c>hudPlayerName</c>.
    /// </summary>
    internal static class OriginalScoreBoard
    {
        public const int Width = 300;

        private const float TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;
        private const float ScoreSize = 18f * GfxMovie.InterfaceScale * 0.86f;
        private const int Pad = 12, TitleTop = 7, NamesTop = 24;

        private static readonly Color Gold = new(255, 192, 0);
        private static readonly Color Orange = new(255, 157, 0);
        private static readonly Color Blue = new(124, 117, 255);

        /// <summary>True when the Original interface is on and the box of the game is loaded.</summary>
        public static bool Ready => UiThemeManager.CurrentId == UiThemeId.Original && GfxTooltip.Ready;

        /// <summary>Height of the board with and without life bars.</summary>
        public static int Height(bool bars) => bars ? 62 : 46;

        /// <summary>Draws the board, its top centre on <paramref name="top"/> (virtual units). A batch must be begun.</summary>
        public static void Draw(SpriteBatch spriteBatch, Point top, string title, string left, string right,
            int leftScore, int rightScore, float? leftLife = null, float? rightLife = null, float alpha = 1f)
        {
            bool bars = leftLife.HasValue && rightLife.HasValue;
            var rect = new Rectangle(top.X - Width / 2, top.Y, Width, Height(bars));
            GfxTooltip.DrawFrame(spriteBatch, rect, alpha);

            Vector2 titleSize = OrnateDraw.Measure(title, TextSize);
            Put(spriteBatch, title, new Vector2(rect.X + (rect.Width - titleSize.X) / 2f, rect.Y + TitleTop), TextSize, Gold, alpha);

            string score = $"{leftScore} : {rightScore}";
            Vector2 scoreSize = OrnateDraw.Measure(score, ScoreSize);
            float nameWidth = (rect.Width - scoreSize.X) / 2f - Pad - 8;
            left = Fit(left, nameWidth);
            right = Fit(right, nameWidth);
            Put(spriteBatch, score, new Vector2(rect.X + (rect.Width - scoreSize.X) / 2f, rect.Y + NamesTop - 3), ScoreSize, Color.White, alpha);
            Put(spriteBatch, left, new Vector2(rect.X + Pad, rect.Y + NamesTop), TextSize, Orange, alpha);
            Put(spriteBatch, right, new Vector2(rect.Right - Pad - OrnateDraw.Measure(right, TextSize).X, rect.Y + NamesTop), TextSize, Blue, alpha);

            if (!bars)
                return;
            Vector2 bar = GfxOverhead.LifeBarSize;
            float barTop = rect.Y + NamesTop + 16;
            GfxOverhead.DrawLifeBar(spriteBatch, new Vector2(rect.X + Pad, barTop), leftLife!.Value, alpha);
            GfxOverhead.DrawLifeBar(spriteBatch, new Vector2(rect.Right - Pad - bar.X, barTop), rightLife!.Value, alpha);
        }

        private static void Put(SpriteBatch spriteBatch, string text, Vector2 position, float size, Color color, float alpha) =>
            OrnateDraw.Text(spriteBatch, text, UiScaler.SnapToPixel(position), size, color, alpha, false, shadow: true);

        private static string Fit(string text, float width)
        {
            if (OrnateDraw.Measure(text, TextSize).X <= width)
                return text;
            while (text.Length > 1 && OrnateDraw.Measure(text + "..", TextSize).X > width)
                text = text[..^1];
            return text + "..";
        }
    }
}

#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own counter of the time left in an event (Original interface): <c>mcTimeCounter</c> of
    /// <c>Data/Interface/GFx/TimeCounter</c>, a title over minutes and seconds in the digits of the file.
    /// Drawn by the event controls, which keep their own logic.
    /// </summary>
    internal sealed class OriginalTimeCounter
    {
        private const string MovieName = "TimeCounter";

        // The frame of the file is 155x104 stage pixels and stands 174 from the right and 186 from the bottom
        // of its 1024x768 stage.
        private const float ArtWidth = 155f, ArtHeight = 104f, FromRight = 174f, FromBottom = 186f;

        private static readonly string[] Digits = { "MinutesTens", "MinutesUnits", "SecondsTens", "SecondsUnits" };

        private static bool? _available;

        private GfxMovie? _movie;
        private Task<GfxMovie?>? _load;
        private GfxNode? _window;

        /// <summary>True when the Original interface is active and the game data has the counter.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>Size of the counter in UI units.</summary>
        public static Point Size => new(
            (int)MathF.Ceiling(ArtWidth * GfxMovie.InterfaceScale),
            (int)MathF.Ceiling(ArtHeight * GfxMovie.InterfaceScale));

        /// <summary>Place of the counter on the screen: the corner the file gives it, above the main bar.</summary>
        public static Point Place
        {
            get
            {
                Point screen = UiScaler.VirtualSize;
                return new Point(
                    screen.X - (int)(FromRight * GfxMovie.InterfaceScale),
                    screen.Y - (int)(FromBottom * GfxMovie.InterfaceScale));
            }
        }

        private void EnsureMovie()
        {
            if (_movie != null || !Usable)
                return;
            _load ??= GfxMovie.LoadAsync(MovieName);
            if (!_load.IsCompletedSuccessfully || _load.Result == null)
                return;

            _movie = _load.Result;
            _movie.Find("g_mcTimeCounter")?.MoveTo(0f, 0f);
            _window = _movie.Find("g_mcTimeCounter.mcTimeCounter");
        }

        public void Draw(SpriteBatch spriteBatch, Point origin, float alpha, string title, int seconds)
        {
            EnsureMovie();
            if (_movie == null || _window == null)
                return;

            seconds = Math.Clamp(seconds, 0, 99 * 60 + 59);
            int minutes = seconds / 60, rest = seconds % 60;
            int[] values = { minutes / 10, minutes % 10, rest / 10, rest % 10 };
            for (int i = 0; i < Digits.Length; i++)
                _window.Find(Digits[i])?.GotoFrame(values[i]);

            if (_window.Find("TimeCounterTitle.textField") is { } field)
                field.Text = title;

            const float scale = GfxMovie.InterfaceScale;
            _movie.Draw(spriteBatch, new GfxMatrix(scale, 0f, 0f, scale, origin.X, origin.Y), alpha);
        }
    }
}

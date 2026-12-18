#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// Window art of the game for the windows which have no file of their own in Data/Interface/GFx: the frame and
    /// the button of the message window (Popups) at any size, and the close button of the small windows
    /// (FriendWindow). With the Original interface the shared drawing helpers use it in place of the client's own art.
    /// </summary>
    public static class GfxChrome
    {
        private const float Scale = GfxMovie.InterfaceScale;
        private const string PopupMovie = "Popups", PopupWindow = "popups._common";
        private const string CloseMovie = "FriendWindow", CloseWindow = "g_mcFriendWindow.mcTalkWindow";

        // The part of the frame between its corners and its two lines, which is stretched (see OriginalPopup).
        private static readonly GfxRect FrameGrid = new(16f, 50f, 290f, 128f);
        private static readonly string[] PopupParts = { "_title", "_msg", "_btOk", "_btYesNo", "_btOkCancel" };

        /// <summary>Size of the texts of the game's windows on screen.</summary>
        public const float TextSize = 12f * Scale * 0.86f;

        /// <summary>Room the frame keeps above its upper line and below its lower one, in virtual units.</summary>
        public const int TitleBand = 38, ButtonBand = 50;

        public static readonly Color Gold = new(255, 192, 0);
        public static readonly Color Words = new(225, 215, 195);
        public static readonly Color Dim = new(120, 115, 105);

        private static bool? _available;
        private static Task<GfxMovie?>? _frameLoad, _buttonLoad, _closeLoad;
        private static GfxMovie? _frameMovie, _buttonMovie, _closeMovie;
        private static GfxNode? _frame, _button, _close;
        private static GfxRect _frameBox, _buttonBox, _closeBox;
        private static float _frameScale = 1f;

        /// <summary>True when the Original interface is on and the art is ready to draw.</summary>
        public static bool Ready
        {
            get
            {
                if (UiThemeManager.CurrentId != UiThemeId.Original || !(_available ??= GfxMovie.Exists(PopupMovie) && GfxMovie.Exists(CloseMovie)))
                    return false;
                if (_frame != null && _button != null && _close != null)
                    return true;

                _frameLoad ??= GfxMovie.LoadAsync(PopupMovie);
                _buttonLoad ??= GfxMovie.LoadAsync(PopupMovie);
                _closeLoad ??= GfxMovie.LoadAsync(CloseMovie);
                if (!_frameLoad.IsCompleted || !_buttonLoad.IsCompleted || !_closeLoad.IsCompleted)
                    return false;
                if (!_frameLoad.IsCompletedSuccessfully || !_buttonLoad.IsCompletedSuccessfully || !_closeLoad.IsCompletedSuccessfully
                    || _frameLoad.Result == null || _buttonLoad.Result == null || _closeLoad.Result == null)
                {
                    _available = false;
                    return false;
                }

                _frameMovie = _frameLoad.Result;
                _buttonMovie = _buttonLoad.Result;
                _closeMovie = _closeLoad.Result;
                _available = PrepareFrame() && PrepareButton() && PrepareClose();
                return _available == true;
            }
        }

        /// <summary>The empty frame of the message window on <paramref name="rect"/> (virtual units).</summary>
        public static void DrawWindow(SpriteBatch spriteBatch, Rectangle rect, float alpha = 1f)
        {
            if (!Ready || rect.Width <= 0 || rect.Height <= 0)
                return;

            // The art of the frame is see-through: a dark ground keeps what is written in it readable.
            if (GraphicsManager.Instance.Pixel is { } pixel)
                spriteBatch.Draw(pixel, new Rectangle(rect.X + 5, rect.Y + 5, rect.Width - 10, rect.Height - 10), Color.Black * (0.82f * alpha));

            float fx = rect.Width / Scale / _frameBox.Width, fy = rect.Height / Scale / _frameBox.Height;
            _frame!.ScalingGrid = FrameGrid;
            _frame.SetScale(_frameScale * fx, _frameScale * fy);
            _frameMovie!.Draw(spriteBatch,
                new GfxMatrix(Scale, 0f, 0f, Scale, rect.X - _frameBox.Left * fx * Scale, rect.Y - _frameBox.Top * fy * Scale), alpha);
        }

        /// <summary>The button of the message window on <paramref name="rect"/>, with its words.</summary>
        public static void DrawButton(SpriteBatch spriteBatch, Rectangle rect, string? text, bool hovered, bool enabled, float alpha = 1f, bool pressed = false)
        {
            if (!Ready || rect.Width <= 0 || rect.Height <= 0)
                return;

            _button!.GotoLabel(!enabled ? "disabled" : hovered ? (pressed ? "down" : "over") : "up");
            HideWords(_button);
            Place(_buttonMovie!, _buttonBox, rect, spriteBatch, alpha);
            if (string.IsNullOrEmpty(text))
                return;

            text = Caption(text);
            Vector2 size = OrnateDraw.Measure(text, TextSize);
            var at = new Vector2(rect.X + (rect.Width - size.X) / 2f, rect.Y + (rect.Height - size.Y) / 2f);
            OrnateDraw.Text(spriteBatch, text, at, TextSize, !enabled ? Dim : hovered ? Color.White : Words, alpha);
        }

        /// <summary>The close button of the game's small windows on <paramref name="rect"/>.</summary>
        public static void DrawClose(SpriteBatch spriteBatch, Rectangle rect, bool hovered, float alpha = 1f)
        {
            if (!Ready || rect.Width <= 0 || rect.Height <= 0)
                return;
            _close!.GotoLabel(hovered ? "over" : "up");

            // The button keeps its own shape: it is fitted into the box and centred.
            float side = Math.Min(rect.Width, rect.Height);
            float width = _closeBox.Width >= _closeBox.Height ? side : side * _closeBox.Width / _closeBox.Height;
            float height = _closeBox.Height >= _closeBox.Width ? side : side * _closeBox.Height / _closeBox.Width;
            var box = new Rectangle((int)(rect.X + (rect.Width - width) / 2f), (int)(rect.Y + (rect.Height - height) / 2f), (int)width, (int)height);
            Place(_closeMovie!, _closeBox, box, spriteBatch, alpha);
        }

        /// <summary>
        /// The game writes its captions as "Register", the client's own windows as "REGISTER": words in capitals
        /// are put back to the game's way. Other texts are left as they are.
        /// </summary>
        public static string Caption(string text)
        {
            if (text.Length < 3)
                return text;
            bool letters = false;
            foreach (char c in text)
            {
                if (char.IsLower(c))
                    return text;
                letters |= char.IsUpper(c);
            }

            if (!letters)
                return text;
            var words = text.ToLowerInvariant().ToCharArray();
            bool start = true;
            for (int i = 0; i < words.Length; i++)
            {
                if (start && char.IsLetter(words[i]))
                    words[i] = char.ToUpperInvariant(words[i]);
                start = !char.IsLetter(words[i]) && words[i] != '\'';
            }

            string result = new string(words);
            foreach (string small in SmallWords)
                result = result.Replace(" " + char.ToUpperInvariant(small[0]) + small[1..] + " ", " " + small + " ");
            return result;
        }

        private static readonly string[] SmallWords = { "of", "the", "to", "and", "in", "for" };

        /// <summary>Draws a movie so that <paramref name="box"/> of its stage lies on <paramref name="rect"/>.</summary>
        private static void Place(GfxMovie movie, in GfxRect box, Rectangle rect, SpriteBatch spriteBatch, float alpha)
        {
            float sx = rect.Width / box.Width, sy = rect.Height / box.Height;
            movie.Draw(spriteBatch, new GfxMatrix(sx, 0f, 0f, sy, rect.X - box.Left * sx, rect.Y - box.Top * sy), alpha);
        }

        private static bool PrepareFrame()
        {
            GfxNode? window = Isolate(_frameMovie!, PopupWindow, toOrigin: true);
            if (window == null)
                return false;
            foreach (string part in PopupParts)
            {
                if (window.Find(part) is { } node)
                    node.Visible = false;
            }

            _frameScale = MathF.Abs(window.Matrix.A) > 0.001f ? MathF.Abs(window.Matrix.A) : 1f;
            _frame = window;
            return StageBox(window, out _frameBox) && _frameBox.Width > 1f && _frameBox.Height > 1f;
        }

        private static bool PrepareButton()
        {
            GfxNode? window = Isolate(_buttonMovie!, PopupWindow, toOrigin: true);
            GfxNode? button = window?.Find("_btOk.btOk");
            if (window == null || button == null)
                return false;
            OnlyThis(button, window);
            button.GotoLabel("up");
            HideWords(button);
            _button = button;
            return StageBox(button, out _buttonBox) && _buttonBox.Width > 1f && _buttonBox.Height > 1f;
        }

        private static bool PrepareClose()
        {
            GfxNode? window = Isolate(_closeMovie!, CloseWindow, toOrigin: true);
            GfxNode? button = window?.Find("closeBtn");
            if (window == null || button == null)
                return false;
            OnlyThis(button, window);
            button.GotoLabel("up");
            _close = button;
            return StageBox(button, out _closeBox) && _closeBox.Width > 1f && _closeBox.Height > 1f;
        }

        /// <summary>Finds a window of a file that holds several and hides the others.</summary>
        private static GfxNode? Isolate(GfxMovie movie, string path, bool toOrigin)
        {
            GfxNode? window = movie.Find(path) ?? movie.Root.FindDeep(path);
            for (GfxNode? node = window; node != null; node = node.Parent)
            {
                if (toOrigin)
                    node.MoveTo(0f, 0f);
                HideSiblings(node);
            }

            return window;
        }

        /// <summary>Leaves only <paramref name="node"/> visible inside <paramref name="within"/>.</summary>
        private static void OnlyThis(GfxNode node, GfxNode within)
        {
            for (GfxNode? step = node; step != null && !ReferenceEquals(step, within); step = step.Parent)
                HideSiblings(step);
        }

        private static void HideSiblings(GfxNode node)
        {
            if (node.Parent == null)
                return;
            foreach (GfxNode sibling in node.Parent.Children)
            {
                if (!ReferenceEquals(sibling, node))
                    sibling.Visible = false;
            }
        }

        /// <summary>The words of a button of the file are written by the caller, in the size the box has on screen.</summary>
        private static void HideWords(GfxNode button)
        {
            if (button.Find("textField") is { } words)
                words.Visible = false;
        }

        private static bool StageBox(GfxNode node, out GfxRect box)
        {
            if (!node.TryGetLocalBounds(out GfxRect local))
            {
                box = default;
                return false;
            }

            GfxMatrix matrix = node.StageMatrix();
            (float x0, float y0) = matrix.Apply(local.Left, local.Top);
            (float x1, float y1) = matrix.Apply(local.Right, local.Bottom);
            box = new GfxRect(MathF.Min(x0, x1), MathF.Min(y0, y1), MathF.Max(x0, x1), MathF.Max(y0, y1));
            return true;
        }
    }
}

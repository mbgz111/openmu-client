#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Common;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Friends
{
    /// <summary>
    /// Shared chrome and input plumbing of the messenger windows (friends, letters, chat):
    /// personal-shop window style, draggable header, close button, Esc to close and text field focus.
    /// </summary>
    public abstract class MessengerWindowBase : UIControl
    {
        protected const int Pad = 14;
        protected const int HeaderHeight = 48;

        private readonly List<TextFieldControl> _fields = new();
        private TextFieldControl? _focusedField;
        private bool _isDragging;
        private Point _dragOffset;
        private bool _closeHovered;

        // Original interface: the small window of Data/Interface/GFx/FriendWindow with the content of the window in it.
        private const string OriginalMovie = "FriendWindow";
        private static readonly Point OriginalStage = new(425, 278);
        private static readonly Rectangle OriginalTitleBar = new(12, 12, 355, 25);
        private static bool? _originalAvailable;
        private readonly List<(TextFieldControl Field, int X, int Y, int Width, TextFieldSkin Skin)> _customFields = new();
        private readonly Point _customSize;
        private OriginalFrame? _frame;

        /// <summary>Colours of the texts the windows write into the game's own frame.</summary>
        protected static readonly Color OriginalGold = new(255, 192, 0);
        protected static readonly Color OriginalText = new(171, 171, 171);

        /// <summary>Size of the texts of the file (12 stage pixels) on screen, as the game's own windows draw them.</summary>
        protected const float OriginalTextSize = 12f * GfxMovie.InterfaceScale * 0.86f;

        private const float GameChromeTextScale = 0.78f;

        protected MessengerWindowBase(int width, int height)
        {
            AutoViewSize = false;
            Interactive = true;
            _customSize = new Point(width, height);
            ControlSize = ViewSize = _customSize;
            Visible = false;
        }

        /// <summary>True while the window is drawn with the game's own frame.</summary>
        protected bool Original { get; private set; }

        /// <summary>True from <see cref="Show"/> to <see cref="Hide"/>, also while the window is minimized.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Name the content of the window is exported under in the file ("Content_Send"); null has no original look.</summary>
        protected virtual string? OriginalContent => null;

        /// <summary>Adds the buttons of the content ("content.btnSend") to the game's own frame; called once.</summary>
        protected virtual void BuildOriginal(GfxWindowControl frame) { }

        /// <summary>Places the text fields for the look in use; the base has already put them back where they were added.</summary>
        protected virtual void LayoutFields(bool original) { }

        /// <summary>Per-frame state with the game's own frame (in place of <see cref="UpdateContent"/>).</summary>
        protected virtual void UpdateOriginal(GameTime gameTime, bool mouseInside, int wheel) { }

        /// <summary>Texts of the window over the game's own frame, drawn above the text fields.</summary>
        protected virtual void DrawOriginal(SpriteBatch sb, GameTime gameTime) { }

        /// <summary>False for a field that only collects the keys and is drawn by the window itself.</summary>
        protected virtual bool DrawsField(TextFieldControl field) => true;

        /// <summary>A box of the stage of the file on screen.</summary>
        protected Rectangle OriginalBox(Rectangle stage)
        {
            Rectangle units = GfxTextInput.ToUnits(stage);
            return new Rectangle(DisplayRectangle.X + units.X, DisplayRectangle.Y + units.Y, units.Width, units.Height);
        }

        /// <summary>Writes a line at a place of the stage of the file, in the font of the game's own windows.</summary>
        protected void DrawOriginalText(SpriteBatch sb, string? text, float stageX, float stageY, Color color)
        {
            if (string.IsNullOrEmpty(text))
                return;
            var position = new Vector2(DisplayRectangle.X + stageX * GfxMovie.InterfaceScale, DisplayRectangle.Y + stageY * GfxMovie.InterfaceScale);
            PlayerShopUi.DrawText(sb, text, position, color, OriginalTextSize, Alpha);
        }

        private bool OriginalUsable =>
            OriginalContent != null && UiThemeManager.CurrentId == UiThemeId.Original
            && (_originalAvailable ??= GfxMovie.Exists(OriginalMovie));

        private void ApplyLook()
        {
            bool original = OriginalUsable;
            if (original && _frame == null)
            {
                _frame = new OriginalFrame(this, OriginalContent!);
                BuildOriginal(_frame);
                Controls.Add(_frame);
            }

            Original = original;
            if (_frame != null)
                _frame.Visible = original;

            if (original)
            {
                Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, OriginalStage.X, OriginalStage.Y));
                ControlSize = ViewSize = new Point(size.Width, size.Height);
            }
            else
            {
                ControlSize = ViewSize = _customSize;
                foreach ((TextFieldControl field, int x, int y, int width, TextFieldSkin skin) in _customFields)
                {
                    field.X = x;
                    field.Y = y;
                    field.ViewSize = new Point(width, 24);
                    field.Skin = skin;
                    field.FontSize = 12f;
                    field.TextColor = ModernHudTheme.TextWhite;
                    field.BackgroundColor = ModernHudTheme.SlotBg;
                    field.BorderColor = ModernHudTheme.BorderInner;
                    field.BorderThickness = 1;
                }
            }

            LayoutFields(original);
        }

        /// <summary>Hides the window without closing it; the list of windows of the friend window brings it back.</summary>
        public void Minimize()
        {
            BlurField();
            _isDragging = false;
            Visible = false;
        }

        /// <summary>Shows a minimized window again.</summary>
        public void Restore()
        {
            Visible = true;
            BringToFront();
        }

        private sealed class OriginalFrame : GfxWindowControl
        {
            private readonly string _content;

            public OriginalFrame(MessengerWindowBase owner, string content)
                : base(OriginalMovie, "g_mcFriendWindow.mcTalkWindow", OriginalStage)
            {
                _content = content;
                Solo = true;
                Hide("resizeBtn");
                AddButton("closeBtn", null, owner.Hide);
                AddButton("minimumBtn", null, owner.Minimize);
            }

            protected override void OnLoaded()
            {
                if (Window == null || Movie?.Attach(Window, _content, "content", 0f, 0f) is not { } content)
                    return;

                // The scroll bars and labels of the file are stretched by its scripts; the window writes its texts itself.
                foreach (GfxNode child in content.Children)
                {
                    if (child.Name is "_sb" or "tfSubTitle" or "tfReceiveName" or "txtTitle")
                        child.Visible = false;
                }
            }
        }

        protected int WindowWidth => ViewSize.X;
        protected int WindowHeight => ViewSize.Y;
        protected Point MousePosition { get; private set; }
        protected bool LeftPressed { get; private set; }
        protected bool RightPressed { get; private set; }

        protected abstract string Title { get; }
        protected virtual string? Subtitle => null;

        private Rectangle CloseLocal => new(WindowWidth - 34, 12, 22, 22);

        public virtual void Show()
        {
            if (!IsOpen || Original != OriginalUsable)
                ApplyLook();
            IsOpen = true;
            Visible = true;
            BringToFront();
        }

        public virtual void Hide()
        {
            BlurField();
            _isDragging = false;
            IsOpen = false;
            Visible = false;
        }

        public virtual void Toggle()
        {
            if (Visible) Hide();
            else Show();
        }

        protected Rectangle Translate(Rectangle local)
            => new(DisplayRectangle.X + local.X, DisplayRectangle.Y + local.Y, local.Width, local.Height);

        // ─────────────────────────────── Fields ───────────────────────────────

        protected TextFieldControl AddField(int x, int y, int width, int maxLength)
        {
            var field = TextFieldControl.Create();
            field.X = x;
            field.Y = y;
            field.ViewSize = new Point(width, 24);
            field.FontSize = 12f;
            field.TextColor = ModernHudTheme.TextWhite;
            field.BackgroundColor = ModernHudTheme.SlotBg;
            field.BorderColor = ModernHudTheme.BorderInner;
            field.BorderThickness = 1;
            field.ValueChanged += (_, _) => LimitLength(field, maxLength);
            _customFields.Add((field, x, y, width, field.Skin));
            _fields.Add(field);
            Controls.Add(field);
            return field;
        }

        private static void LimitLength(TextFieldControl field, int maxBytes)
        {
            string value = field.Value;
            if (Encoding.UTF8.GetByteCount(value) <= maxBytes) return;
            while (value.Length > 0 && Encoding.UTF8.GetByteCount(value) > maxBytes)
                value = value[..^1];
            field.Value = value;
        }

        protected bool IsFocused(TextFieldControl field) => _focusedField == field;

        protected void FocusField(TextFieldControl field)
        {
            if (_focusedField != null && _focusedField != field) BlurField();
            _focusedField = field;
            EnsureFieldFocus();
        }

        protected void BlurField()
        {
            if (_focusedField == null) return;
            var field = _focusedField;
            _focusedField = null;
            field.Blur();
            if (Scene?.FocusControl == field) Scene.FocusControl = null;
        }

        private void EnsureFieldFocus()
        {
            if (_focusedField is not { } field) return;
            if (!Visible || !field.Visible)
            {
                BlurField();
                return;
            }
            if (!field.IsFocused) field.Focus();
            if (Scene != null && Scene.FocusControl != field) Scene.FocusControl = field;
        }

        // ─────────────────────────────── Update ───────────────────────────────

        public override void Update(GameTime gameTime)
        {
            // Re-assert before the fields update so their keyboard polling sees the focus this frame.
            if (Visible) EnsureFieldFocus();
            base.Update(gameTime);
            if (!Visible) return;

            if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
            {
                Scene?.ConsumeKeyboardEscape();
                if (_focusedField != null) BlurField();
                else Hide();
                return;
            }

            var mouse = MuGame.Instance.UiMouseState;
            var previous = MuGame.Instance.PrevUiMouseState;
            MousePosition = mouse.Position;
            bool leftDown = mouse.LeftButton == ButtonState.Pressed;
            LeftPressed = leftDown && previous.LeftButton == ButtonState.Released;
            RightPressed = mouse.RightButton == ButtonState.Pressed && previous.RightButton == ButtonState.Released;

            if (!Original)
            {
                foreach (var field in _fields)
                    field.BorderColor = _focusedField == field ? ModernHudTheme.AccentBright : ModernHudTheme.BorderInner;
            }

            if (_isDragging)
            {
                if (leftDown) { X = MousePosition.X - _dragOffset.X; Y = MousePosition.Y - _dragOffset.Y; }
                else _isDragging = false;
                return;
            }

            _closeHovered = !Original && Translate(CloseLocal).Contains(MousePosition);
            bool inside = DisplayRectangle.Contains(MousePosition);
            int wheel = inside ? mouse.ScrollWheelValue - previous.ScrollWheelValue : 0;

            if (Original)
                UpdateOriginal(gameTime, inside, wheel);
            else
                UpdateContent(gameTime, inside, wheel);

            if (!inside || (!LeftPressed && !RightPressed)) return;
            Scene?.SetMouseInputConsumed();
            if (!LeftPressed) return;

            foreach (var field in _fields)
            {
                if (field.Visible && field.DisplayRectangle.Contains(MousePosition))
                {
                    FocusField(field);
                    return;
                }
            }

            if (_closeHovered) { Hide(); return; }
            if (!Original && HandleClick()) return;
            BlurField();

            Rectangle header = Original ? OriginalBox(OriginalTitleBar) : Translate(new Rectangle(0, 0, WindowWidth, HeaderHeight));
            if (header.Contains(MousePosition))
            {
                _isDragging = true;
                _dragOffset = new Point(MousePosition.X - X, MousePosition.Y - Y);
                Align = ControlAlign.None;
            }
        }

        /// <summary>Per-frame hover state; <paramref name="wheel"/> is the mouse wheel delta inside the window.</summary>
        protected virtual void UpdateContent(GameTime gameTime, bool mouseInside, int wheel) { }

        /// <summary>Left click inside the window (not on a field or the close button). Return true when handled.</summary>
        protected virtual bool HandleClick() => false;

        // ─────────────────────────────── Draw ───────────────────────────────

        public override void Draw(GameTime gameTime)
        {
            if (!Visible || Status != GameControlStatus.Ready) return;
            var sb = GraphicsManager.Instance.Sprite;
            if (sb == null || GraphicsManager.Instance.Pixel == null) return;

            if (Original && _frame != null)
            {
                _frame.Draw(gameTime);
                foreach (var field in _fields)
                {
                    if (field.Visible && DrawsField(field))
                        field.Draw(gameTime);
                }

                var texts = PlayerShopUi.BeginUiBatch();
                try
                {
                    DrawOriginal(sb, gameTime);
                }
                finally
                {
                    texts?.Dispose();
                }

                return;
            }

            var scope = PlayerShopUi.BeginUiBatch();
            try
            {
                PlayerShopUi.DrawWindow(sb, DisplayRectangle, Alpha);
                PlayerShopUi.DrawHeader(sb, Translate(new Rectangle(0, 0, WindowWidth, HeaderHeight)), Title, Subtitle, Alpha);
                PlayerShopUi.DrawCloseButton(sb, Translate(CloseLocal), _closeHovered, Alpha);

                // Inside the frame of the game the words have the size of the game's own windows.
                PlayerShopUi.TextScale = PlayerShopUi.GameChrome ? GameChromeTextScale : 1f;
                DrawContent(sb, gameTime);
            }
            finally
            {
                PlayerShopUi.TextScale = 1f;
                scope?.Dispose();
            }

            base.Draw(gameTime);

            var overlay = PlayerShopUi.BeginUiBatch();
            try
            {
                PlayerShopUi.TextScale = PlayerShopUi.GameChrome ? GameChromeTextScale : 1f;
                DrawOverlay(sb, gameTime);
            }
            finally
            {
                PlayerShopUi.TextScale = 1f;
                overlay?.Dispose();
            }
        }

        /// <summary>Window body, drawn below the text fields.</summary>
        protected abstract void DrawContent(SpriteBatch sb, GameTime gameTime);

        /// <summary>Drawn above the text fields (placeholders, multi-line editors).</summary>
        protected virtual void DrawOverlay(SpriteBatch sb, GameTime gameTime) { }

        protected void DrawPlaceholder(SpriteBatch sb, TextFieldControl field, string text)
        {
            if (field.Value.Length == 0 && !field.IsFocused && field.Visible)
                PlayerShopUi.DrawText(sb, text, new Vector2(field.DisplayRectangle.X + 6, field.DisplayRectangle.Y + 5),
                    ModernHudTheme.TextGray * 0.7f, 11f, Alpha, shadow: false);
        }

        /// <summary>Word-wraps text (honouring '\n') to the given pixel width.</summary>
        protected static List<string> WrapText(string text, float size, float maxWidth)
        {
            var lines = new List<string>();
            foreach (string paragraph in (text ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
            {
                var line = new StringBuilder();
                foreach (string word in paragraph.Split(' '))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;
                    if (PlayerShopUi.Measure(candidate, size).X <= maxWidth)
                    {
                        line.Clear().Append(candidate);
                        continue;
                    }

                    if (line.Length > 0) lines.Add(line.ToString());
                    line.Clear();
                    // Break words longer than a line.
                    string rest = word;
                    while (rest.Length > 0 && PlayerShopUi.Measure(rest, size).X > maxWidth)
                    {
                        int cut = rest.Length - 1;
                        while (cut > 1 && PlayerShopUi.Measure(rest[..cut], size).X > maxWidth) cut--;
                        lines.Add(rest[..cut]);
                        rest = rest[cut..];
                    }
                    line.Append(rest);
                }
                lines.Add(line.ToString());
            }
            return lines;
        }

        /// <summary>Draws a scrollable list of rows and returns nothing; rows are laid out by the caller.</summary>
        protected void DrawScrollBar(SpriteBatch sb, Rectangle track, int scroll, int visible, int total)
        {
            if (total <= visible) return;
            var pixel = GraphicsManager.Instance.Pixel;
            int thumbHeight = Math.Max(16, track.Height * visible / total);
            int maxScroll = total - visible;
            int thumbY = track.Y + (track.Height - thumbHeight) * scroll / Math.Max(1, maxScroll);
            sb.Draw(pixel, new Rectangle(track.Right - 3, track.Y, 2, track.Height), ModernHudTheme.BorderInner * 0.4f * Alpha);
            sb.Draw(pixel, new Rectangle(track.Right - 4, thumbY, 4, thumbHeight), ModernHudTheme.AccentBright * Alpha);
        }
    }
}

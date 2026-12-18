using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Common;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Helpers;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI
{
    /// <summary>
    /// The game's own message frame (Original interface): <c>_view</c> of <c>Data/Interface/GFx/Chat</c>, the
    /// title strip that changes the height, the scroll bar on the left and the "newest message" button. The frame
    /// is shown by the bar's frame button; without it only the lines are written over the world.
    /// </summary>
    public partial class ChatLogWindow
    {
        // Stage pixels of the file.
        private const int OriginalStageWidth = 420;
        private const int OriginalTitleHeight = 20;
        private const int OriginalLineHeight = 14;
        private const int OriginalBodyPadding = 3;
        private const int OriginalTextLeft = 27;
        private const int OriginalTextRight = 388;
        private const float OriginalTextSize = 12f * GfxMovie.InterfaceScale * 0.86f;

        private OriginalView _originalView;
        private int _resizeStartY;
        private int _resizeStartLines;

        private static bool IsOriginal => ChatInputBoxControl.IsOriginal;

        private static float OriginalClientWidth => (OriginalTextRight - OriginalTextLeft) * GfxMovie.InterfaceScale;

        /// <summary>Height of the message area in stage pixels for the lines shown now.</summary>
        private int OriginalBodyHeight => _showingLines * OriginalLineHeight + OriginalBodyPadding * 2;

        private void UpdateOriginalLayout()
        {
            if (_originalView == null)
            {
                _originalView = new OriginalView(this) { Visible = false };
                Controls.Add(_originalView);
            }

            Width = (int)MathF.Round(OriginalStageWidth * GfxMovie.InterfaceScale);
            _lineHeight = OriginalLineHeight * GfxMovie.InterfaceScale;

            int stageHeight = OriginalTitleHeight + OriginalBodyHeight;
            int oldHeight = ViewSize.Y;
            int newHeight = (int)MathF.Round(stageHeight * GfxMovie.InterfaceScale);
            ViewSize = new Point(Width, newHeight);
            ControlSize = ViewSize;
            // The bottom edge stays where it is when the height changes.
            Y -= newHeight - oldHeight;

            _originalView.ControlSize = _originalView.ViewSize = new Point(OriginalStageWidth, stageHeight);
            _originalView.Visible = _showFrame;
            _scrollBarArea = _scrollThumbArea = _resizeHandleArea = Rectangle.Empty;
        }

        private void UpdateOriginal()
        {
            _originalView.Visible = _showFrame;
            if (!_showFrame)
            {
                _isDraggingScrollbar = _isDraggingResize = false;
                return;
            }

            var mouse = MuGame.Instance.UiMouseState;
            var previous = MuGame.Instance.PrevUiMouseState;
            bool down = mouse.LeftButton == ButtonState.Pressed;
            bool pressed = down && previous.LeftButton == ButtonState.Released;
            bool inside = DisplayRectangle.Contains(mouse.Position);

            if (inside && mouse.ScrollWheelValue != previous.ScrollWheelValue)
            {
                int delta = mouse.ScrollWheelValue - previous.ScrollWheelValue;
                int lines = delta / SCROLL_WHEEL_STEP;
                _scrollOffset += lines == 0 ? Math.Sign(delta) : lines;
                ClampScrollOffset();
                Scene?.SetMouseInputConsumed();
            }

            if (!down)
                _isDraggingScrollbar = _isDraggingResize = false;

            Rectangle thumb = _originalView.ThumbBounds;
            Rectangle track = _originalView.TrackBounds;
            if (pressed && inside)
            {
                if (_originalView.Title.Hovered)
                {
                    _isDraggingResize = true;
                    _resizeStartY = mouse.Y;
                    _resizeStartLines = _showingLines;
                }
                else if (thumb.Contains(mouse.Position))
                {
                    _isDraggingScrollbar = true;
                    _dragStartOffsetY = mouse.Y - thumb.Y;
                }
                else if (track.Contains(mouse.Position))
                {
                    // A click on the track turns a page towards the pointer.
                    _scrollOffset += mouse.Y < thumb.Y ? _showingLines : -_showingLines;
                    ClampScrollOffset();
                }
            }

            if (_isDraggingResize && _lineHeight > 0f)
            {
                SetShowingLines(_resizeStartLines + (int)MathF.Round((_resizeStartY - mouse.Y) / _lineHeight));
            }
            else if (_isDraggingScrollbar)
            {
                int max = Math.Max(0, _messages[_currentViewType].Count - _showingLines);
                int travel = track.Height - thumb.Height;
                if (max > 0 && travel > 0)
                {
                    float ratio = Math.Clamp((mouse.Y - _dragStartOffsetY - track.Y) / travel, 0f, 1f);
                    _scrollOffset = (int)MathF.Round(max * (1f - ratio));
                }
            }

            if (inside || _isDraggingResize || _isDraggingScrollbar)
                Scene?.SetMouseInputConsumed();
        }

        private void DrawOriginal(GameTime gameTime)
        {
            if (_showFrame)
                _originalView.Draw(gameTime);

            var messages = _messages[_currentViewType];
            if (messages.Count == 0)
                return;

            SpriteBatch spriteBatch = GraphicsManager.Instance.Sprite;
            float scale = GfxMovie.InterfaceScale;
            int first = Math.Max(0, messages.Count - _showingLines - _scrollOffset);
            int last = Math.Min(messages.Count - 1, first + _showingLines - 1);
            // Fewer lines than the frame holds stand at the bottom, next to the bar.
            int row = _showingLines - (last - first + 1);
            float x = DisplayRectangle.X + OriginalTextLeft * scale;
            float top = DisplayRectangle.Y + (OriginalTitleHeight + OriginalBodyPadding) * scale;

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            for (int i = first; i <= last; i++, row++)
            {
                ChatMessage message = messages[i];
                var position = new Vector2(x, top + row * OriginalLineHeight * scale);
                PlayerShopUi.DrawText(spriteBatch, message.DisplayText, position, OriginalMessageColor(message.Type), OriginalTextSize, Alpha);
            }
        }

        /// <summary>The colours the game gives the kinds of message; the lines carry no coloured strip here.</summary>
        private static Color OriginalMessageColor(MessageType type) => type switch
        {
            MessageType.Whisper => new Color(255, 200, 50),
            MessageType.System => new Color(100, 150, 255),
            MessageType.Error => new Color(255, 30, 0),
            MessageType.Party => new Color(0, 200, 255),
            MessageType.Guild => new Color(0, 255, 150),
            MessageType.Union => new Color(200, 200, 0),
            MessageType.Gens => new Color(150, 200, 100),
            MessageType.GM => new Color(250, 200, 50),
            MessageType.Info => Color.Goldenrod,
            _ => new Color(230, 230, 230),
        };

        private sealed class OriginalView : GfxWindowControl
        {
            // Parts of the scroll bar of the file (stage pixels).
            private const float ArrowHeight = 17f;
            private const float TrackArtHeight = 86f;
            private const float ThumbArtHeight = 41f;
            private const float BackgroundArtHeight = 83f;
            private const float BackgroundArtScaleX = 6.56f;

            private readonly ChatLogWindow _owner;
            private readonly GfxWindowButton _newest;
            private GfxNode _background;
            private GfxNode _bar;
            private GfxNode _track;
            private GfxNode _thumb;
            private GfxNode _downArrow;

            public OriginalView(ChatLogWindow owner)
                : base(OriginalMovieName, "_view", new Point(OriginalStageWidth, OriginalTitleHeight + 90))
            {
                _owner = owner;
                Solo = true;
                Title = AddButton("_btTitle", null, null);
                AddButton("_sb.upArrow", null, () => Scroll(1));
                AddButton("_sb.downArrow", null, () => Scroll(-1));
                _newest = AddButton("_btScrollDown", null, () => Scroll(-int.MaxValue / 2));
                Hide("_textView");
            }

            /// <summary>The strip above the messages: dragging it changes how many lines are shown.</summary>
            public GfxWindowButton Title { get; }

            public Rectangle ThumbBounds => _thumb == null ? Rectangle.Empty : GfxMovie.BoundsOf(_thumb, StageTransform);

            public Rectangle TrackBounds => _track == null ? Rectangle.Empty : GfxMovie.BoundsOf(_track, StageTransform);

            private const string OriginalMovieName = "Chat";

            private void Scroll(int lines)
            {
                _owner._scrollOffset = Math.Max(0, _owner._scrollOffset + lines);
                _owner.ClampScrollOffset();
            }

            protected override void OnLoaded()
            {
                _background = Resolve("_bg");
                _bar = Resolve("_sb");
                _track = _bar?.Find("track");
                _thumb = _bar?.Find("thumb");
                _downArrow = _bar?.Find("downArrow");
                // The file keeps the bar squeezed to half its height; the parts are laid out here instead.
                _bar?.SetScale(1f, 1f);
                Arrange();
            }

            protected override void OnBeforeDraw() => Arrange();

            public override void Update(GameTime gameTime)
            {
                _newest.Visible = _owner._scrollOffset > 0;
                base.Update(gameTime);
                if (Ready)
                    Arrange();
            }

            private void Arrange()
            {
                float body = _owner.OriginalBodyHeight;
                if (_background != null)
                {
                    _background.SetScale(BackgroundArtScaleX, body / BackgroundArtHeight);
                    _background.MoveTo(0f, OriginalTitleHeight);
                    _background.Alpha = Math.Clamp(_owner._backgroundAlpha + 0.2f, 0.2f, 1f);
                }

                if (_newest.Node is { } newest)
                    newest.MoveTo(390f, OriginalTitleHeight + body - 22f);

                if (_bar == null || _track == null || _thumb == null || _downArrow == null)
                    return;

                float height = body - 2f;
                float travel = Math.Max(1f, height - 2f * ArrowHeight);
                _bar.MoveTo(3f, OriginalTitleHeight + 1f);
                _track.SetScale(1f, travel / TrackArtHeight);
                _track.MoveTo(_track.X, ArrowHeight);
                _downArrow.MoveTo(_downArrow.X, height - ArrowHeight);

                int count = _owner._messages[_owner._currentViewType].Count;
                int max = Math.Max(0, count - _owner._showingLines);
                // The thumb keeps its art height where the track is long enough and shrinks on a short one.
                float thumbHeight = Math.Min(ThumbArtHeight, travel * 0.6f);
                float ratio = max == 0 ? 0f : _owner._scrollOffset / (float)max;
                _thumb.SetScale(1f, thumbHeight / ThumbArtHeight);
                _thumb.MoveTo(_thumb.X, ArrowHeight + (travel - thumbHeight) * (1f - ratio));
            }
        }
    }
}

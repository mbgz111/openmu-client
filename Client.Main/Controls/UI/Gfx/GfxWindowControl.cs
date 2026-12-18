#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Helpers;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>A button of a window of the game data: an instance with the frames up, over, down and disabled.</summary>
    public sealed class GfxWindowButton
    {
        internal GfxWindowButton(string path, string? caption, Action? onClick)
        {
            Path = path;
            Caption = caption;
            OnClick = onClick;
        }

        /// <summary>Instance path below the window ("btnClose", "mcFrame.btnOk"); empty = the window itself is the button.</summary>
        public string Path { get; }

        /// <summary>Text of the caption field of the button; null leaves the button without text.</summary>
        public string? Caption { get; set; }

        /// <summary>Name of the caption field inside the button.</summary>
        public string CaptionField { get; set; } = "textField";

        public Action? OnClick { get; set; }

        /// <summary>Run by a click with the right button (slots that are emptied that way).</summary>
        public Action? OnRightClick { get; set; }
        public bool Enabled { get; set; } = true;
        public bool Visible { get; set; } = true;

        /// <summary>Shows the "selected_" frames (tabs, toggles).</summary>
        public bool Selected { get; set; }

        public bool Hovered { get; internal set; }
        public GfxNode? Node { get; internal set; }

        /// <summary>Free for the owner of the button (what it stands for).</summary>
        public object? Tag { get; set; }

        /// <summary>Box of the button on screen (virtual UI units), valid after the first update.</summary>
        public Rectangle Bounds { get; internal set; }
    }

    /// <summary>
    /// A window drawn from a file of <c>Data/Interface/GFx</c>: loads the file, places the window instance at the
    /// control, keeps the frames of its buttons in step with the pointer, calls their actions and sets the texts.
    /// The layout of the control is the stage of the file; it is drawn at <see cref="GfxMovie.InterfaceScale"/>.
    /// </summary>
    public class GfxWindowControl : UIControl
    {
        private readonly string _movieName;
        private readonly string _windowPath;
        private readonly List<GfxWindowButton> _buttons = new();
        private readonly Dictionary<string, string?> _texts = new();
        private readonly List<string> _hidden = new();

        private Task<GfxMovie?>? _load;
        private GfxMatrix _transform = GfxMatrix.Identity;
        private GfxWindowButton? _pressed;
        private bool _dragging;
        private Point _dragOffset;
        private bool? _available;

        /// <param name="movieName">File name without extension ("SystemMenu").</param>
        /// <param name="windowPath">Instance path of the window on the stage ("g_mcSystemMenu.mcSystemMenu").</param>
        /// <param name="stageSize">Size of the window art in stage pixels.</param>
        public GfxWindowControl(string movieName, string windowPath, Point stageSize)
        {
            _movieName = movieName;
            _windowPath = windowPath;
            Interactive = true;
            AutoViewSize = false;
            ControlSize = stageSize;
            ViewSize = stageSize;
            Scale = GfxMovie.InterfaceScale;
        }

        public GfxMovie? Movie { get; private set; }

        /// <summary>The window instance, once the file is loaded.</summary>
        public GfxNode? Window { get; private set; }

        /// <summary>True when the file exists in the game data.</summary>
        public bool Available => _available ??= GfxMovie.Exists(_movieName);

        public bool Ready => Window != null;

        /// <summary>Offset of the art inside the window instance (stage pixels) that is placed at the control's corner.</summary>
        public Vector2 ArtOrigin { get; set; }

        /// <summary>Instance path of the part that moves the window when dragged (usually "btnDrag"); null = fixed.</summary>
        public string? DragPath { get; set; }

        /// <summary>When false the buttons ignore the pointer and are shown disabled (an operation is in progress).</summary>
        public bool InputEnabled { get; set; } = true;

        public float Opacity { get; set; } = 1f;

        /// <summary>Places the stage of the file on screen (virtual UI units); valid after the first update.</summary>
        protected GfxMatrix StageTransform => _transform;

        /// <summary>
        /// Shows the window alone: the other instances the file keeps beside it (and beside its parents) are hidden.
        /// For files that hold several windows on one stage.
        /// </summary>
        public bool Solo { get; init; }

        public IReadOnlyList<GfxWindowButton> Buttons => _buttons;

        public GfxWindowButton AddButton(string path, string? caption, Action? onClick)
        {
            var button = new GfxWindowButton(path, caption, onClick);
            _buttons.Add(button);
            return button;
        }

        /// <summary>Text of a field ("tfTitle.textField"), applied on every draw.</summary>
        public void SetText(string path, string? text) => _texts[path] = text;

        /// <summary>Hides an instance of the window (parts the scripts of the file only show on demand).</summary>
        public void Hide(string path)
        {
            _hidden.Add(path);
            if (Resolve(path) is { } node)
                node.Visible = false;
        }

        /// <summary>
        /// Instance below the window by path. When the first name is not a direct child (the file wraps it in
        /// unnamed instances), it is searched in the whole window.
        /// </summary>
        protected GfxNode? Resolve(string path)
        {
            if (Window == null)
                return null;
            if (path.Length == 0)
                return Window;
            if (Window.Find(path) is { } direct)
                return direct;

            int dot = path.IndexOf('.');
            GfxNode? first = Window.FindDeep(dot < 0 ? path : path[..dot]);
            return dot < 0 || first == null ? first : first.Find(path[(dot + 1)..]);
        }

        /// <summary>Called once when the file is loaded and <see cref="Window"/> is set.</summary>
        protected virtual void OnLoaded()
        {
        }

        /// <summary>Called before every draw, after the button frames and texts were applied.</summary>
        protected virtual void OnBeforeDraw()
        {
        }

        protected static void PlayClickSound() => SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");

        private void EnsureLoaded()
        {
            if (Movie != null || !Available)
                return;

            _load ??= GfxMovie.LoadAsync(_movieName);
            if (!_load.IsCompletedSuccessfully || _load.Result == null)
                return;

            Movie = _load.Result;
            GfxNode? window = Movie.Find(_windowPath) ?? Movie.Root.FindDeep(_windowPath);
            if (window == null)
            {
                _available = false;
                return;
            }

            // The stage of the file places the window somewhere; the control places it itself.
            for (GfxNode? node = window; node != null; node = node.Parent)
            {
                node.MoveTo(0f, 0f);
                if (!Solo || node.Parent == null)
                    continue;
                foreach (GfxNode sibling in node.Parent.Children)
                {
                    if (!ReferenceEquals(sibling, node))
                        sibling.Visible = false;
                }
            }

            Window = window;
            foreach (string path in _hidden)
            {
                if (Resolve(path) is { } node)
                    node.Visible = false;
            }

            OnLoaded();
        }

        public override void Update(GameTime gameTime)
        {
            EnsureLoaded();
            base.Update(gameTime);
            if (!Visible || Window == null)
                return;

            Point origin = DisplayRectangle.Location;
            float scale = Scale;
            _transform = new GfxMatrix(scale, 0f, 0f, scale, origin.X - ArtOrigin.X * scale, origin.Y - ArtOrigin.Y * scale);

            var mouse = MuGame.Instance.UiMouseState;
            var previous = MuGame.Instance.PrevUiMouseState;
            bool down = mouse.LeftButton == ButtonState.Pressed;
            bool pressed = down && previous.LeftButton == ButtonState.Released;
            bool released = !down && previous.LeftButton == ButtonState.Pressed;
            Point pointer = InputEnabled ? PointerForHitTest(mouse.Position) : new Point(-100000, -100000);

            GfxWindowButton? hovered = null;
            foreach (GfxWindowButton button in _buttons)
            {
                button.Node ??= Resolve(button.Path);
                button.Hovered = false;
                if (button.Node == null)
                    continue;
                button.Node.Visible = button.Visible;
                if (!button.Visible)
                    continue;

                button.Bounds = GfxMovie.BoundsOf(button.Node, _transform);
                if (button.Enabled && InputEnabled && button.Bounds.Contains(pointer) && IsShown(button.Node))
                {
                    button.Hovered = true;
                    hovered = button;
                }
            }

            if (pressed)
                _pressed = hovered;
            if (hovered?.OnRightClick != null && mouse.RightButton == ButtonState.Released
                && previous.RightButton == ButtonState.Pressed)
            {
                PlayClickSound();
                hovered.OnRightClick();
                return;
            }

            if (released)
            {
                GfxWindowButton? clicked = _pressed != null && ReferenceEquals(_pressed, hovered) ? hovered : null;
                _pressed = null;
                if (clicked != null)
                {
                    PlayClickSound();
                    clicked.OnClick?.Invoke();
                    return;
                }
            }

            UpdateDrag(mouse, pointer, pressed, down, hovered != null);
        }

        /// <summary>False for a part inside a hidden group (another tab of the window).</summary>
        private bool IsShown(GfxNode node)
        {
            for (GfxNode? current = node; current != null && !ReferenceEquals(current, Window); current = current.Parent)
            {
                if (!current.Visible)
                    return false;
            }

            return true;
        }

        private void UpdateDrag(MouseState mouse, Point pointer, bool pressed, bool down, bool overButton)
        {
            if (DragPath == null || Window == null)
                return;

            if (pressed && !overButton && Window.Find(DragPath) is { } handle && GfxMovie.BoundsOf(handle, _transform).Contains(pointer))
            {
                _dragging = true;
                _dragOffset = new Point(mouse.X - X, mouse.Y - Y);
                Align = ControlAlign.None;
            }

            if (!_dragging)
                return;
            if (!down)
            {
                _dragging = false;
                return;
            }

            Point screen = UiScaler.VirtualSize;
            X = Math.Clamp(mouse.X - _dragOffset.X, 0, Math.Max(0, screen.X - DisplaySize.X));
            Y = Math.Clamp(mouse.Y - _dragOffset.Y, 0, Math.Max(0, screen.Y - DisplaySize.Y));
        }

        /// <summary>A click anywhere on the window is used by it, so it does not fall through to the world.</summary>
        public override bool OnClick()
        {
            base.OnClick();
            return true;
        }

        /// <summary>Opacity of a dark sheet drawn under the window art (0 = none).</summary>
        protected virtual float BackingOpacity => 0f;

        /// <summary>How far the sheet stays inside the edge of the window, in virtual UI units.</summary>
        protected virtual int BackingInset => 5;

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible || Movie == null || Window == null)
                return;

            SpriteBatch? spriteBatch = GraphicsManager.Instance.Sprite;
            if (spriteBatch == null)
                return;

            bool down = MuGame.Instance.UiMouseState.LeftButton == ButtonState.Pressed;
            foreach (GfxWindowButton button in _buttons)
            {
                if (button.Node == null || !button.Visible)
                    continue;

                string state = !button.Enabled || !InputEnabled ? "disabled" : button.Hovered ? (down ? "down" : "over") : "up";
                if (!(button.Selected && button.Node.GotoLabel("selected_" + state)))
                    button.Node.GotoLabel(state);

                // A button that changes its frame gets a new caption field, so the caption is set on every draw.
                if (button.Node.Find(button.CaptionField) is { } caption)
                    caption.Text = button.Caption;
            }

            foreach (KeyValuePair<string, string?> text in _texts)
            {
                if (Resolve(text.Key) is { } node)
                    node.Text = text.Value;
            }

            OnBeforeDraw();

            SpriteBatchScope? scope = null;
            if (!SpriteBatchScope.BatchIsBegun)
            {
                scope = new SpriteBatchScope(spriteBatch, SpriteSortMode.Deferred, BlendState.AlphaBlend,
                    SamplerState.LinearClamp, transform: UiScaler.SpriteTransform);
            }

            try
            {
                if (BackingOpacity > 0f)
                {
                    // Dark sheet under a see-through window, so what lies behind does not mix with its text.
                    Rectangle sheet = DisplayRectangle;
                    sheet.Inflate(-BackingInset, -BackingInset);
                    spriteBatch.Draw(GraphicsManager.Instance.Pixel, sheet, Color.Black * (BackingOpacity * Alpha * Opacity));
                }

                Movie.Draw(spriteBatch, _transform, Alpha * Opacity);
            }
            finally
            {
                scope?.Dispose();
            }

            base.Draw(gameTime);
        }
    }
}

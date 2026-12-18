#nullable enable
using System;
using Client.Data.GFX;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// The game's own message box: <c>popups._common</c> of <c>Data/Interface/GFx/Popups</c>, with a message and
    /// either one button or two. The box grows downwards with its message; its frame keeps the top and bottom art.
    /// </summary>
    public sealed class OriginalPopup : GfxWindowControl
    {
        // Stage pixels of the window art (the file places it at 101 %).
        private const int StageWidth = 309, StageHeight = 191;
        private const float ArtHeight = 189f;

        // The message field of the file and the room between the two lines of the frame.
        private const float MessageWidth = 247f, MessageFont = 12f, LineHeight = 16f;
        private const float RoomTop = 45f, RoomHeight = 87f, RoomPadding = 10f;
        private const float TitleY = 17f, ButtonsY = 141f;

        private static readonly GfxRect FrameGrid = new(16f, 50f, 290f, 128f);
        private static readonly string[] Movable = { "_btOk", "_btYesNo", "_btOkCancel" };

        private readonly GfxWindowButton _ok, _yes, _no;
        private float _extra;
        private float _textHeight = MessageFont + 2f;
        private bool _layoutPending = true;

        public OriginalPopup()
            : base("Popups", "popups._common", new Point(StageWidth, StageHeight))
        {
            Solo = true;
            Hide("_btOkCancel");
            _ok = AddButton("_btOk.btOk", "OK", null);
            _yes = AddButton("_btYesNo.btYes", "Yes", null);
            _no = AddButton("_btYesNo.btNo", "No", null);
            _yes.Visible = _no.Visible = false;
        }

        /// <summary>True when the Original interface is selected and the game data has the file.</summary>
        public static bool Usable => UiThemeManager.CurrentId == UiThemeId.Original && GfxMovie.Exists("Popups");

        // The art of the box is see-through: over another window the two texts would mix.
        protected override float BackingOpacity => 0.8f;

        /// <summary>Size of the box in virtual UI units, for the dialog that holds it.</summary>
        public Point UnitSize
        {
            get
            {
                Rectangle box = GfxTextInput.ToUnits(new Rectangle(0, 0, ControlSize.X, ControlSize.Y));
                return new Point(box.Width, box.Height);
            }
        }

        public string? Title
        {
            set => SetText("_title", value);
        }

        public void SetMessage(string? text)
        {
            text ??= string.Empty;
            SetText("_msg", text);

            // A little narrower than the field, so the count is never short of what the drawing wraps.
            int lines = Math.Max(1, GfxDrawContext.CountWrappedLines(text, MessageFont, MessageWidth * 0.97f));
            _textHeight = (lines - 1) * LineHeight + MessageFont + 2f;
            _extra = MathF.Max(0f, MathF.Ceiling(_textHeight + RoomPadding - RoomHeight));

            int height = StageHeight + (int)MathF.Round(_extra * 1.01f);
            ControlSize = new Point(StageWidth, height);
            ViewSize = ControlSize;
            _layoutPending = true;
        }

        /// <summary>One button in the middle.</summary>
        public void ShowOk(string caption, Action onOk)
        {
            _ok.Caption = caption;
            _ok.OnClick = onOk;
            _ok.Visible = true;
            _yes.Visible = _no.Visible = false;
        }

        /// <summary>Two buttons: accept on the left, refuse on the right.</summary>
        public void ShowChoice(string acceptCaption, string rejectCaption, Action onAccept, Action onReject)
        {
            _yes.Caption = acceptCaption;
            _yes.OnClick = onAccept;
            _no.Caption = rejectCaption;
            _no.OnClick = onReject;
            _yes.Visible = _no.Visible = true;
            _ok.Visible = false;
        }

        public void SetChoiceCaptions(string? acceptCaption, string? rejectCaption)
        {
            if (!string.IsNullOrWhiteSpace(acceptCaption))
                _yes.Caption = acceptCaption;
            if (!string.IsNullOrWhiteSpace(rejectCaption))
                _no.Caption = rejectCaption;
        }

        protected override void OnLoaded()
        {
            if (Resolve("_msg") is { } message)
                message.TextWrap = true;
            _layoutPending = true;
        }

        protected override void OnBeforeDraw()
        {
            if (!_layoutPending || Window == null)
                return;
            _layoutPending = false;

            // The window is stretched to its new height; what is inside is put back to its own size and place.
            float stretch = (ArtHeight + _extra) / ArtHeight;
            float scale = MathF.Abs(Window.Matrix.A);
            Window.ScalingGrid = _extra > 0f ? FrameGrid : null;
            Window.SetScale(scale, scale * stretch);

            if (Resolve("_title") is { } title)
                title.MoveTo(title.X, TitleY / stretch);

            if (Resolve("_msg") is { } message)
            {
                float top = RoomTop + (RoomHeight + _extra - _textHeight) * 0.5f;
                message.MoveTo(message.X, top / stretch);
            }

            foreach (string name in Movable)
            {
                if (Resolve(name) is not { } group)
                    continue;
                group.SetScale(1f, 1f / stretch);
                group.MoveTo(group.X, (ButtonsY + _extra) / stretch);
            }
        }
    }
}

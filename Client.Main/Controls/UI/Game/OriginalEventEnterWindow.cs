#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own window for entering an event with several gates (Original interface):
    /// <c>mcEnterBloodCastle</c> of <c>Data/Interface/GFx/EnterBloodCastle</c>. What the gatekeeper says is in the
    /// upper panel, the gates are the lines of the lower panel.
    /// </summary>
    internal sealed class OriginalEventEnterWindow : GfxWindowControl
    {
        private const string MovieName = "EnterBloodCastle";

        /// <summary>The file has nine lines to choose from.</summary>
        public const int MaxRows = 9;

        private static bool? _available;

        private readonly Func<string> _title;
        private readonly Func<string> _text;
        private readonly Func<int, string?> _rowText;
        private readonly Func<int, bool> _rowEnabled;
        private readonly Action _close;
        private readonly GfxWindowButton[] _rows = new GfxWindowButton[MaxRows];

        /// <param name="rowText">Text of a line; null = the line is not there.</param>
        public OriginalEventEnterWindow(Func<string> title, Func<string> text, Func<int, string?> rowText,
            Func<int, bool> rowEnabled, Action<int> rowClick, Action close)
            : base(MovieName, "g_mcEnterBloodCastle.mcEnterBloodCastle", new Point(327, 639))
        {
            _title = title;
            _text = text;
            _rowText = rowText;
            _rowEnabled = rowEnabled;
            _close = close;
            Visible = false;
            DragPath = "btnDrag";

            AddButton("btnClose", null, close);
            for (int i = 0; i < MaxRows; i++)
            {
                int row = i;
                _rows[i] = AddButton("btnSelect" + i, null, () => rowClick(row));
            }
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        public void Open()
        {
            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, (screen.X - DisplaySize.X) / 2);
            Y = Math.Max(0, (screen.Y - DisplaySize.Y) / 2);
            Visible = true;
            BringToFront();
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                {
                    Scene?.ConsumeKeyboardEscape();
                    _close();
                    return;
                }

                SetText("tfTitle.textField", _title());
                SetText("taBloodCastleMent.textField", _text());
                for (int i = 0; i < MaxRows; i++)
                {
                    string? text = _rowText(i);
                    _rows[i].Visible = text != null;
                    _rows[i].Caption = text;
                    _rows[i].Enabled = text != null && _rowEnabled(i);
                }
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            if (Window?.Find("taBloodCastleMent.textField") is { } text)
                text.TextWrap = true;
        }
    }
}

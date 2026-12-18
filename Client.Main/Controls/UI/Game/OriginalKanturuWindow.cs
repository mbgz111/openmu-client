#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own window of the Kanturu Gateway Machine (Original interface): <c>mcKanturu2ndEnterNpc</c> of
    /// <c>Data/Interface/GFx/KanturuEvent</c>, three lines of text and the Refresh, Enter and Close buttons.
    /// </summary>
    internal sealed class OriginalKanturuWindow : GfxWindowControl
    {
        private const string MovieName = "KanturuEvent";

        private static bool? _available;

        private readonly KanturuGatewayWindow _owner;
        private readonly GfxWindowButton _enter;

        public OriginalKanturuWindow(KanturuGatewayWindow owner)
            // The file enlarges the window (306x289) by 1.47 x 1.38.
            : base(MovieName, "g_mcKanturuEvent.mcKanturu2ndEnterNpc", new Point(450, 399))
        {
            _owner = owner;
            Visible = false;
            Solo = true;

            // The server sends the state once, when the machine is talked to: nothing to ask again.
            AddButton("btnRefresh", "Refresh", null).Enabled = false;
            _enter = AddButton("btnEnter", "Enter", owner.Enter);
            AddButton("btnClose", "Close", owner.Hide);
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
                // The conversation ended (the hero walked away): the server ignores what the window would ask.
                if (MuGame.Network?.GetCharacterService()?.IsNpcDialogOpen == false)
                {
                    _owner.Hide();
                    return;
                }

                if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                {
                    Scene?.ConsumeKeyboardEscape();
                    _owner.Hide();
                    return;
                }

                var (state, players, time) = _owner.OriginalLines();
                SetText("tfSubject.textField", "Kanturu");
                SetText("TextArea1.textField", state);
                SetText("TextArea2.textField", players);
                SetText("TextArea3.textField", time);
                _enter.Enabled = _owner.CanEnter;
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            if (Window == null)
                return;

            // The heading is a field stretched to twice its width; straightened it goes back to the middle.
            if (Window.Find("tfSubject") is { } subject)
            {
                subject.SetScale(1f, 1f);
                subject.MoveTo(92f, subject.Y);
            }

            foreach (string area in new[] { "TextArea1", "TextArea2", "TextArea3" })
            {
                if (Window.Find(area) is not { } node)
                    continue;
                node.SetScale(1f, 1f);
                node.MoveTo(35f, node.Y);
                if (node.Find("textField") is { } text)
                    text.TextWrap = true;
            }
        }
    }
}

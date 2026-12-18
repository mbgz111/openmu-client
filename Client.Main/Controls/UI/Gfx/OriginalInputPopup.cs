#nullable enable
using System;
using System.Linq;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// A message box of the game (<c>Data/Interface/GFx/Popups</c>) that asks for one line of text: the name of
    /// a friend to add and the like. The box and its buttons are the ones of the file; the line is typed below
    /// the question.
    /// </summary>
    internal sealed class OriginalInputPopup : DialogControl
    {
        // Stage pixels inside the box: the line sits under the question, above the lower line of the frame.
        private static readonly Rectangle InputBox = new(68, 104, 172, 18);

        private readonly OriginalPopup _panel;
        private readonly TextFieldControl _input;
        private readonly Func<string, string>? _filter;
        private readonly Action<string> _onAccept;

        private OriginalInputPopup(string title, string question, Func<string, string>? filter, Action<string> onAccept)
        {
            _filter = filter;
            _onAccept = onAccept;
            AutoViewSize = false;
            Interactive = true;

            _panel = new OriginalPopup { Title = title };

            // An empty line under the question keeps it clear of the typed line.
            _panel.SetMessage(question + "\n\n");
            _panel.ShowChoice("OK", "Cancel", Accept, Finish);
            Controls.Add(_panel);
            ControlSize = _panel.UnitSize;
            ViewSize = ControlSize;

            _input = TextFieldControl.Create();
            GfxTextInput.Place(_input, InputBox, Color.White);
            _input.BackgroundColor = new Color(0, 0, 0, 170);
            _input.BorderColor = new Color(96, 84, 60);
            _input.BorderThickness = 1;
            _input.ValueChanged += (_, _) => Filter();
            _input.EnterKeyPressed += (_, _) => MuGame.ScheduleOnMainThread(Accept);
            _input.Click += (_, _) => _input.OnFocus();
            Controls.Add(_input);
        }

        /// <summary>
        /// Asks for a line of text. <paramref name="filter"/> cleans what is typed (length, allowed characters);
        /// <paramref name="onAccept"/> gets the line when it is not empty.
        /// </summary>
        public static void Show(string title, string question, Func<string, string>? filter, Action<string> onAccept)
        {
            var scene = MuGame.Instance?.ActiveScene;
            if (scene == null)
                return;

            foreach (OriginalInputPopup open in scene.Controls.OfType<OriginalInputPopup>().ToList())
                open.Close();

            var popup = new OriginalInputPopup(title, question, filter, onAccept);
            popup.ShowDialog();
            popup.BringToFront();
            MuGame.ScheduleOnMainThread(() =>
            {
                popup.Scene?.FocusControlIfInteractive(popup._input);
                popup._input.OnFocus();
            });
        }

        private void Filter()
        {
            if (_filter == null)
                return;
            string cleaned = _filter(_input.Value);
            if (cleaned != _input.Value)
                _input.Value = cleaned;
        }

        private void Finish()
        {
            _input.Blur();
            if (Scene?.FocusControl == _input)
                Scene.FocusControl = null;
            Close();
        }

        private void Accept()
        {
            string text = _input.Value.Trim();
            if (text.Length == 0)
                return;
            Finish();
            _onAccept(text);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (Status != GameControlStatus.Ready || !Visible)
                return;

            KeyboardState keys = MuGame.Instance.Keyboard;
            if (keys.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
            {
                Scene?.ConsumeKeyboardEscape();
                Finish();
            }
        }

        /// <summary>A click on the box is used by it.</summary>
        public override bool OnClick()
        {
            base.OnClick();
            return true;
        }

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible)
                return;
            _panel.Draw(gameTime);
            _input.Draw(gameTime);
        }
    }
}

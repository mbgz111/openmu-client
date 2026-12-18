#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.CashShop
{
    /// <summary>
    /// The gift box of the game's item shop (Original interface): <c>mcGiftBox</c> of
    /// <c>Data/Interface/GFx/IngameShop</c>, where the character that gets the gift and a message are typed.
    /// The words are written by the window, because the labels of the file are stretched.
    /// </summary>
    internal sealed class OriginalCashShopGiftBox : UIControl
    {
        private const float TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;
        private const int NameLength = 10, MessageLength = 199;
        private static readonly Point StageSize = new(310, 440);
        private static readonly Rectangle NameBox = new(65, 73, 180, 16);
        private static readonly Rectangle MessageBox = new(48, 216, 212, 16);

        private static readonly Color Gold = new(255, 192, 0);
        private static readonly Color Words = new(171, 171, 171);
        private static readonly Color Dim = new(140, 140, 140);

        private readonly Panel _panel;
        private readonly TextFieldControl _name, _message;
        private string _item = string.Empty, _price = string.Empty, _period = string.Empty;
        private Action<string, string>? _send;

        public OriginalCashShopGiftBox()
        {
            AutoViewSize = false;
            Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, StageSize.X, StageSize.Y));
            ControlSize = new Point(size.Width, size.Height);
            ViewSize = ControlSize;
            Interactive = true;
            Visible = false;

            _panel = new Panel(this);
            Controls.Add(_panel);
            _name = Field(NameBox, new Color(255, 157, 0));
            _message = Field(MessageBox, Words);
        }

        private static string Text(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        private TextFieldControl Field(Rectangle box, Color color)
        {
            TextFieldControl field = TextFieldControl.Create();
            GfxTextInput.Place(field, box, color);
            field.Click += (_, _) => field.OnFocus();
            field.ValueChanged += (_, _) =>
            {
                int limit = ReferenceEquals(field, _name) ? NameLength : MessageLength;
                if (field.Value.Length > limit)
                    field.Value = field.Value[..limit];
            };
            Controls.Add(field);
            return field;
        }

        /// <summary>Opens the box for one item; <paramref name="send"/> gets the character and the message.</summary>
        public void Show(BaseScene? scene, string item, string price, string period, Action<string, string> send)
        {
            if (scene == null)
                return;
            if (!ReferenceEquals(Parent, scene))
                scene.Controls.Add(this);

            _item = item;
            _price = price;
            _period = period;
            _send = send;
            _name.Value = string.Empty;
            _message.Value = string.Empty;

            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, (screen.X - ViewSize.X) / 2);
            Y = Math.Max(0, (screen.Y - ViewSize.Y) / 2 - 30);
            Visible = true;
            BringToFront();
            MuGame.ScheduleOnMainThread(() =>
            {
                if (!Visible)
                    return;
                Scene?.FocusControlIfInteractive(_name);
                _name.OnFocus();
            });
        }

        public void Hide()
        {
            foreach (TextFieldControl field in new[] { _name, _message })
            {
                field.Blur();
                if (Scene?.FocusControl == field)
                    Scene.FocusControl = null;
            }

            _send = null;
            Visible = false;
        }

        private void Accept()
        {
            string receiver = _name.Value.Trim();
            if (receiver.Length == 0)
                return;
            Action<string, string>? send = _send;
            string message = _message.Value.Trim();
            Hide();
            send?.Invoke(receiver, message);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (Status != GameControlStatus.Ready || !Visible)
                return;
            if (!OriginalCashShopWindow.Usable)
            {
                Hide();
                return;
            }

            KeyboardState keys = MuGame.Instance.Keyboard;
            if (keys.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
            {
                Scene?.ConsumeKeyboardEscape();
                Hide();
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
            if (Status != GameControlStatus.Ready || !Visible || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            _panel.Draw(gameTime);
            using (PlayerShopUi.BeginUiBatch())
            {
                const float scale = GfxMovie.InterfaceScale;
                Vector2 origin = DisplayRectangle.Location.ToVector2();
                Vector2 At(float x, float y) => UiScaler.SnapToPixel(origin + new Vector2(x, y) * scale);
                void Centred(string text, float y, Color color)
                {
                    Vector2 size = OrnateDraw.Measure(text, TextSize);
                    OrnateDraw.Text(spriteBatch, text, At(0, y) + new Vector2((StageSize.X * scale - size.X) / 2f, 0f), TextSize, color, Alpha);
                }

                Centred(Text(2916, "Send Gift Items"), 15, Gold);
                OrnateDraw.Text(spriteBatch, Text(2918, "Recipient's Character Name:"), At(36, 49), TextSize, Words, Alpha);
                OrnateDraw.Text(spriteBatch, Text(2917, "Item: %s").Replace("%s", PlayerShopUi.Ellipsize(_item, TextSize, 150)), At(60, 103), TextSize, Words, Alpha);
                OrnateDraw.Text(spriteBatch, _price, At(60, 126), TextSize, Words, Alpha);
                OrnateDraw.Text(spriteBatch, _period, At(60, 147), TextSize, Words, Alpha);
                OrnateDraw.Text(spriteBatch, Text(2919, "<Message to the Recipient>"), At(36, 187), TextSize, Words, Alpha);

                // Text 2920 is one line in the game data; here it is broken where the box ends.
                string caution = Text(2920, "Gifted items cannot be returned. Deliver the gift(s)?");
                float y = 326;
                foreach (string line in Wrap(caution, 212 * scale))
                {
                    OrnateDraw.Text(spriteBatch, line, At(48, y), TextSize, Dim, Alpha);
                    y += 14;
                }
            }

            _name.Draw(gameTime);
            _message.Draw(gameTime);
        }

        private static System.Collections.Generic.IEnumerable<string> Wrap(string text, float width)
        {
            string line = string.Empty;
            foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && OrnateDraw.Measure(longer, TextSize).X > width)
                {
                    yield return line;
                    line = word;
                }
                else
                {
                    line = longer;
                }
            }

            if (line.Length > 0)
                yield return line;
        }

        /// <summary>The art of the gift box; its own words are left empty.</summary>
        private sealed class Panel : GfxWindowControl
        {
            // The art is see-through and the box lies over the shop's own boxes: a dark ground keeps it readable.
            protected override float BackingOpacity => 0.9f;

            public Panel(OriginalCashShopGiftBox owner)
                : base(OriginalCashShopWindow.MovieName, "g_mcIngameShop.mcGiftBox", StageSize)
            {
                Solo = true;
                foreach (string label in new[] { "tfGiftTitle", "tfCharacterName", "tfMessage", "tfIProductName", "tfPrice", "tfPeriod", "taGiftMessage", "taCautionMessage", "tiCharacterName" })
                    SetText(label + ".textField", null);
                AddButton("mcBottom.btnOK", Text(228, "OK"), owner.Accept);
                AddButton("mcBottom.btnCancel", Text(229, "Cancel"), owner.Hide);
            }
        }
    }
}

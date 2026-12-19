#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Game.PauseMenu.Settings;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The settings of this client (display, graphics, lighting, interface, performance) in the look of the game's
    /// option window (Original interface). It is built from the pieces of <c>Data/Interface/GFx/Option</c>: its
    /// frame, its check box and its stepper with the two arrows, one row for every option of
    /// <see cref="SettingsCatalog"/>. The game itself has no such page; sound stays on the option window.
    /// </summary>
    internal sealed class OriginalGraphicsWindow : GfxWindowControl
    {
        private const string MovieName = "Option";
        private const int StageWidth = 312, MaxRows = 24, RowPitch = 20, RowsTop = 84, Bottom = 62;
        private const int CheckLeft = 23, LabelLeft = 27, StepLeft = 166, BoxWidth = 90, ArrowWidth = 18;
        private const int CategoryLeft = 70, CategoryBox = 136, CategoryTop = 50;
        private const float FrameArtHeight = 189f, BoxArtWidth = 188f;
        private const float TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;
        private const float ApplyDelay = 0.7f;

        private static readonly Color Gold = new(255, 192, 0);
        private static readonly Color Label = new(185, 185, 185);
        private static readonly Color Value = new(254, 155, 0);
        private static readonly Color Unavailable = new(102, 102, 102);

        private static bool? _available;
        private static OriginalGraphicsWindow? _instance;

        private sealed class Row
        {
            public GfxWindowButton Check = null!, Prev = null!, Next = null!;
            public GfxNode? Box;
            public SettingOption? Option;
            public int Pending = -1;
            public float Timer;
        }

        private readonly Row[] _rows = new Row[MaxRows];
        private readonly List<SettingsCategory> _categories;
        private List<SettingOption> _options = new();
        private GfxNode? _frame, _line;
        private int _category;
        private bool _rebuild = true;

        private OriginalGraphicsWindow()
            : base(MovieName, "g_mcOption.mcOption", new Point(StageWidth, RowsTop + Bottom))
        {
            Visible = false;
            // Sound has its place on the option window of the game.
            _categories = SettingsCatalog.Create(() => _rebuild = true).Where(category => category.Name != "Audio").ToList();
            SetText("tfTitle.textField", GlobalText.Get(385) is { Length: > 0 } title ? title : "Option");

            AddButton("catPrev", null, () => SelectCategory(_category - 1));
            AddButton("catNext", null, () => SelectCategory(_category + 1));
            for (int i = 0; i < MaxRows; i++)
            {
                var row = _rows[i] = new Row();
                row.Check = AddButton("row" + i + "check", null, () => Toggle(row));
                row.Prev = AddButton("row" + i + "prev", null, () => Step(row, -1));
                row.Next = AddButton("row" + i + "next", null, () => Step(row, 1));
            }

            AddButton("btnClose", GlobalText.Get(388) is { Length: > 0 } close ? close : "Close", () => Visible = false);
        }

        /// <summary>True when the Original interface is active and the game data has the option window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        /// <summary>Opens or closes the page; false when the Original interface is not in use.</summary>
        public static bool Toggle(BaseScene? scene, int category = -1)
        {
            if (!Usable || scene == null)
                return false;

            _instance ??= new OriginalGraphicsWindow();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);
            if (_instance.Visible)
            {
                _instance.Visible = false;
                return true;
            }

            if (category >= 0)
                _instance._category = category % _instance._categories.Count;
            _instance._rebuild = true;
            _instance.Rebuild();
            Point screen = UiScaler.VirtualSize;
            _instance.X = Math.Max(0, (screen.X - _instance.DisplaySize.X) / 2);
            _instance.Y = Math.Max(0, (screen.Y - (int)((RowsTop + 16 * RowPitch + Bottom) * GfxMovie.InterfaceScale)) / 2);
            _instance.Visible = true;
            _instance.BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
            return true;
        }

        private void SelectCategory(int index)
        {
            _category = (index + _categories.Count) % _categories.Count;
            _rebuild = true;
        }

        /// <summary>Reads the options of the category again and gives the window the height of its rows.</summary>
        private void Rebuild()
        {
            if (!_rebuild)
                return;
            _rebuild = false;
            _options = _categories[_category].Build();
            int count = Math.Min(MaxRows, _options.Count);
            for (int i = 0; i < MaxRows; i++)
            {
                _rows[i].Option = i < count ? _options[i] : null;
                _rows[i].Pending = -1;
            }

            ControlSize = ViewSize = new Point(StageWidth, RowsTop + count * RowPitch + Bottom);
            Layout();
        }

        private void Layout()
        {
            int height = ControlSize.Y;
            _frame?.SetScale(1.01f, height / FrameArtHeight);
            _line?.MoveTo(14f, height - 65f);
            Resolve("btnClose")?.MoveTo(120f, height - 50f);
        }

        protected override void OnLoaded()
        {
            if (Window == null || Movie == null)
                return;

            // Of the option window only the frame, the title with its line, one dividing line and Close stay.
            foreach (GfxNode child in Window.Children)
            {
                if (child.Name is "tfTitle" or "btnClose")
                    continue;
                if (child.Depth == 1)
                    _frame = child;
                else if (child.Depth == 45)
                    _line = child;
                else if (child.Depth != 39)
                    child.Visible = false;
            }

            Stepper("cat", CategoryLeft, CategoryTop, CategoryBox);
            for (int i = 0; i < MaxRows; i++)
            {
                int y = RowsTop + i * RowPitch;
                Movie.Attach(Window, "MuCheckBox_001", "row" + i + "check", CheckLeft, y);
                _rows[i].Box = Stepper("row" + i, StepLeft, y, BoxWidth);
            }

            Layout();
        }

        /// <summary>The stepper of the file: an arrow, the box of the value (made wider) and the other arrow.</summary>
        private GfxNode? Stepper(string name, int x, int y, int boxWidth)
        {
            Movie!.Attach(Window!, "MuButton_stepperPrevBtn", name == "cat" ? "catPrev" : name + "prev", x, y);
            GfxNode? box = Movie.Attach(Window!, "MuOptionStepper_001", name + "box", x, y);
            Movie.Attach(Window!, "MuButton_stepperNextBtn", name == "cat" ? "catNext" : name + "next", x + ArrowWidth + boxWidth, y);
            if (box != null)
            {
                if (box.Children.Count > 0)
                    box.Children[0].SetScale(boxWidth / BoxArtWidth, 1f);
                if (box.Find("textField") is { } field)
                    field.Visible = false;   // the value is written over the box, in its whole width
            }

            return box;
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible && !Usable)
                Visible = false;   // the interface style was changed on this very page
            if (Visible)
            {
                Rebuild();
                float seconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
                foreach (Row row in _rows)
                {
                    bool check = row.Option is SettingToggle, step = row.Option is SettingChoice or SettingSlider;
                    bool usable = row.Option?.Available ?? false;
                    row.Check.Visible = check;
                    row.Check.Enabled = usable;
                    row.Prev.Visible = row.Next.Visible = step;
                    row.Prev.Enabled = usable && CanStep(row, -1);
                    row.Next.Enabled = usable && CanStep(row, 1);
                    if (row.Box != null)
                        row.Box.Visible = step;
                    if (row.Option is SettingToggle toggle)
                        row.Check.Selected = toggle.Get();

                    // A choice with many values waits for the clicks to end before it is applied.
                    if (row.Pending >= 0 && (row.Timer -= seconds) <= 0f)
                        ApplyPending(row);
                }
            }

            base.Update(gameTime);
            if (!Visible || !Ready)
                return;

            // A click on the words of a check box counts like one on the box.
            var mouse = MuGame.Instance.UiMouseState;
            bool released = mouse.LeftButton == ButtonState.Released && MuGame.Instance.PrevUiMouseState.LeftButton == ButtonState.Pressed;
            if (released && !Buttons.Any(button => button.Hovered) && RowAt(mouse.Position) is { Option: SettingToggle { Available: true } } hit)
            {
                PlayClickSound();
                Toggle(hit);
            }
        }

        private Rectangle RowBounds(int index)
        {
            float scale = GfxMovie.InterfaceScale;
            Point origin = DisplayRectangle.Location;
            return new Rectangle(origin.X + (int)(CheckLeft * scale), origin.Y + (int)((RowsTop + index * RowPitch) * scale),
                (int)((StageWidth - 2 * CheckLeft) * scale), (int)(RowPitch * scale));
        }

        private Row? RowAt(Point position)
        {
            for (int i = 0; i < MaxRows; i++)
                if (_rows[i].Option != null && RowBounds(i).Contains(position))
                    return _rows[i];
            return null;
        }

        private static void Toggle(Row row)
        {
            if (row.Option is not SettingToggle { Available: true } toggle)
                return;
            toggle.Set(!toggle.Get());
            if (toggle.Persist)
                SettingsPersistence.Save();
        }

        private static int Shown(Row row, SettingChoice choice) => row.Pending >= 0 ? row.Pending : choice.GetIndex();

        private static bool CanStep(Row row, int direction) => row.Option switch
        {
            SettingChoice choice => choice.Choices.Count > 0
                && (Shown(row, choice) < 0 || (direction < 0 ? Shown(row, choice) > 0 : Shown(row, choice) < choice.Choices.Count - 1)),
            SettingSlider slider => direction < 0 ? slider.Get() > slider.Min : slider.Get() < slider.Max,
            _ => false,
        };

        private static void Step(Row row, int direction)
        {
            switch (row.Option)
            {
                case SettingChoice choice when choice.Choices.Count > 0:
                    int current = Shown(row, choice);
                    row.Pending = current < 0 ? 0 : Math.Clamp(current + direction, 0, choice.Choices.Count - 1);
                    row.Timer = choice.Choices.Count > 4 ? ApplyDelay : 0f;
                    if (row.Timer <= 0f)
                        ApplyPending(row);
                    break;

                case SettingSlider slider:
                    // About twenty clicks from one end to the other, on the steps of the option.
                    float range = slider.Max - slider.Min;
                    float step = slider.Step > 0f ? slider.Step * MathF.Max(1f, MathF.Round(range / slider.Step / 20f)) : range / 20f;
                    slider.Set(slider.Quantize(slider.Get() + direction * step));
                    if (slider.Persist)
                        SettingsPersistence.Save();
                    break;
            }
        }

        private static void ApplyPending(Row row)
        {
            int index = row.Pending;
            row.Pending = -1;
            if (row.Option is not SettingChoice choice || index < 0 || index >= choice.Choices.Count || index == choice.GetIndex())
                return;
            choice.SetIndex(index);
            // A preset changes many other options: their new values are saved too.
            SettingsPersistence.Save();
        }

        private static string ValueText(Row row) => row.Option switch
        {
            SettingChoice choice => Shown(row, choice) is var index && index >= 0 && index < choice.Choices.Count ? choice.Choices[index] : "Custom",
            SettingSlider slider => slider.Format(slider.Get()),
            _ => string.Empty,
        };

        public override void DrawAfter(GameTime gameTime)
        {
            base.DrawAfter(gameTime);
            if (!Visible || !Ready || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            float scale = GfxMovie.InterfaceScale;
            Vector2 origin = DisplayRectangle.Location.ToVector2();
            Vector2 At(float x, float y) => UiScaler.SnapToPixel(origin + new Vector2(x, y) * scale);
            void Centred(string text, float left, float width, float y, Color color)
            {
                Vector2 size = OrnateDraw.Measure(text, TextSize);
                OrnateDraw.Text(spriteBatch, text, At(left, y) + new Vector2((width * scale - size.X) / 2f, 0f), TextSize, color);
            }

            Centred(_categories[_category].Name, CategoryLeft + ArrowWidth, CategoryBox, CategoryTop + 3, Gold);

            Row? hovered = RowAt(MuGame.Instance.UiMouseState.Position);
            for (int i = 0; i < MaxRows; i++)
            {
                Row row = _rows[i];
                if (row.Option is not { } option)
                    continue;

                float y = RowsTop + i * RowPitch + 3;
                Color color = option.Available ? Label : Unavailable;
                switch (option)
                {
                    case SettingHeader:
                        OrnateDraw.Text(spriteBatch, option.Label, At(LabelLeft, y), TextSize, Gold);
                        break;
                    case SettingToggle:
                        OrnateDraw.Text(spriteBatch, option.Label, At(CheckLeft + 22, y), TextSize, color);
                        break;
                    default:
                        OrnateDraw.Text(spriteBatch, option.Label, At(LabelLeft, y), TextSize, color);
                        Centred(ValueText(row), StepLeft + ArrowWidth, BoxWidth, y, option.Available ? Value : Unavailable);
                        break;
                }
            }

            if (hovered?.Option is { Description.Length: > 0 } described and not SettingHeader)
            {
                var lines = new List<(string Text, Color Color)> { (described.Label, Gold) };
                foreach (string line in Wrap(described.Description, 46))
                    lines.Add((line, Label));
                Rectangle bounds = RowBounds(Array.IndexOf(_rows, hovered));
                GfxTooltip.Draw(spriteBatch, lines, new Rectangle(DisplayRectangle.X, bounds.Y, DisplayRectangle.Width, bounds.Height));
            }
        }

        private static IEnumerable<string> Wrap(string text, int width)
        {
            var line = new System.Text.StringBuilder();
            foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    yield return line.ToString();
                    line.Clear();
                }

                if (line.Length > 0)
                    line.Append(' ');
                line.Append(word);
            }

            if (line.Length > 0)
                yield return line.ToString();
        }
    }
}

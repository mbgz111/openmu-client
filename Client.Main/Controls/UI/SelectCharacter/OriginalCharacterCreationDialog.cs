#nullable enable
using System;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets;

namespace Client.Main.Controls.UI.SelectCharacter;

/// <summary>
/// The game's own character creation screen (Original interface): <c>mcCharacterCreate</c> of
/// <c>Data/Interface/GFx/CharacterSelect</c> with its class list, starting statistics, description and name box.
/// The preview of the class is drawn by the scene in the 3D world behind the open area of the panel.
/// </summary>
public sealed class OriginalCharacterCreationDialog : UIControl
{
    // Stage pixels of the file: the panel art spans from (-2, 5) to (692, 712).
    private static readonly Point StageSize = new(694, 712);
    private static readonly Rectangle NameBox = new(147, 452, 190, 20);
    private const int ClassButtonsInFile = 15;
    private const float ClassButtonPitch = 29f;
    private const float SelectEffectY = 51.35f;
    private const double EffectFramesPerSecond = 24;

    // Statistics a new character of each class starts with (strength, agility, vitality, energy, command).
    private static readonly (CharacterClassNumber Class, int[] Stats)[] StartingStats =
    {
        (CharacterClassNumber.DarkWizard, new[] { 18, 18, 15, 30, 0 }),
        (CharacterClassNumber.DarkKnight, new[] { 28, 20, 25, 10, 0 }),
        (CharacterClassNumber.FairyElf, new[] { 22, 25, 20, 15, 0 }),
        (CharacterClassNumber.MagicGladiator, new[] { 26, 26, 26, 26, 0 }),
        (CharacterClassNumber.DarkLord, new[] { 26, 20, 20, 15, 25 }),
        (CharacterClassNumber.Summoner, new[] { 21, 21, 18, 23, 0 }),
        (CharacterClassNumber.RageFighter, new[] { 32, 27, 25, 20, 0 }),
    };

    private static readonly string[] LaterClasses =
    {
        "Grow Lancer", "Rune Wizard", "Slayer", "Gun Crusher", "Light Wizard", "Lemuria Mage", "Illusion Knight", "Alchemist",
    };

    private static readonly (string Path, string Title)[] StatBoxes =
    {
        ("mcStrength", "Strength"),
        ("mcDexterity", "Agility"),
        ("mcVitality", "Vitality"),
        ("mcEnergy", "Energy"),
        ("mcCharisma", "Command"),
    };

    private readonly Panel _panel;
    private readonly TextFieldControl _nameField;
    private readonly GfxWindowButton[] _classButtons;
    private int _selected;
    private string? _error;
    private double _effectTime;

    public event EventHandler<(string Name, CharacterClassNumber Class)>? CreateRequested;
    public event EventHandler? CancelRequested;

    /// <summary>Raised when the selected class changes (the scene updates the 3D preview).</summary>
    public event EventHandler? SelectionChanged;

    /// <param name="freeSlots">Characters the account can still create.</param>
    public OriginalCharacterCreationDialog(int freeSlots)
    {
        AutoViewSize = false;
        Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, StageSize.X, StageSize.Y));
        ControlSize = new Point(size.Width, size.Height);
        ViewSize = ControlSize;
        Interactive = true;

        _panel = new Panel(this);
        _panel.SetText("tfNameTitle.textField", "Name");
        _panel.SetText("tfCreateCount.textField", "Characters you can create: " + Math.Max(0, freeSlots));
        _panel.AddButton("btnOK", "OK", TryCreate);
        _panel.AddButton("btnCancel", "Cancel", () => CancelRequested?.Invoke(this, EventArgs.Empty));

        int classes = Math.Min(CharacterClasses.Creatable.Count, ClassButtonsInFile);
        _classButtons = new GfxWindowButton[classes];
        for (int i = 0; i < ClassButtonsInFile; i++)
        {
            if (i < classes)
            {
                int index = i;
                _classButtons[i] = _panel.AddButton("btnClass" + i, CharacterClasses.Creatable[i].Name, () => Select(index));
            }
            else if (i - classes < LaterClasses.Length)
            {
                // Classes of the later seasons: listed as in the game, switched off until the server has them.
                _panel.AddButton("btnClass" + i, LaterClasses[i - classes], null).Enabled = false;
            }
            else
            {
                _panel.Hide("btnClass" + i);
            }
        }

        Controls.Add(_panel);

        _nameField = TextFieldControl.Create();
        GfxTextInput.Place(_nameField, NameBox, new Color(255, 157, 0));
        _nameField.ValueChanged += OnNameChanged;
        _nameField.EnterKeyPressed += (_, _) => TryCreate();
        _nameField.Click += (_, _) => _nameField.OnFocus();
        Controls.Add(_nameField);
    }

    public CharacterClasses.Info SelectedClass => CharacterClasses.Creatable[_selected];

    /// <summary>Centre of the open area of the panel where the scene shows the class, in layout units of the dialog.</summary>
    public static Point PreviewCenterUnits
    {
        get
        {
            Rectangle area = GfxTextInput.ToUnits(new Rectangle(14, 88, 360, 360));
            return area.Center;
        }
    }

    /// <summary>Gives keyboard focus to the name box; call once the dialog is shown.</summary>
    public void FocusName()
    {
        MuGame.ScheduleOnMainThread(() =>
        {
            Scene?.FocusControlIfInteractive(_nameField);
            _nameField.OnFocus();
        });
    }

    private void Select(int index)
    {
        if (index == _selected)
            return;
        _selected = index;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnNameChanged(object? sender, EventArgs e)
    {
        string sanitized = CharacterClasses.SanitizeName(_nameField.Value);
        if (!string.Equals(sanitized, _nameField.Value, StringComparison.Ordinal))
            _nameField.Value = sanitized;
        _error = null;
    }

    private void TryCreate()
    {
        string name = _nameField.Value?.Trim() ?? string.Empty;
        _error = CharacterClasses.ValidateName(name);
        if (_error == null)
            CreateRequested?.Invoke(this, (name, SelectedClass.Class));
    }

    private int[] SelectedStats()
    {
        foreach ((CharacterClassNumber @class, int[] stats) in StartingStats)
        {
            if (@class == SelectedClass.Class)
                return stats;
        }

        return new int[5];
    }

    public override void Update(GameTime gameTime)
    {
        for (int i = 0; i < _classButtons.Length; i++)
            _classButtons[i].Selected = i == _selected;
        _effectTime += gameTime.ElapsedGameTime.TotalSeconds;

        base.Update(gameTime);
        if (Status != GameControlStatus.Ready || !Visible)
            return;

        KeyboardState keys = MuGame.Instance.Keyboard;
        if (keys.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
            CancelRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A click on the panel is used by it.</summary>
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
        _nameField.Draw(gameTime);
    }

    private sealed class Panel : GfxWindowControl
    {
        private readonly OriginalCharacterCreationDialog _owner;

        public Panel(OriginalCharacterCreationDialog owner)
            : base("CharacterSelect", "g_mcCharacterSelect.mcCharacterCreate", StageSize)
        {
            _owner = owner;
            Solo = true;
        }

        protected override void OnBeforeDraw()
        {
            if (Window == null)
                return;

            CharacterClasses.Info info = _owner.SelectedClass;
            int[] stats = _owner.SelectedStats();
            for (int i = 0; i < StatBoxes.Length; i++)
            {
                if (Window.Find(StatBoxes[i].Path) is not { } box)
                    continue;

                // Command exists only for the class that leads.
                box.Visible = i < 4 || stats[i] > 0;
                Set(box, "tfTitle.textField", StatBoxes[i].Title);
                Set(box, "tfStat.textField", stats[i].ToString());
            }

            Set(Window, "tfClassTitle.textField", info.Name);
            Set(Window, "taExplain.textField", info.Description);

            // The hint of the name box gives way to the typed name; a refused name is explained in its place.
            bool empty = string.IsNullOrEmpty(_owner._nameField.Value);
            string? hint = _owner._error ?? (empty && !_owner._nameField.IsFocused
                ? $"{CharacterClasses.MinNameLength}-{CharacterClasses.MaxNameLength} letters or digits"
                : null);
            Set(Window, "tfInputExplain.textField", empty || _owner._error != null ? hint : null);

            if (Window.Find("mcSelectEffect") is { } effect)
            {
                effect.MoveTo(effect.X, SelectEffectY + ClassButtonPitch * _owner._selected);
                if (effect.Find("mcAnimation") is { } animation && animation.FrameCount > 1)
                    animation.GotoFrame((int)(_owner._effectTime * EffectFramesPerSecond) % animation.FrameCount);
            }
        }

        private static void Set(GfxNode parent, string path, string? text)
        {
            if (parent.Find(path) is { } node)
                node.Text = text;
        }
    }
}

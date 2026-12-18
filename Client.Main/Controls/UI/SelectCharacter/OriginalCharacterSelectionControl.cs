#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Login;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using MUnique.OpenMU.Network.Packets;

namespace Client.Main.Controls.UI.SelectCharacter;

/// <summary>
/// The game's own character selection screen (Original interface): the slot list of
/// <c>Data/Interface/GFx/CharacterSelect</c>, the Create / Connect / Delete buttons of the login screens and the
/// Menu button of <c>winLoginSceneBottomUI</c> with the system menu it opens.
/// </summary>
public sealed class OriginalCharacterSelectionControl : UIControl
{
    /// <summary>Slots of the list; an account holds up to five characters.</summary>
    public const int SlotCount = 5;

    private const string MovieName = "CharacterSelect";
    private const float SlotHeight = 55f;
    private const float FirstSlotY = 15f;
    private const double DoubleClickSeconds = 0.4;

    private readonly List<Entry> _entries = new();
    private readonly SlotList _list;
    private readonly GfxWindowControl _menuButton;
    private readonly GfxWindowControl _systemMenu;
    private readonly ClassicStripButton _createButton;
    private readonly ClassicStripButton _connectButton;
    private readonly ClassicStripButton _deleteButton;
    private int _selectedIndex = -1;
    private int _lastClickedSlot = -1;
    private double _lastClickTime = double.MinValue;
    private double _now;

    public sealed record Entry(string Name, CharacterClassNumber Class, ushort Level);

    /// <summary>True when the files of the screen are in the game data.</summary>
    public static bool Available => GfxMovie.Exists(MovieName);

    /// <summary>A character is selected and the scene is ready to enter the game with it.</summary>
    public bool CanEnter { get; set; }

    public event EventHandler<string>? CharacterSelected;
    public event EventHandler? EmptySlotClicked;
    public event EventHandler? EnterClicked;
    public event EventHandler? DeleteClicked;
    public event EventHandler? BackClicked;

    public OriginalCharacterSelectionControl()
    {
        AutoViewSize = false;
        ControlSize = new Point(UiScaler.VirtualSize.X, UiScaler.VirtualSize.Y);
        ViewSize = ControlSize;
        Interactive = false;

        _list = new SlotList(this)
        {
            Align = ControlAlign.Right | ControlAlign.Top,
            Margin = new Margin { Right = 26, Top = 150 }
        };
        Controls.Add(_list);

        _menuButton = new GfxWindowControl("winLoginSceneBottomUI", "_btnMenu", new Point(70, 30))
        {
            Solo = true,
            Align = ControlAlign.Left | ControlAlign.Bottom,
            Margin = new Margin { Left = 14, Bottom = 12 }
        };
        _menuButton.AddButton(string.Empty, "Menu", ToggleSystemMenu);
        Controls.Add(_menuButton);

        _createButton = new ClassicStripButton("Interface/b_create.tga", 54, 30, 4)
        {
            Align = ControlAlign.Left | ControlAlign.Bottom,
            Margin = new Margin { Left = 78, Bottom = 12 }
        };
        _createButton.Click += (_, _) => EmptySlotClicked?.Invoke(this, EventArgs.Empty);
        Controls.Add(_createButton);

        _deleteButton = new ClassicStripButton("Interface/b_delete.tga", 54, 30, 4)
        {
            Align = ControlAlign.Right | ControlAlign.Bottom,
            Margin = new Margin { Right = 14, Bottom = 12 }
        };
        _deleteButton.Click += (_, _) => DeleteClicked?.Invoke(this, EventArgs.Empty);
        Controls.Add(_deleteButton);

        _connectButton = new ClassicStripButton("Interface/b_connect.tga", 54, 30, 4)
        {
            Align = ControlAlign.Right | ControlAlign.Bottom,
            Margin = new Margin { Right = 62, Bottom = 12 }
        };
        _connectButton.Click += (_, _) => EnterClicked?.Invoke(this, EventArgs.Empty);
        Controls.Add(_connectButton);

        _systemMenu = new GfxWindowControl("SystemMenu", "g_mcSystemMenu.mcSystemMenu", new Point(304, 290))
        {
            Align = ControlAlign.HorizontalCenter | ControlAlign.VerticalCenter,
            Visible = false
        };
        _systemMenu.SetText("tfTitle.textField", "System Menu");
        _systemMenu.AddButton("btnExit", "Exit Game", () => MuGame.ScheduleOnMainThread(() => MuGame.Instance.Exit()));
        _systemMenu.AddButton("btnServerSelect", "Select Server", () =>
        {
            _systemMenu.Visible = false;
            BackClicked?.Invoke(this, EventArgs.Empty);
        });
        // Already on the character screen.
        _systemMenu.AddButton("btnCharSelect", "Select Character", null).Enabled = false;
        _systemMenu.AddButton("btnClose", "Close", ToggleSystemMenu);
        Controls.Add(_systemMenu);
    }

    public void SetCharacters(IEnumerable<Entry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries.Take(SlotCount));
        if (_selectedIndex >= _entries.Count)
            _selectedIndex = -1;
    }

    public void SetSelectedIndex(int index)
    {
        _selectedIndex = index >= 0 && index < _entries.Count ? index : -1;
    }

    /// <summary>Closes the system menu (the screen is being hidden or left).</summary>
    public void CloseMenu() => _systemMenu.Visible = false;

    private void ToggleSystemMenu()
    {
        _systemMenu.Visible = !_systemMenu.Visible;
        if (_systemMenu.Visible)
            _systemMenu.BringToFront();
    }

    private void OnSlotClicked(int index)
    {
        if (index >= _entries.Count)
        {
            _lastClickedSlot = -1;
            EmptySlotClicked?.Invoke(this, EventArgs.Empty);
            return;
        }

        bool again = index == _lastClickedSlot && _now - _lastClickTime <= DoubleClickSeconds;
        _lastClickedSlot = index;
        _lastClickTime = _now;
        _selectedIndex = index;
        CharacterSelected?.Invoke(this, _entries[index].Name);
        if (again && CanEnter)
            EnterClicked?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnScreenSizeChanged()
    {
        ControlSize = new Point(UiScaler.VirtualSize.X, UiScaler.VirtualSize.Y);
        ViewSize = ControlSize;
        base.OnScreenSizeChanged();
    }

    public override void Update(GameTime gameTime)
    {
        _now = gameTime.TotalGameTime.TotalSeconds;
        bool menuOpen = _systemMenu.Visible;
        _createButton.Enabled = !menuOpen && _entries.Count < SlotCount;
        _connectButton.Enabled = !menuOpen && CanEnter;
        _deleteButton.Enabled = !menuOpen && CanEnter;
        base.Update(gameTime);
    }

    /// <summary>The list of the file: one toggle button per slot, with class, name and level of the character in it.</summary>
    private sealed class SlotList : GfxWindowControl
    {
        private const string ListPath = "mcCharacterSelectList";
        private readonly OriginalCharacterSelectionControl _owner;
        private readonly GfxWindowButton[] _slots = new GfxWindowButton[SlotCount];

        public SlotList(OriginalCharacterSelectionControl owner)
            : base(MovieName, "g_mcCharacterSelect.mcCharacterSelect", new Point(227, (int)(SlotHeight * SlotCount)))
        {
            _owner = owner;
            Solo = true;
            ArtOrigin = new Vector2(0f, FirstSlotY);
            // The list scrolls only for accounts with more slots than fit; five fit.
            Hide("_btnArrowDown");
            Hide("_btnArrowUp");
            Hide("mcSlotScroll");

            for (int i = 0; i < SlotCount; i++)
            {
                int index = i;
                _slots[i] = AddButton($"{ListPath}.btnCharSelect{i}", null, () => _owner.OnSlotClicked(index));
            }
        }

        protected override void OnLoaded()
        {
            // The file holds the first slot; the game adds the others from the same symbol.
            if (Window?.Find(ListPath) is not { } list || Movie == null)
                return;
            for (int i = 1; i < SlotCount; i++)
                Movie.Attach(list, "MuButton_ChaToggle01", "btnCharSelect" + i, 0f, FirstSlotY + SlotHeight * i);
        }

        public override void Update(GameTime gameTime)
        {
            for (int i = 0; i < SlotCount; i++)
                _slots[i].Selected = i == _owner._selectedIndex;
            base.Update(gameTime);
        }

        protected override void OnBeforeDraw()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i].Node is not { } node)
                    continue;

                Entry? entry = i < _owner._entries.Count ? _owner._entries[i] : null;
                SetText(node, "cha_job", entry != null ? CharacterClassDatabase.GetClassName(entry.Class) : null);
                SetText(node, "cha_name", entry?.Name);
                SetText(node, "cha_level", entry != null ? "Lv. " + entry.Level : null);
                SetText(node, "cha_state", null);
                SetText(node, "cha_creat", entry == null ? "Create Character" : null);
            }
        }

        private static void SetText(GfxNode slot, string field, string? text)
        {
            if (slot.Find(field) is { } node)
                node.Text = text;
        }
    }
}

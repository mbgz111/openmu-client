using Client.Main.Controls.UI.Gfx;
using Client.Main.Models;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI
{
    /// <summary>
    /// The game's own chat bar (Original interface): the row of buttons (<c>_configMenu</c>) and the input boxes
    /// (<c>_inputBox</c>) of <c>Data/Interface/GFx/Chat</c>. The text fields of the control are laid over the
    /// boxes of the art and its buttons act through the same methods as the older bar.
    /// </summary>
    public partial class ChatInputBoxControl
    {
        private const string OriginalMovieName = "Chat";

        // Stage pixels of the file, relative to the button row: the row is 24 high, the input boxes follow below it.
        private static readonly Point OriginalStageSize = new(421, 51);
        private static readonly Point OriginalInputOffset = new(21, 25);
        private static readonly Rectangle OriginalWhisperBox = new(21, 28, 73, 20);
        private static readonly Rectangle OriginalTextBox = new(94, 28, 324, 20);
        private static readonly Color OriginalWhisperColor = new(255, 192, 0);

        private static bool? _originalAvailable;

        private GfxWindowControl _originalMenu;
        private GfxWindowControl _originalInput;
        private GfxWindowButton[] _originalTypeButtons;
        private GfxWindowButton _originalWhisperFilter;
        private GfxWindowButton _originalSystemFilter;
        private GfxWindowButton _originalBackImage;
        private GfxWindowButton[] _originalViewFilters;
        private bool _originalShowFilters;

        /// <summary>True when the bar is the game's own (Original interface and the file is in the game data).</summary>
        internal static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        /// <summary>Size of the bar in layout units with the Original interface.</summary>
        internal static Point OriginalSize
        {
            get
            {
                Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, OriginalStageSize.X, OriginalStageSize.Y));
                return new Point(size.Width, size.Height);
            }
        }

        private void CreateOriginalBar()
        {
            _originalMenu = new GfxWindowControl(OriginalMovieName, "_configMenu", new Point(OriginalStageSize.X, 24))
            {
                Solo = true,
                Visible = false
            };

            // The gear opens the second group: which kind of message the log shows.
            _originalMenu.AddButton("_btConfig", null, () => _originalShowFilters = !_originalShowFilters);

            (string Path, string Caption)[] types =
            {
                ("_btTypeNormal", "Normal"), ("_btTypeParty", "Party"), ("_btTypeGuild", "Guild"), ("_btTypeGens", "Gens"),
            };
            _originalTypeButtons = new GfxWindowButton[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                InputMessageType type = (InputMessageType)i;
                _originalTypeButtons[i] = _originalMenu.AddButton(types[i].Path, types[i].Caption, () => SetInputType(type));
            }

            _originalWhisperFilter = _originalMenu.AddButton("_btFilterWhisper", "Whisper", ToggleWhisperLock);
            _originalSystemFilter = _originalMenu.AddButton("_btFilterSystem", "System", ToggleSystemMessages);
            // The list of blocked players is not there yet.
            _originalMenu.AddButton("_btBlockedUser", "Block", null).Enabled = false;
            _originalBackImage = _originalMenu.AddButton("_btBackImage", null, () => _chatLogWindowRef.ToggleFrame());
            _originalMenu.AddButton("_btResize", null, () => _chatLogWindowRef.CycleSize());
            _originalMenu.AddButton("_btAlpha", null, () => _chatLogWindowRef.CycleBackgroundAlpha());

            (string Path, string Caption, MessageType Type)[] views =
            {
                ("_btFilterNormal", "Normal", MessageType.Chat), ("_btFilterParty", "Party", MessageType.Party),
                ("_btFilterGuild", "Guild", MessageType.Guild), ("_btFilterGens", "Gens", MessageType.Gens),
            };
            _originalViewFilters = new GfxWindowButton[views.Length];
            for (int i = 0; i < views.Length; i++)
            {
                MessageType type = views[i].Type;
                _originalViewFilters[i] = _originalMenu.AddButton(views[i].Path, views[i].Caption, () =>
                    _chatLogWindowRef.ChangeViewType(_chatLogWindowRef.CurrentViewType == type ? MessageType.All : type));
                _originalViewFilters[i].Tag = type;
            }

            Controls.Add(_originalMenu);

            _originalInput = new GfxWindowControl(OriginalMovieName, "_inputBox", new Point(400, 26))
            {
                Solo = true,
                Visible = false,
                X = (int)System.MathF.Round(OriginalInputOffset.X * GfxMovie.InterfaceScale),
                Y = (int)System.MathF.Round(OriginalInputOffset.Y * GfxMovie.InterfaceScale)
            };
            Controls.Add(_originalInput);
        }

        private void ApplyOriginalLayout()
        {
            ViewSize = OriginalSize;
            ControlSize = ViewSize;
            if (_chatInput == null)
                return;

            GfxTextInput.Place(_chatInput, OriginalTextBox);
            GfxTextInput.Place(_whisperIdInput, OriginalWhisperBox, OriginalWhisperColor);
            HideClassicParts();
        }

        /// <summary>The older bar's own background and buttons stay out of the way; their actions are reached through the new row.</summary>
        private void HideClassicParts()
        {
            if (_background != null)
                _background.Visible = false;
            foreach (SpriteControl button in GetAllButtons())
            {
                if (button != null)
                    button.Visible = false;
            }

            if (_originalMenu != null)
                _originalMenu.Visible = _originalInput.Visible = Visible;
        }

        private void UpdateOriginalStates()
        {
            for (int i = 0; i < _originalTypeButtons.Length; i++)
                _originalTypeButtons[i].Selected = i == (int)_currentInputType;

            _originalWhisperFilter.Selected = !_isWhisperLocked;
            _originalSystemFilter.Selected = _chatLogWindowRef.IsSysMsgVisible;
            _originalBackImage.Selected = _chatLogWindowRef.IsFrameVisible;
            foreach (GfxWindowButton filter in _originalViewFilters)
            {
                filter.Visible = _originalShowFilters;
                filter.Selected = filter.Tag is MessageType type && _chatLogWindowRef.CurrentViewType == type;
            }
        }

        private void DrawOriginal(GameTime gameTime)
        {
            if (_originalInput.Window is { } inputBox)
            {
                inputBox.Find("_itTextBox")?.GotoLabel(_chatInput.IsFocused ? "focused" : "default");
                inputBox.Find("_itWhisper")?.GotoLabel(
                    !_isWhisperSendMode ? "disabled" : _whisperIdInput.IsFocused ? "focused" : "default");
            }

            _originalMenu.Draw(gameTime);
            _originalInput.Draw(gameTime);
            _chatInput.Draw(gameTime);
            if (_isWhisperSendMode)
                _whisperIdInput.Draw(gameTime);
        }
    }
}

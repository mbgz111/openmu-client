using System;
using System.Linq;
using System.Threading.Tasks;
using Client.Main.Controllers;
using Client.Main.Controls.UI;
using Client.Main.Controls.UI.SelectCharacter;
using Microsoft.Extensions.Logging;
using Microsoft.Xna.Framework;

namespace Client.Main.Scenes
{
    /// <summary>The character selection screen of the game's own files (Original interface).</summary>
    public partial class SelectCharacterScene
    {
        private OriginalCharacterSelectionControl _originalSelectionChrome;
        private OriginalCharacterCreationDialog _originalCreationDialog;

        /// <summary>True when the screen is drawn from the game's files instead of the Modern roster.</summary>
        private bool UsesOriginalChrome =>
            UiThemeManager.CurrentId == UiThemeId.Original && _originalSelectionChrome != null;

        private void InitializeOriginalChrome()
        {
            if (!OriginalCharacterSelectionControl.Available)
                return;

            _originalSelectionChrome = new OriginalCharacterSelectionControl { Visible = false };
            _originalSelectionChrome.CharacterSelected += OnClassicCharacterSelected;
            _originalSelectionChrome.EmptySlotClicked += OnCreateCharacterButtonClick;
            _originalSelectionChrome.EnterClicked += OnEnterGameButtonClick;
            _originalSelectionChrome.DeleteClicked += OnDeleteCharacterButtonClick;
            _originalSelectionChrome.BackClicked += OnExitButtonClick;
            Controls.Add(_originalSelectionChrome);
        }

        /// <summary>The creation screen replaces the slot list and the selected class is previewed in the 3D world.</summary>
        private async Task OpenOriginalCreationAsync()
        {
            int freeSlots = OriginalCharacterSelectionControl.SlotCount - _characters.Count;
            var dialog = new OriginalCharacterCreationDialog(freeSlots) { Visible = false };
            _originalCreationDialog = dialog;
            dialog.CreateRequested += OnCharacterCreateRequested;
            dialog.CancelRequested += OnCharacterCreationCancelled;
            dialog.SelectionChanged += OnOriginalCreationSelectionChanged;
            PlaceOriginalCreationDialog(dialog);
            Controls.Add(dialog);

            if (_selectWorld != null)
                _selectWorld.Interactive = false;
            _selectWorld?.BeginCreateRoleFace();
            SetSelectionCharactersVisible(false);
            RefreshSelectionUi();

            try
            {
                await dialog.Initialize();
                if (!ReferenceEquals(_originalCreationDialog, dialog))
                    return;
                if (_selectWorld != null)
                    await _selectWorld.ShowCreateRoleFace(dialog.SelectedClass.PreviewModel);

                dialog.Visible = true;
                dialog.BringToFront();
                dialog.FocusName();
                Cursor?.BringToFront();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to open the character creation screen.");
                CloseCharacterCreationDialog();
            }
        }

        /// <summary>
        /// Puts the open area of the panel over the place where the world shows the class preview: the bust stands
        /// a little left of and above the middle of the view, at the same share of the screen at every size.
        /// </summary>
        private static void PlaceOriginalCreationDialog(OriginalCharacterCreationDialog dialog)
        {
            Point screen = UiScaler.VirtualSize;
            Point preview = OriginalCharacterCreationDialog.PreviewCenterUnits;
            int x = (int)(screen.X * 0.43f) - preview.X;
            int y = (int)(screen.Y * 0.37f) - preview.Y;
            dialog.X = Math.Clamp(x, 0, Math.Max(0, screen.X - dialog.ViewSize.X));
            dialog.Y = Math.Clamp(y, 0, Math.Max(0, screen.Y - dialog.ViewSize.Y));
        }

        private void OnOriginalCreationSelectionChanged(object sender, EventArgs e)
        {
            if (sender is OriginalCharacterCreationDialog dialog && ReferenceEquals(dialog, _originalCreationDialog))
                _ = _selectWorld?.ShowCreateRoleFace(dialog.SelectedClass.PreviewModel);
        }

        private void CloseOriginalCreationDialog()
        {
            if (_originalCreationDialog == null)
                return;

            _originalCreationDialog.CreateRequested -= OnCharacterCreateRequested;
            _originalCreationDialog.CancelRequested -= OnCharacterCreationCancelled;
            _originalCreationDialog.SelectionChanged -= OnOriginalCreationSelectionChanged;
            Controls.Remove(_originalCreationDialog);
            _originalCreationDialog.Dispose();
            _originalCreationDialog = null;
        }

        private void UpdateOriginalSelectionState()
        {
            if (_originalSelectionChrome == null)
                return;

            bool ready = IsSelectionReady;
            bool creating = _creationWindow != null || _characterCreationDialog != null || _originalCreationDialog != null;
            bool show = UsesOriginalChrome && ready && !creating;

            _originalSelectionChrome.SetCharacters(_characters.Select(character =>
                new OriginalCharacterSelectionControl.Entry(character.Name, character.Class, character.Level)));
            _originalSelectionChrome.SetSelectedIndex(_currentCharacterIndex);
            _originalSelectionChrome.CanEnter = ready && _deletionDialog == null && _currentCharacterIndex >= 0 &&
                                                !string.IsNullOrWhiteSpace(_currentlySelectedCharacterName);
            if (!show)
                _originalSelectionChrome.CloseMenu();
            _originalSelectionChrome.Visible = show;
        }
    }
}

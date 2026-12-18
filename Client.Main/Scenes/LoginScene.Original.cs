using Client.Main.Controls.UI;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Models;
using Microsoft.Xna.Framework;

namespace Client.Main.Scenes
{
    /// <summary>
    /// The parts of the login screen that come from the game's own files when the Original interface is active:
    /// the Menu and Credit buttons of <c>winLoginSceneBottomUI</c> and the system menu the Menu button opens.
    /// </summary>
    public partial class LoginScene
    {
        private GfxWindowControl _originalMenuButton;
        private GfxWindowControl _originalCreditButton;
        private GfxWindowControl _originalSystemMenu;

        private static bool IsOriginalTheme => UiThemeManager.CurrentId == UiThemeId.Original;

        private void InitializeOriginalChrome()
        {
            _originalMenuButton = new GfxWindowControl("winLoginSceneBottomUI", "_btnMenu", new Point(70, 30))
            {
                Solo = true,
                Align = ControlAlign.Left | ControlAlign.Bottom,
                Margin = new Margin { Left = 14, Bottom = 12 }
            };
            _originalMenuButton.AddButton(string.Empty, "Menu", ToggleOriginalSystemMenu);
            Controls.Add(_originalMenuButton);

            _originalCreditButton = new GfxWindowControl("winLoginSceneBottomUI", "_btnCredit", new Point(70, 30))
            {
                Solo = true,
                Align = ControlAlign.Right | ControlAlign.Bottom,
                Margin = new Margin { Right = 14, Bottom = 12 }
            };
            // There is no credits screen yet, so the button is shown switched off.
            _originalCreditButton.AddButton(string.Empty, "Credit", null).Enabled = false;
            Controls.Add(_originalCreditButton);

            _originalSystemMenu = new GfxWindowControl("SystemMenu", "g_mcSystemMenu.mcSystemMenu", new Point(304, 290))
            {
                Align = ControlAlign.HorizontalCenter | ControlAlign.VerticalCenter,
                Visible = false
            };
            _originalSystemMenu.SetText("tfTitle.textField", "System Menu");
            _originalSystemMenu.AddButton("btnExit", "Exit Game", () => MuGame.ScheduleOnMainThread(() => MuGame.Instance.Exit()));
            // Nothing to go back to from the login screen.
            _originalSystemMenu.AddButton("btnServerSelect", "Select Server", null).Enabled = false;
            _originalSystemMenu.AddButton("btnCharSelect", "Select Character", null).Enabled = false;
            _originalSystemMenu.AddButton("btnClose", "Close", ToggleOriginalSystemMenu);
            Controls.Add(_originalSystemMenu);

            ApplyOriginalChrome();
        }

        private void ToggleOriginalSystemMenu()
        {
            _originalSystemMenu.Visible = !_originalSystemMenu.Visible;
            if (_originalSystemMenu.Visible)
                _originalSystemMenu.BringToFront();
        }

        /// <summary>Shows the game's own chrome with the Original interface and the diagnostic status line without it.</summary>
        private void ApplyOriginalChrome()
        {
            bool original = IsOriginalTheme;
            if (_statusLabel != null)
                _statusLabel.Visible = !original;
            if (_originalMenuButton != null)
                _originalMenuButton.Visible = original && _originalMenuButton.Available;
            if (_originalCreditButton != null)
                _originalCreditButton.Visible = original && _originalCreditButton.Available;
            if (_originalSystemMenu != null && !original)
                _originalSystemMenu.Visible = false;
        }
    }
}

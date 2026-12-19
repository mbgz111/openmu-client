#nullable enable
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Login
{
    /// <summary>
    /// The game's own account box: frame, labels and buttons of <c>Data/Interface/GFx/ServerSelect</c>. The two
    /// text fields of the dialog are laid over the input boxes of the art.
    /// </summary>
    public partial class LoginDialog
    {
        // Stage pixels of the file: the box art and its two input boxes.
        private static readonly Point OriginalStageSize = new(309, 191);
        private static readonly Rectangle OriginalUserBox = new(97, 77, 190, 20);
        private static readonly Rectangle OriginalPasswordBox = new(97, 106, 190, 20);

        private GfxWindowControl? _originalBox;

        private bool IsOriginal => UiThemeManager.CurrentId == UiThemeId.Original && _originalBox is { Available: true };

        private GfxWindowControl CreateOriginalBox()
        {
            var box = new GfxWindowControl("ServerSelect", "g_mcServerSelect.mcAccountBox", OriginalStageSize)
            {
                Visible = false
            };
            // Sign-in through other services belongs to the publisher's own accounts.
            box.Hide("_btnFacebook");
            box.Hide("_btnGoogle");
            box.SetText("tfGameTitle.textField", "MU Online");
            box.SetText("tfID.textField", "Account");
            box.SetText("tfPassword.textField", "Password");
            box.AddButton("mcBottom.btnOk", "OK", AttemptLogin);
            box.AddButton("mcBottom.btnClose", "Cancel", () => CancelButton_Click(this, System.EventArgs.Empty));
            return box;
        }

        private void ApplyOriginalLayout()
        {
            Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, OriginalStageSize.X, OriginalStageSize.Y));
            ControlSize = new Point(size.Width, size.Height);
            ViewSize = ControlSize;

            GfxTextInput.Place(_userInput, OriginalUserBox);
            GfxTextInput.Place(_passwordInput, OriginalPasswordBox);

            _titleLabel.Visible = _serverNameLabel.Visible = _userLabel.Visible = _passwordLabel.Visible = false;
            _line1.Visible = _line2.Visible = false;
            _okButton.Visible = _okButton.Interactive = false;
            _classicOkButton.Visible = _classicOkButton.Interactive = false;
            _classicCancelButton.Visible = _classicCancelButton.Interactive = false;
        }

        private void DrawOriginal(GameTime gameTime)
        {
            _originalBox!.SetText("tfServerName.textField", _serverNameLabel.Text);
            _originalBox.Draw(gameTime);
            _userInput.Draw(gameTime);
            _passwordInput.Draw(gameTime);
        }
    }
}

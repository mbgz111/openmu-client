#nullable enable
using System;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.SelectCharacter;

/// <summary>
/// The game's own box for deleting a character (Original interface): <c>mcCharacterDelete</c> of
/// <c>Data/Interface/GFx/CharacterSelect</c>, with the security code typed into its input box.
/// </summary>
public sealed class OriginalCharacterDeletionDialog : UIControl
{
    private static readonly Point StageSize = new(309, 191);
    private static readonly Rectangle CodeBox = new(57, 96, 190, 20);

    private readonly GfxWindowControl _box;
    private readonly TextFieldControl _codeInput;

    public event EventHandler<string>? DeleteConfirmed;
    public event EventHandler? CancelRequested;

    public OriginalCharacterDeletionDialog(string characterName)
    {
        AutoViewSize = false;
        Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, StageSize.X, StageSize.Y));
        ControlSize = new Point(size.Width, size.Height);
        ViewSize = ControlSize;
        Align = ControlAlign.HorizontalCenter | ControlAlign.VerticalCenter;
        Interactive = true;

        _box = new GfxWindowControl("CharacterSelect", "g_mcCharacterSelect.mcCharacterDelete", StageSize) { Solo = true };
        _box.SetText("txtTitle.textField", "Delete Character");
        _box.SetText("txtMsg.textField", "Enter the security code to delete:");
        _box.SetText("tfServerName.textField", characterName);
        _box.AddButton("mcBottom.btnOk", "OK", Confirm);
        _box.AddButton("mcBottom.btnClose", "Cancel", () => CancelRequested?.Invoke(this, EventArgs.Empty));
        Controls.Add(_box);

        _codeInput = TextFieldControl.Create();
        _codeInput.MaskValue = true;
        GfxTextInput.Place(_codeInput, CodeBox, new Color(255, 157, 0));
        _codeInput.EnterKeyPressed += (_, _) => Confirm();
        _codeInput.Click += (_, _) => _codeInput.OnFocus();
        Controls.Add(_codeInput);
    }

    /// <summary>Puts the caret into the code box (called by the scene once the dialog is shown).</summary>
    public void FocusCode()
    {
        MuGame.ScheduleOnMainThread(() =>
        {
            Scene?.FocusControlIfInteractive(_codeInput);
            _codeInput.OnFocus();
        });
    }

    private void Confirm()
    {
        string code = _codeInput.Value ?? string.Empty;
        if (code.Length == 0)
            return;
        _codeInput.OnBlur();
        DeleteConfirmed?.Invoke(this, code);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        if (Visible && MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
            CancelRequested?.Invoke(this, EventArgs.Empty);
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
        _box.Draw(gameTime);
        _codeInput.Draw(gameTime);
    }
}

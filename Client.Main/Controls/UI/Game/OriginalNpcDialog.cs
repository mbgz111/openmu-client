#nullable enable
using System;
using System.Globalization;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own window for talking to an NPC (Original interface): <c>mcNpcDialogue</c> of
    /// <c>Data/Interface/GFx/NpcDialogue</c>. What the NPC says goes in the text of the window, and every
    /// button of the dialog becomes one of its lines to choose from.
    /// </summary>
    internal sealed class OriginalNpcDialog : GfxWindowControl
    {
        private const string MovieName = "NpcDialogue";
        private const int MaxOptions = 13;

        private static bool? _available;

        private readonly NpcDialogWindowBase _owner;
        private readonly GfxWindowButton[] _options = new GfxWindowButton[MaxOptions];

        public OriginalNpcDialog(NpcDialogWindowBase owner)
            : base(MovieName, "g_mcNpcDialogue.mcNpcDialogue", new Point(327, 639))
        {
            _owner = owner;
            Visible = false;
            DragPath = "btnDrag";

            AddButton("btnClose", null, owner.Hide);
            // One page of text and one page of choices: the arrows of the file have nothing to turn.
            Hide("btnNext");
            Hide("btnPrevious");
            Hide("btnSelNext");
            Hide("btnSelPrevious");
            Hide("mcContributePoint");

            for (int i = 0; i < MaxOptions; i++)
            {
                int index = i;
                _options[i] = AddButton($"btnSelect{i + 1}", null, () => Choose(index));
            }
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>The dialogs are kept for the whole run, like the windows they stand in for.</summary>
        public override bool NonDisposable => true;

        public void Open()
        {
            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, (screen.X - DisplaySize.X) / 2);
            Y = Math.Max(0, (screen.Y - DisplaySize.Y) / 2);
            Visible = true;
            BringToFront();
        }

        private void Choose(int index)
        {
            var buttons = _owner.DialogButtons;
            if (index < buttons.Count && buttons[index].Enabled())
                buttons[index].Click();
        }

        /// <summary>The dialogs of the other themes write their labels in capitals; the game writes them plainly.</summary>
        internal static string Plain(string text) =>
            text.Length > 1 && text == text.ToUpperInvariant()
                ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant())
                : text;

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                // The conversation ended (the hero walked away): the server ignores what the dialog would ask.
                if (MuGame.Network?.GetCharacterService()?.IsNpcDialogOpen == false)
                {
                    _owner.Hide();
                    return;
                }

                string text = string.Join("\n", _owner.BodyLines);
                if (!string.IsNullOrEmpty(_owner.StatusText))
                    text += "\n\n" + _owner.StatusText;
                SetText("tfTitle.textField", Plain(_owner.DialogTitle));
                SetText("taDialogueMent.textField", text);

                var buttons = _owner.DialogButtons;
                for (int i = 0; i < MaxOptions; i++)
                {
                    bool used = i < buttons.Count;
                    _options[i].Visible = used;
                    _options[i].Caption = used ? Plain(buttons[i].Text()) : null;
                    _options[i].Enabled = used && buttons[i].Enabled();
                }
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            if (Window?.Find("taDialogueMent.textField") is { } text)
                text.TextWrap = true;
        }
    }
}

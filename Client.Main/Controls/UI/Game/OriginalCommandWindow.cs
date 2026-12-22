#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>What a player can ask of another player from the command window or the quick menu.</summary>
    public enum PlayerCommand
    {
        None,
        Trade,
        Purchase,
        Party,
        Whisper,
        Guild,
        Alliance,
        HostilityOn,
        HostilityOff,
        AddFriend,
        Follow,
        Duel,
    }

    /// <summary>
    /// The game's own command window (Original interface, key D): <c>mcCommand</c> of
    /// <c>Data/Interface/GFx/CommandWindow</c>, a column of commands. A click picks a command, which then
    /// stays picked; a right click on another player carries it out on that player.
    /// </summary>
    internal sealed class OriginalCommandWindow : GfxWindowControl
    {
        private const string MovieName = "CommandWindow";

        private static readonly (string Button, PlayerCommand Command, int Text, string Fallback)[] Rows =
        {
            ("btnTrade", PlayerCommand.Trade, 943, "Trade"),
            ("btnPurchase", PlayerCommand.Purchase, 1124, "Buy"),
            ("btnParty", PlayerCommand.Party, 944, "Party"),
            ("btnWhisper", PlayerCommand.Whisper, 945, "Whisper"),
            ("btnGuild", PlayerCommand.Guild, 946, "Guild"),
            ("btnGuildUnion", PlayerCommand.Alliance, 1352, "Alliance"),
            ("btnRivalOn", PlayerCommand.HostilityOn, 1321, "Hostility guild"),
            ("btnRivalOff", PlayerCommand.HostilityOff, 1322, "Suspend hostilities"),
            ("btnAddFriend", PlayerCommand.AddFriend, 947, "Add Friend"),
            ("btnFollow", PlayerCommand.Follow, 948, "Follow"),
            ("btnDuel", PlayerCommand.Duel, 949, "Duel"),
        };

        private static readonly Color PickedColor = new(255, 192, 0);

        private static bool? _available;
        private static OriginalCommandWindow? _instance;

        private readonly GfxWindowButton[] _buttons = new GfxWindowButton[Rows.Length];
        private PlayerCommand _picked;

        private OriginalCommandWindow()
            : base(MovieName, "g_mcCommandWindow.mcCommand", new Point(327, 639))
        {
            Visible = false;
            DragPath = "btnDrag";
            SetText("tfTitle.textField", Words(938, "Command Window"));
            SetText("btnDrag.textField", null);
            AddButton("btnClose", null, Close);
            for (int i = 0; i < Rows.Length; i++)
            {
                PlayerCommand command = Rows[i].Command;
                _buttons[i] = AddButton(Rows[i].Button, Words(Rows[i].Text, Rows[i].Fallback), () => Pick(command));
            }
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>The command a right click on a player carries out now; None while the window is closed.</summary>
        public static PlayerCommand Picked =>
            _instance is { Visible: true } window && Usable ? window._picked : PlayerCommand.None;

        public override bool NonDisposable => true;

        private static string Words(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>Opens or closes the window; nothing happens with the other interfaces.</summary>
        public static void Toggle(BaseScene? scene)
        {
            if (!Usable || scene == null)
                return;

            _instance ??= new OriginalCommandWindow();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);
            if (_instance.Visible)
            {
                _instance.Close();
                return;
            }

            // Where the stage of the file has the side windows: on the right, below the top bar.
            _instance._picked = PlayerCommand.None;
            _instance.Align = ControlAlign.None;
            _instance.X = UiScaler.VirtualSize.X - (int)MathF.Round((1024f - 600f) * GfxMovie.InterfaceScale);
            _instance.Y = (int)MathF.Round(25f * GfxMovie.InterfaceScale);
            _instance.Visible = true;
            _instance.BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
        }

        private void Pick(PlayerCommand command) => _picked = _picked == command ? PlayerCommand.None : command;

        private void Close()
        {
            _picked = PlayerCommand.None;
            Visible = false;
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                if (!Usable)
                {
                    Close();
                }
                else
                {
                    for (int i = 0; i < Rows.Length; i++)
                        _buttons[i].Selected = Rows[i].Command == _picked;
                    if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                        Close();
                }
            }

            base.Update(gameTime);
        }

        protected override void OnBeforeDraw()
        {
            // The buttons of the file have no picked look of their own: the picked one keeps its pressed
            // look and gets the gold of the titles on its words.
            for (int i = 0; i < Rows.Length; i++)
            {
                GfxWindowButton button = _buttons[i];
                if (button.Node == null)
                    continue;
                if (button.Selected && !button.Hovered)
                    button.Node.GotoLabel("down");
                if (button.Node.Find(button.CaptionField) is { } caption)
                {
                    caption.Text = button.Caption;
                    caption.TextColor = button.Selected ? PickedColor : null;
                }
            }
        }
    }
}

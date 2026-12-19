#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own window of Doorkeeper Titus (Original interface): <c>mcDuelWatch</c> of
    /// <c>Data/Interface/GFx/DuelWatch</c>, the four colosseums with the two players fighting in each and a
    /// button to go and watch them.
    /// </summary>
    internal sealed class OriginalDuelWatchWindow : GfxWindowControl
    {
        private const string MovieName = "DuelWatch";
        private const int Rooms = 4;

        private static bool? _available;
        private static OriginalDuelWatchWindow? _instance;

        private readonly GfxWindowButton[] _watch = new GfxWindowButton[Rooms];

        private OriginalDuelWatchWindow()
            : base(MovieName, "g_mcDuelWatch.mcDuelWatch", new Point(327, 639))
        {
            Visible = false;
            DragPath = "btnDrag";
            AddButton("btnClose", null, CloseWindow);
            SetText("tfTitle.textField", Words(2698, "Doorkeeper Titus"));
            SetText("tfExplain.textField", Words(2699, "Select an Colosseum you'd like to watch."));
            SetText("btnDrag.textField", null);
            for (int i = 0; i < Rooms; i++)
            {
                int room = i;
                SetText("tfDuelTitle" + i + ".textField", Words(2700, "Colosseum # %d").Replace("%d", (i + 1).ToString()));
                _watch[i] = AddButton("btnDuelWatch" + i, Words(2701, "Watch"), () => Watch(room));
            }
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        private static string Words(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>Opens the window; false when the Original interface is not in use.</summary>
        public static bool TryShow(BaseScene? scene)
        {
            if (!Usable || scene == null)
                return false;

            _instance ??= new OriginalDuelWatchWindow();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);

            if (!_instance.Visible)
            {
                Point screen = UiScaler.VirtualSize;
                _instance.X = Math.Max(0, (screen.X - _instance.DisplaySize.X) / 2);
                _instance.Y = Math.Max(0, (screen.Y - _instance.DisplaySize.Y) / 2 - 30);
                SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
            }

            _instance.Visible = true;
            _instance.BringToFront();
            return true;
        }

        private void Watch(int room)
        {
            _ = MuGame.Network?.GetCharacterService()?.SendDuelChannelJoinRequestAsync((byte)room);
            CloseWindow();
        }

        private void CloseWindow()
        {
            if (!Visible)
                return;
            Visible = false;
            _ = MuGame.Network?.GetCharacterService()?.SendCloseNpcRequestAsync();
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible && MuGame.Network?.GetCharacterState() is { } state)
            {
                for (int i = 0; i < Rooms; i++)
                {
                    state.GetDuelChannel(i, out bool running, out bool open, out string first, out string second);
                    SetText("tfProgressDuel" + i + ".textField",
                        running ? first + "  vs  " + second : Words(2705, "No duel on."));
                    _watch[i].Enabled = running && open;
                }
            }

            base.Update(gameTime);
        }
    }
}

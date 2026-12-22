#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own duel window (Original interface): <c>mcDuel</c> of <c>Data/Interface/GFx/Duel</c>, the
    /// crossed swords with the words of the challenge under them and the two buttons that answer it.
    /// </summary>
    internal sealed class OriginalDuelWindow : GfxWindowControl
    {
        private const string MovieName = "Duel";

        private static bool? _available;
        private static OriginalDuelWindow? _instance;

        private Action? _accept, _refuse;

        private OriginalDuelWindow()
            : base(MovieName, "g_mcDuel.mcDuel", new Point(310, 343))
        {
            Visible = false;
            AddButton("btnOk", Words(228, "OK"), () => Answer(true));
            AddButton("btnCancel", Words(229, "Cancel"), () => Answer(false));
            Hide("btnEnd");
            SetText("tfTitle.textField", Words(949, "Duel"));
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        // The art of the file is see-through; the dark sheet keeps the words readable over the world.
        protected override float BackingOpacity => 0.8f;

        private static string Words(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>
        /// Asks the player about a challenge; false when the Original interface is not in use, so the caller
        /// shows its own question.
        /// </summary>
        public static bool TryShow(BaseScene? scene, string challenger, Action onAccept, Action onRefuse)
        {
            if (!Usable || scene == null)
                return false;

            _instance ??= new OriginalDuelWindow();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);

            // A challenge that was still waiting is refused, as only one can be answered.
            if (_instance.Visible)
                _instance._refuse?.Invoke();

            _instance._accept = onAccept;
            _instance._refuse = onRefuse;
            _instance.SetText("taDuelInfo.textField", challenger + "\n" + Words(910, "You are challenged to a duel."));

            Point screen = UiScaler.VirtualSize;
            _instance.X = Math.Max(0, (screen.X - _instance.DisplaySize.X) / 2);
            _instance.Y = Math.Max(0, (screen.Y - _instance.DisplaySize.Y) / 2 - 30);
            _instance.Visible = true;
            _instance.BringToFront();
            return true;
        }

        private void Answer(bool accept)
        {
            Action? chosen = accept ? _accept : _refuse;
            _accept = null;
            _refuse = null;
            Visible = false;
            chosen?.Invoke();
        }

        protected override void OnLoaded()
        {
            if (Resolve("taDuelInfo.textField") is { } words)
                words.TextWrap = true;
        }
    }
}

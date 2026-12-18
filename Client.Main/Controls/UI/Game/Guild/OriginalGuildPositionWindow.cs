#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets.ServerToClient;

namespace Client.Main.Controls.UI.Game.Guild
{
    /// <summary>
    /// The game's own window for giving a guild member a position (Original interface): <c>mcGuild</c> of
    /// <c>Data/Interface/GFx/GuildPosition</c>, two wide buttons for the two positions a guild master can
    /// give, the question under them and the two buttons that answer it.
    /// </summary>
    internal sealed class OriginalGuildPositionWindow : GfxWindowControl
    {
        private const string MovieName = "GuildPosition";

        /// <summary>The assistant guild master; the packet library of the client has no name for it yet.</summary>
        public const GuildMemberRole AssistantMaster = (GuildMemberRole)64;

        private static bool? _available;
        private static OriginalGuildPositionWindow? _instance;

        private readonly GfxWindowButton _assistant, _battle, _ok;
        private string _member = string.Empty;
        private GuildMemberRole? _chosen;
        private Action<string, GuildMemberRole>? _appoint;

        private OriginalGuildPositionWindow()
            : base(MovieName, "g_mcGuildPosition.mcGuild", new Point(310, 290))
        {
            Visible = false;
            SetText("tfTitle.textField", Words(1307, "Position"));
            _assistant = AddButton("btnType1", Words(1301, "Assist. M."), () => Choose(AssistantMaster));
            _battle = AddButton("btnType2", Words(1302, "Battle M."), () => Choose(GuildMemberRole.BattleMaster));
            _ok = AddButton("btnOk", Words(228, "OK"), Confirm);
            AddButton("btnCancel", Words(229, "Cancel"), Close);
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        // The art of the file is see-through; the dark sheet keeps the words readable over the guild window.
        protected override float BackingOpacity => 0.8f;

        private static string Words(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>The short name the game gives a position in its lists.</summary>
        public static string PositionName(GuildMemberRole role) => role switch
        {
            GuildMemberRole.GuildMaster => Words(1300, "Master"),
            AssistantMaster => Words(1301, "Assist. M."),
            GuildMemberRole.BattleMaster => Words(1302, "Battle M."),
            _ => string.Empty,
        };

        /// <summary>
        /// Opens the window for <paramref name="member"/>; false when the Original interface is not in use.
        /// <paramref name="onAppoint"/> gets the member and the position once the player has confirmed.
        /// </summary>
        public static bool TryShow(BaseScene? scene, string member, GuildMemberRole current, Action<string, GuildMemberRole> onAppoint)
        {
            if (!Usable || scene == null || string.IsNullOrEmpty(member))
                return false;

            _instance ??= new OriginalGuildPositionWindow();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);

            _instance._member = member;
            _instance._appoint = onAppoint;
            _instance._chosen = null;
            _instance._assistant.Enabled = current != AssistantMaster;
            _instance._battle.Enabled = current != GuildMemberRole.BattleMaster;
            _instance.Refresh();

            Point screen = UiScaler.VirtualSize;
            _instance.X = Math.Max(0, (screen.X - _instance.DisplaySize.X) / 2);
            _instance.Y = Math.Max(0, (screen.Y - _instance.DisplaySize.Y) / 2 - 30);
            _instance.Visible = true;
            _instance.BringToFront();
            return true;
        }

        /// <summary>Closes the window if it is open (the guild window was closed, or the member left).</summary>
        public static void CloseIfOpen()
        {
            if (_instance is { Visible: true } window)
                window.Close();
        }

        private void Choose(GuildMemberRole role)
        {
            _chosen = role;
            Refresh();
        }

        private void Refresh()
        {
            _assistant.Selected = _chosen == AssistantMaster;
            _battle.Selected = _chosen == GuildMemberRole.BattleMaster;
            _ok.Enabled = _chosen != null;

            // Text 1314 is "'%s'as a %s" and 1315 the question; before a choice only the member is named.
            string words = Words(1367, "Character '%s'").Replace("%s", _member);
            if (_chosen is { } role)
            {
                string line = Words(1314, "'%s'as a %s");
                int first = line.IndexOf("%s", StringComparison.Ordinal);
                if (first >= 0)
                    line = line[..first] + _member + line[(first + 2)..].Replace("%s", PositionName(role));
                words = line + "\n" + Words(1315, "Do you want to appoint?");
            }

            SetText("taPosMent.textField", words);
        }

        private void Confirm()
        {
            if (_chosen is not { } role)
                return;
            Action<string, GuildMemberRole>? appoint = _appoint;
            string member = _member;
            Close();
            appoint?.Invoke(member, role);
        }

        private void Close()
        {
            _appoint = null;
            _chosen = null;
            Visible = false;
        }

        protected override void OnLoaded()
        {
            if (Resolve("taPosMent.textField") is { } words)
                words.TextWrap = true;
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                if (!Usable)
                    Close();
                else if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                    Close();
            }

            base.Update(gameTime);
        }
    }
}

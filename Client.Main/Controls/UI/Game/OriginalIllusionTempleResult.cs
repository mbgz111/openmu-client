#nullable enable
using System;
using System.Collections.Generic;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own result window of the Illusion Temple (Original interface): <c>g_CursedTempleMatchResult</c> of
    /// <c>Data/Interface/GFx/CursedTempleResult</c>, the banner of the winner or loser on top and the players of the
    /// two teams with what they earned.
    /// </summary>
    internal sealed class OriginalIllusionTempleResult : GfxWindowControl
    {
        public readonly record struct Player(string Name, int Team, string Earned, bool Own);

        private const string MovieName = "CursedTempleResult";
        private const string Result = "mcMatchResult.";
        private const int RowPitch = 15, MaxRows = 6, BannerHeight = 66;
        private const float TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;

        private static readonly Color RowColor = new(171, 171, 171);
        private static readonly Color OwnColor = new(255, 192, 0);

        private static bool? _available;
        private static OriginalIllusionTempleResult? _instance;

        private readonly List<Player>[] _teams = { new(), new() };
        private int _outcome;   // 1 won, -1 lost, 0 neither (draw, or watching)

        private OriginalIllusionTempleResult()
            : base(MovieName, "g_CursedTempleMatchResult", new Point(310, BannerHeight + 450))
        {
            Visible = false;
            SetText(Result + "tfTitle.textField", Words(2369, "Illusion Temple"));
            SetText(Result + "tfAlliedTeam.textField", Words(2387, "MU alliance"));
            SetText(Result + "tfIllusionTeam.textField", Words(2388, "Illusion Sorcery"));
            foreach (string team in new[] { "Allied", "Illusion" })
            {
                SetText(Result + "tf" + team + "Chararcter.textField", Words(681, "Character"));
                SetText(Result + "tf" + team + "Class.textField", null);
                SetText(Result + "tf" + team + "Point.textField", "Exp");
            }

            AddButton(Result + "btnClose", Words(388, "Close"), () => Visible = false);
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        private static string Words(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>Opens the window with a result; false when the Original interface is not in use.</summary>
        public static bool TryShow(BaseScene? scene, int alliedPoints, int illusionPoints, IEnumerable<Player> players, int outcome)
        {
            if (!Usable || scene == null)
                return false;

            _instance ??= new OriginalIllusionTempleResult();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);

            _instance._teams[0].Clear();
            _instance._teams[1].Clear();
            foreach (Player player in players)
                _instance._teams[player.Team == 0 ? 0 : 1].Add(player);
            _instance._outcome = outcome;
            // The field beside the name of the team shows its points.
            _instance.SetText(Result + "tfAlliedGuild.textField", alliedPoints.ToString());
            _instance.SetText(Result + "tfIllusionGuild.textField", illusionPoints.ToString());

            Point screen = UiScaler.VirtualSize;
            _instance.X = Math.Max(0, (screen.X - _instance.DisplaySize.X) / 2);
            _instance.Y = Math.Max(0, (screen.Y - _instance.DisplaySize.Y) / 2);
            _instance.Visible = true;
            _instance.BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
            return true;
        }

        protected override void OnLoaded()
        {
            // The lists of the file are one stretched text area each; the rows are written over them.
            foreach (string list in new[] { "slAlliedTeamInfo", "slIllusionTeamInfo" })
                if (Resolve(Result + list + ".textField") is { } field)
                    field.Visible = false;
        }

        protected override void OnBeforeDraw()
        {
            if (Resolve("mcWinLose") is { } banner)
                banner.Visible = _outcome != 0;
            if (Resolve("mcWinLose.mcWinResult") is { } win)
                win.Visible = _outcome > 0;
            if (Resolve("mcWinLose.mcLoseResult") is { } lose)
                lose.Visible = _outcome < 0;
        }

        protected override float BackingOpacity => 0.8f;

        public override void DrawAfter(GameTime gameTime)
        {
            base.DrawAfter(gameTime);
            if (!Visible || !Ready || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            float scale = GfxMovie.InterfaceScale;
            Vector2 origin = DisplayRectangle.Location.ToVector2();
            void Centred(string text, float left, float y, Color color)
            {
                Vector2 size = OrnateDraw.Measure(text, TextSize);
                Vector2 at = origin + new Vector2(left, y) * scale + new Vector2((68f * scale - size.X) / 2f, 0f);
                OrnateDraw.Text(spriteBatch, text, UiScaler.SnapToPixel(at), TextSize, color);
            }

            for (int team = 0; team < 2; team++)
            {
                float top = BannerHeight + (team == 0 ? 113 : 286) + 4;
                for (int i = 0; i < _teams[team].Count && i < MaxRows; i++)
                {
                    Player player = _teams[team][i];
                    Color color = player.Own ? OwnColor : RowColor;
                    Centred(player.Name, 50, top + i * RowPitch, color);
                    Centred(player.Earned, 221, top + i * RowPitch, color);
                }
            }
        }
    }
}

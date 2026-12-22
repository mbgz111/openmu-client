#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets.ClientToServer;

namespace Client.Main.Controls.UI.Game.Gens
{
    /// <summary>
    /// The game's own gens window (Original interface): <c>mcGensRanking</c> of
    /// <c>Data/Interface/GFx/GensRanking</c>, the mark of the gens, four rows of figures and the description.
    /// It only informs; the steward is talked to in the NPC dialog (<see cref="GensNpcDialog"/>).
    /// </summary>
    internal sealed class OriginalGensWindow : GfxWindowControl
    {
        private const string MovieName = "GensRanking";

        private static bool? _available;

        private readonly GensManager _gens;

        public OriginalGensWindow(GensManager gens)
            : base(MovieName, "g_mcGensRanking.mcGensRanking", new Point(327, 639))
        {
            _gens = gens;
            Visible = false;
            DragPath = "btnDrag";
            AddButton("btnClose", null, () => Visible = false);
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        public void Open()
        {
            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, screen.X - DisplaySize.X - 10);
            Y = Math.Max(0, (screen.Y - DisplaySize.Y) / 2);
            Visible = true;
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
            _ = MuGame.Network?.GetCharacterService()?.SendGensRankingRequestAsync();
        }

        /// <summary>Name of a rank (1 = the highest) from the list of the game, text 3104.</summary>
        private static string RankName(uint rank)
        {
            string[] names = GensNpcDialog.GameText(3104, string.Empty).Split('#');
            return rank >= 1 && rank <= names.Length ? names[rank - 1] : rank == 0 ? "-" : rank.ToString();
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                {
                    Scene?.ConsumeKeyboardEscape();
                    Visible = false;
                    return;
                }

                bool member = _gens.IsMember;
                SetText("tfTitle.textField", GensNpcDialog.GameText(3090, "Gens Info Window"));
                SetText("tfGensTeam.textField", GensNpcDialog.GameText(3091, "Gens"));
                SetText("tfGensRanking.textField", GensNpcDialog.GameText(3098, "Gens Ranking"));
                SetText("tfRanking.textField", GensNpcDialog.GameText(3095, "Level:").TrimEnd(':'));
                // "Gain Contribution" (3096) does not fit the field of the file: the short word of text 2994 does.
                SetText("tfContribution.textField", GensNpcDialog.GameText(2994, "Contribution: %lu").Split(':')[0]);

                SetText("tfGensTeamValue.textField", member ? GensNpcDialog.Name(_gens.Gens) : "-");
                SetText("tfGensRankingValue.textField", member && _gens.RankingPosition > 0 ? _gens.RankingPosition.ToString() : "-");
                SetText("tfRankingValue.textField", member ? RankName(_gens.Rank) : "-");
                SetText("tfGrade.textField", string.Empty);
                SetText("tfContributionValue.textField", member ? _gens.Contribution.ToString() : "-");

                SetText("taGensState.textField", !member
                    ? GensNpcDialog.GameText(3094, "You have not joined a gens.")
                    : _gens.NextRankContribution > 0
                        ? GensNpcDialog.FormatNumber(3097, "The amount of contribution needed for promotion to the next rank is %d.", _gens.NextRankContribution)
                        : string.Empty);
                SetText("tfGensInfo.textField", GensNpcDialog.GameText(3100, "Gens Description"));
                SetText("taGensInfoMent.textField",
                    GensNpcDialog.GameText(3101, string.Empty) + "\n\n" + GensNpcDialog.GameText(3102, string.Empty).Replace("## ", "\n\n").Replace("##", "\n\n"));
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            foreach (string area in new[] { "taGensState", "taGensInfoMent" })
            {
                if (Window?.Find(area + ".textField") is { } text)
                    text.TextWrap = true;
            }
        }

        protected override void OnBeforeDraw()
        {
            if (Window == null)
                return;
            if (Window.Find("mcMark_D") is { } duprian)
                duprian.Visible = _gens.Gens == GensType.Duprian;
            if (Window.Find("mcMark_V") is { } vanert)
                vanert.Visible = _gens.Gens == GensType.Vanert;
        }
    }
}

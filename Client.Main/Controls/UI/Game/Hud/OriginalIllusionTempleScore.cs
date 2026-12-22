#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>
    /// The game's own score board of the Illusion Temple (Original interface): the sheet of
    /// <c>Data/Interface/GFx/CursedTempleScore</c> with the marks of the two sides and their points in large stone
    /// digits. It comes up at the top of the screen for a few seconds whenever a side scores.
    /// </summary>
    internal sealed class OriginalIllusionTempleScore : GfxWindowControl
    {
        private const string MovieName = "CursedTempleScore";

        // Stage pixels of the file: the marks and the plates are 374 wide, the digits end 233 below the top.
        private const int StageWidth = 374, StageHeight = 236;
        private const float StageTop = 127f / 768f;
        private const double ShownSeconds = 4.0, FadeSeconds = 0.4;

        private static bool? _available;

        private int _allied = -1, _illusion = -1;
        private double _shownFor = double.MaxValue;

        public OriginalIllusionTempleScore()
            : base(MovieName, "gCursedTempleScore.mcCursedTempleScore", new Point(StageWidth, StageHeight))
        {
            Visible = false;
            Interactive = false;
            SetText("tfAlliedTeam.textField", Words(2387, "MU alliance"));
            SetText("tfIllusionTeam.textField", Words(2388, "Illusion Sorcery"));
        }

        /// <summary>True when the Original interface is on and the game data has the sheet.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override void Update(GameTime gameTime)
        {
            bool inTemple = Usable && IllusionTempleSkillBar.Instance.Visible;
            if (!inTemple)
            {
                _allied = _illusion = -1;
                _shownFor = double.MaxValue;
            }
            else
            {
                var hud = InstancedEventHud.Instance;
                if (hud.AlliedPoints != _allied || hud.IllusionPoints != _illusion)
                {
                    // The first state of a match only sets the numbers; after it every point brings the board up.
                    bool scored = _allied >= 0 && (hud.AlliedPoints > _allied || hud.IllusionPoints > _illusion);
                    _allied = hud.AlliedPoints;
                    _illusion = hud.IllusionPoints;
                    if (scored)
                        _shownFor = 0;
                }
                else if (_shownFor < ShownSeconds)
                {
                    _shownFor += gameTime.ElapsedGameTime.TotalSeconds;
                }
            }

            Visible = inTemple && _shownFor < ShownSeconds;
            if (Visible)
            {
                float scale = GfxMovie.InterfaceScale;
                Point screen = UiScaler.VirtualSize;
                X = (screen.X - (int)MathF.Round(StageWidth * scale)) / 2;
                Y = (int)MathF.Round(screen.Y * StageTop);
                double edge = Math.Min(_shownFor, ShownSeconds - _shownFor);
                Alpha = (float)Math.Clamp(edge / FadeSeconds, 0.0, 1.0);
            }

            base.Update(gameTime);
        }

        protected override void OnBeforeDraw()
        {
            SetDigits("mcAlliedScore.mcAllied", _allied);
            SetDigits("mcIllusionScore.mcIllusion", _illusion);
        }

        /// <summary>One digit stands in the middle; two stand side by side (each digit sprite has the ten digits as frames).</summary>
        private void SetDigits(string prefix, int points)
        {
            points = Math.Clamp(points, 0, 99);
            GfxNode? tens = Resolve(prefix + "TwoDigit"), ones = Resolve(prefix + "OneDigit"), single = Resolve(prefix + "SingleDigit");
            bool two = points >= 10;
            if (tens != null)
            {
                tens.Visible = two;
                tens.GotoFrame(points / 10);
            }

            if (ones != null)
            {
                ones.Visible = two;
                ones.GotoFrame(points % 10);
            }

            if (single != null)
            {
                single.Visible = !two;
                single.GotoFrame(points % 10);
            }
        }

        private static string Words(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>The board is only shown; a click goes through to the world.</summary>
        public override bool OnClick() => false;
    }
}

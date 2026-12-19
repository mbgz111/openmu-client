#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Models;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>
    /// The game's own summary of the quests in progress (Original interface): the small sheet of
    /// <c>Data/Interface/GFx/QuestSummary</c> at the right edge, a red bar that moves it, a button that folds it and
    /// below them what each quest still asks for. It shows while a quest is in progress.
    /// </summary>
    internal sealed class OriginalQuestSummary : GfxWindowControl
    {
        private const string MovieName = "QuestSummary";

        // Stage pixels of the file: the bar is 290 wide and 24 high, the ground of the list starts below it.
        private const int StageWidth = 290, BarHeight = 24, GroundTop = 23, GroundArt = 120;
        private const float GroundScaleX = 2.42f;
        private const int LinePitch = 15, PadX = 10, PadY = 6, MaxLines = 12;
        private const float TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;

        private static readonly Color Gold = new(255, 192, 0);
        private static readonly Color Words = new(204, 204, 204);
        private static readonly Color Done = new(120, 200, 120);

        private static bool? _available;

        private readonly GfxWindowButton _fold;
        private readonly List<(string Text, Color Color)> _lines = new();
        private bool _folded, _placed;

        public OriginalQuestSummary()
            : base(MovieName, "scene", new Point(StageWidth, GroundTop + MaxLines * LinePitch + 2 * PadY))
        {
            Visible = false;
            DragPath = "_dragBtn";
            _fold = AddButton("_minBtn", null, () => _folded = !_folded);
            SetText("_title.textField", GlobalText.Get(3401) is { Length: > 0 } title ? title : "My Quests");
        }

        /// <summary>True when the Original interface is on and the game data has the sheet.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        private int GroundHeight => _lines.Count * LinePitch + 2 * PadY;

        public override void Update(GameTime gameTime)
        {
            _lines.Clear();
            if (Usable && MuGame.Network?.GetQuestLog() is { } log)
            {
                foreach (QuestLog.Quest quest in log.ActiveQuests.Values.OrderBy(q => q.Id.Group).ThenBy(q => q.Id.Number))
                {
                    if (_lines.Count >= MaxLines - 1)
                        break;
                    _lines.Add(($"Quest {quest.Id.Group}/{quest.Id.Number}", Gold));
                    foreach (QuestLog.Condition condition in quest.Conditions)
                    {
                        if (_lines.Count >= MaxLines)
                            break;
                        _lines.Add(($"{QuestLog.ConditionText(condition)}  {Math.Min(condition.CurrentCount, condition.RequiredCount)} / {condition.RequiredCount}",
                            condition.IsMet ? Done : Words));
                    }
                }
            }

            Visible = _lines.Count > 0;
            if (Visible)
            {
                // The control covers the bar, and the list only while it is open, so a click beside them reaches the world.
                ControlSize = new Point(StageWidth, _folded ? BarHeight : GroundTop + GroundHeight);
                ViewSize = ControlSize;
                if (!_placed)
                {
                    _placed = true;
                    X = UiScaler.VirtualSize.X - (int)MathF.Round((StageWidth + 6) * GfxMovie.InterfaceScale);
                    Y = (int)MathF.Round(UiScaler.VirtualSize.Y * 0.36f);
                }

                _fold.Selected = _folded;
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            // The list of the file is one stretched text area which its scripts fill; the lines are written here.
            if (Resolve("mcList") is { } list)
                list.Visible = false;
        }

        protected override void OnBeforeDraw()
        {
            if (Resolve("bg") is not { } ground)
                return;
            ground.Visible = !_folded;
            ground.SetScale(GroundScaleX, GroundHeight / (float)GroundArt);
        }

        public override void DrawAfter(GameTime gameTime)
        {
            base.DrawAfter(gameTime);
            if (!Visible || !Ready || _folded || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            float scale = GfxMovie.InterfaceScale;
            Rectangle box = DisplayRectangle;
            float width = (StageWidth - 2 * PadX) * scale;
            for (int i = 0; i < _lines.Count; i++)
            {
                (string text, Color color) = _lines[i];
                var at = new Vector2(box.X + PadX * scale, box.Y + (GroundTop + PadY + i * LinePitch) * scale);
                OrnateDraw.Text(spriteBatch, PlayerShopUi.Ellipsize(text, TextSize, width), at, TextSize, color, Alpha);
            }
        }

        /// <summary>The bar and its button use a click; the list lets it through to the world.</summary>
        public override bool OnClick() => Buttons.Any(button => button.Hovered);
    }
}

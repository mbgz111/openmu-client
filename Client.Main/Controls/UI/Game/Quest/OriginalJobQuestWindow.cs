#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Game.Quest;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Models;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own window of the class change quests (Original interface): <c>mcJobChangeQuest</c> of
    /// <c>Data/Interface/GFx/NpcJobChangeQuest</c>. The NPC's words and the state of the quest stand above,
    /// the items the NPC asks for below, with the button that carries on. <see cref="QuestDialogControl"/>
    /// keeps the quest itself and is told what the player chose.
    /// </summary>
    internal sealed class OriginalJobQuestWindow : GfxWindowControl
    {
        private const string MovieName = "NpcJobChangeQuest";
        private const string One = "mcRequireItem.", Three = "mcRequireItem3Piece.";
        private const int PreviewSize = 96;

        // Item cell of the file: 25 stage pixels at 1.04 x 1.92.
        private const float CellSize = 25f * 1.04f * 1.92f;
        private static readonly Vector2 OneCell = new(76f, 422f);
        private static readonly Vector2[] ThreeCells = { new(54f, 380f), new(54f, 445f), new(54f, 509f) };

        private static bool? _available;
        private static OriginalJobQuestWindow? _instance;

        private readonly GfxWindowButton _carryOnOne, _carryOnThree;
        private readonly List<(Vector2 Cell, ItemDefinition Definition)> _figures = new();
        private QuestDialogControl? _owner;
        private bool _three;

        private OriginalJobQuestWindow()
            : base(MovieName, "g_mcNpcJobChangeQuest.mcJobChangeQuest", new Point(327, 639))
        {
            Visible = false;
            DragPath = "btnDrag";
            AddButton("btnClose", null, Refuse);
            Hide("btnSelect1");
            Hide("btnSelect2");
            Hide("btnSelect3");
            _carryOnOne = AddButton(One + "btnCompleteItem", "OK", CarryOn);
            _carryOnThree = AddButton(Three + "btnCompleteItemPiece", "OK", CarryOn);
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        /// <summary>Shows the quest the dialog holds; false when the Original interface is not in use.</summary>
        public static bool TryShow(BaseScene? scene, QuestDialogControl owner)
        {
            if (!Usable || scene == null || owner.CurrentQuest == null)
                return false;

            _instance ??= new OriginalJobQuestWindow();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);
            _instance.Fill(owner);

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

        public static void HideWindow()
        {
            if (_instance != null)
                _instance.Visible = false;
        }

        private void Fill(QuestDialogControl owner)
        {
            _owner = owner;
            QuestDialogControl.QuestData quest = owner.CurrentQuest!;

            SetText("tfTitle.textField", quest.NpcName ?? string.Empty);
            SetText("tfQuestTitle.textField", quest.Title ?? string.Empty);

            var words = new StringBuilder((quest.Description ?? string.Empty).Replace("\\n", "\n"));
            if (!string.IsNullOrEmpty(quest.StateText))
                words.Append("\n\n").Append(quest.StateText);
            foreach (QuestDialogControl.QuestRequirement need in quest.Requirements)
                words.Append('\n').Append(need.Label).Append(": ").Append(need.CurrentValue).Append(" / ").Append(need.RequiredValue);
            if (!string.IsNullOrEmpty(quest.BlockReason))
                words.Append("\n\n").Append(quest.BlockReason);
            SetText("taQuestMent.textField", words.ToString());

            List<QuestDialogControl.QuestItem> items = quest.RequiredItems;
            _three = items.Count > 1;
            _figures.Clear();

            string caption = owner.InfoOnly ? "OK" : "Continue";
            _carryOnOne.Caption = _carryOnThree.Caption = caption;

            SetText(One + "tfItemName.textField", items.Count == 1 ? Line(items[0]) : string.Empty);
            for (int i = 0; i < ThreeCells.Length; i++)
                SetText(Three + "tfItemPiece" + (i + 1) + ".textField", _three && i < items.Count ? Line(items[i]) : string.Empty);

            for (int i = 0; i < items.Count && i < (_three ? ThreeCells.Length : 1); i++)
            {
                if (ItemDatabase.GetItemDefinition(items[i].Group, items[i].Id) is { } definition)
                    _figures.Add((_three ? ThreeCells[i] : OneCell, definition));
            }
        }

        private static string Line(QuestDialogControl.QuestItem item) =>
            $"{item.Name}  {item.CurrentCount} / {item.RequiredCount}";

        private void CarryOn()
        {
            Visible = false;
            _owner?.OriginalAccept();
        }

        private void Refuse()
        {
            Visible = false;
            _owner?.OriginalReject();
        }

        protected override void OnLoaded()
        {
            if (Resolve("taQuestMent.textField") is { } words)
                words.TextWrap = true;

            // The name fields are cut for short names; a wider owner keeps the size of the letters.
            Resolve(One + "tfItemName")?.SetScale(1.5f, 1f);
            for (int i = 1; i <= ThreeCells.Length; i++)
                Resolve(Three + "tfItemPiece" + i)?.SetScale(1.2f, 1f);
        }

        protected override void OnBeforeDraw()
        {
            int count = _owner?.CurrentQuest?.RequiredItems.Count ?? 0;
            if (Resolve("mcRequireItem") is { } one)
                one.Visible = !_three;
            if (Resolve("mcRequireItem3Piece") is { } three)
                three.Visible = _three;
            if (Resolve(One + "isItem") is { } cell)
                cell.Visible = count == 1;
            for (int i = 0; i < ThreeCells.Length; i++)
            {
                if (Resolve(Three + "isItemPiece" + (i + 1)) is { } piece)
                    piece.Visible = i < count;
            }

            _carryOnOne.Visible = !_three;
            _carryOnThree.Visible = _three;
        }

        public override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);
            if (Status != GameControlStatus.Ready || !Visible || _figures.Count == 0)
                return;

            SpriteBatch? spriteBatch = GraphicsManager.Instance.Sprite;
            if (spriteBatch == null)
                return;

            SpriteBatchScope? scope = null;
            if (!SpriteBatchScope.BatchIsBegun)
            {
                scope = new SpriteBatchScope(spriteBatch, SpriteSortMode.Deferred, BlendState.AlphaBlend,
                    SamplerState.LinearClamp, transform: UiScaler.SpriteTransform);
            }

            try
            {
                const float scale = GfxMovie.InterfaceScale;
                Point origin = DisplayRectangle.Location;
                foreach (var (cell, definition) in _figures)
                {
                    Texture2D? figure = BmdPreviewRenderer.TryGetCachedPreview(definition, PreviewSize, PreviewSize)
                        ?? BmdPreviewRenderer.GetPreview(definition, PreviewSize, PreviewSize);
                    if (figure == null)
                        continue;

                    var box = new Rectangle(
                        origin.X + (int)(cell.X * scale), origin.Y + (int)(cell.Y * scale),
                        (int)(CellSize * scale), (int)(CellSize * scale));
                    spriteBatch.Draw(figure, box, Color.White * Alpha);
                }
            }
            finally
            {
                scope?.Dispose();
            }
        }
    }
}

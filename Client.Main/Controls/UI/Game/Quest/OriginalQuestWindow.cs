#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Networking.PacketHandling.Handlers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets;

namespace Client.Main.Controls.UI.Game.Quest
{
    /// <summary>
    /// The game's own quest window (Original interface, key T): <c>mcMyQuestInfo</c> of
    /// <c>Data/Interface/GFx/MyQuestInfo</c>. The kinds of quest are listed on the left; on the right the quests
    /// in progress with their requirements and rewards, or the class change quest.
    /// </summary>
    internal sealed class OriginalQuestWindow : GfxWindowControl
    {
        private const string MovieName = "MyQuestInfo";
        private const int TabQuest = 0, TabClass = 1, TabEvent = 2, TabCount = 3;

        // Left list (stage units of the window).
        private const float TabX = 29f, TabY = 118f, TabPitch = 20f, TabWidth = 164f, TabTextX = 8.55f;
        private const float HeadingX = 56f, HeadingY = 87f, TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;

        // Quest cards of the right panel (stage units of the panel).
        private const int QuestRows = 4;
        private const float QuestX = 33f, QuestY = 103f, QuestPitch = 23.5f;

        private const float ArrowHeight = 14f, ThumbArtHeight = 41f, TrackArtHeight = 40f;
        private const int ConditionRows = 4, RewardRows = 4;

        private static readonly Color HeadingColor = new(237, 237, 237);
        private static readonly Color HoverFill = new Color(255, 255, 255) * 0.08f;
        private static readonly Color SelectedFill = new Color(255, 192, 0) * 0.16f;

        private static bool? _available;

        private readonly QuestLog _log;
        private readonly GfxWindowButton[] _tabs = new GfxWindowButton[TabCount];
        private readonly GfxWindowButton[] _questRows = new GfxWindowButton[QuestRows];
        private readonly GfxWindowButton _giveUp;
        private readonly (string Path, float Height)[] _bars =
        {
            ("mcMyQuest.sbMyQuest", 98f),
            ("mcMyQuest.sbQuestMent", 100f),
            ("mcMyQuest.sbConditions", 68f),
            ("mcMyQuest.sbRewards", 68f),
        };

        private int _tab;
        private int _scroll;
        private int _conditionScroll;
        private int _rewardScroll;
        private ushort? _selectedGroup;
        private List<QuestJournalWindow.Row> _rows = new();
        private QuestLog.Quest? _selected;

        public OriginalQuestWindow(QuestLog log)
            : base(MovieName, "g_mcMyQuestInfo.mcMyQuestInfo", new Point(532, 639))
        {
            _log = log;
            Visible = false;
            DragPath = "btnDrag";

            AddButton("btnClose", null, Close);
            SetText("tfTitle.textField", Text(1140, "Quest"));
            // The heading of the list is a narrow field stretched to three times its width: written by the code.
            Hide("tfTabTypeTitle");

            _tabs[TabQuest] = AddButton("tab0", Text(1140, "Quest"), () => SelectTab(TabQuest));
            _tabs[TabClass] = AddButton("tab1", Text(2821, "Change Class"), () => SelectTab(TabClass));
            // The server does not tell how many times the event maps were entered: the line is there, switched off.
            _tabs[TabEvent] = AddButton("tab2", Text(2824, "Castle/Temple"), null);
            _tabs[TabEvent].Enabled = false;

            for (int i = 0; i < QuestRows; i++)
            {
                int row = i;
                _questRows[i] = AddButton("mcMyQuest.quest" + i, null, () => ClickQuest(row));
                _questRows[i].CaptionField = "textField1";
            }

            AddButton("mcMyQuest.sbMyQuest.upArrow", null, () => ScrollQuests(-1));
            AddButton("mcMyQuest.sbMyQuest.downArrow", null, () => ScrollQuests(1));
            AddButton("mcMyQuest.sbConditions.upArrow", null, () => _conditionScroll--);
            AddButton("mcMyQuest.sbConditions.downArrow", null, () => _conditionScroll++);
            AddButton("mcMyQuest.sbRewards.upArrow", null, () => _rewardScroll--);
            AddButton("mcMyQuest.sbRewards.downArrow", null, () => _rewardScroll++);

            _giveUp = AddButton("mcMyQuest.btnQuestGiveUp", Text(2823, "Give Up Quest"), GiveUp);

            // Parts for things this client does not have: going to the quest at once, the entries of the event
            // maps, the guide quests, the pictures of the items a class change asks for.
            Hide("mcMyQuest.btnLeaveQuestImmediately");
            Hide("mcMyQuest.scrollingMyQuest");
            Hide("mcEventMapEnterCountInfo");
            Hide("mcMyGuideQuest");
            Hide("mcJobChange.mcRequireItem");
            Hide("mcJobChange.mcRequireMob");
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        public void Open()
        {
            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, (screen.X - DisplaySize.X) / 2);
            Y = Math.Max(0, (screen.Y - DisplaySize.Y) / 2);
            Visible = true;
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
            _ = MuGame.Network?.GetCharacterService()?.SendActiveQuestListRequestAsync();
        }

        public void Close() => Visible = false;

        private static string Text(int key, string fallback)
        {
            string text = GlobalText.Get(key);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        private void SelectTab(int tab)
        {
            _tab = tab;
            PlayClickSound();
        }

        private void ClickQuest(int row)
        {
            int index = _scroll + row;
            if (index >= _rows.Count)
                return;
            _selectedGroup = _rows[index].Id.Group;
            _conditionScroll = _rewardScroll = 0;
            PlayClickSound();
        }

        private void ScrollQuests(int step) => _scroll += step;

        private void GiveUp()
        {
            if (_selected is not { } quest)
                return;
            var id = quest.Id;
            RequestDialog.Show(
                Text(2817, "If you give up, you will not be able to continue with this or any related quests. Do you really want to give up?"),
                onAccept: () => _ = MuGame.Network?.GetCharacterService()?.SendQuestCancelRequestAsync(id.Number, id.Group));
        }

        // ─────────────────────────────── Frame ───────────────────────────────

        protected override void OnLoaded()
        {
            if (Window == null || Movie == null)
                return;

            // The list of the file is one stretched text area that its scripts fill with lines: here every
            // line is a row of the file, and the area stays below them to draw the band of the chosen line.
            if (Resolve("TabScrollingList") is { } list)
            {
                list.SetScale(1f, 1f);
                if (list.Find("textField") is { } field)
                    field.Visible = false;
                list.Painter = PaintTabBands;
            }

            for (int i = 0; i < TabCount; i++)
            {
                if (Movie.Attach(Window, "TabListItemRenderer", "tab" + i, TabX, TabY + TabPitch * i) is { } tab
                    && tab.Find("mcNew") is { } mark)
                    mark.Visible = false;
            }

            if (Resolve("mcMyQuest") is { } panel)
            {
                for (int i = 0; i < QuestRows; i++)
                {
                    if (Movie.Attach(panel, "QuestNameCardItemRender", "quest" + i, QuestX, QuestY + QuestPitch * i) is { } card
                        && card.Find("mcCheck") is { } check)
                        check.Visible = false;
                }

                foreach (string area in new[] { "taQuestMent", "taConditionsValue", "taRewardsValue" })
                {
                    if (panel.Find(area + ".textField") is { } text)
                        text.TextWrap = true;
                }
            }

            // The bars of the file are squeezed to the height of their lists; its scripts straighten them.
            foreach (var (path, height) in _bars)
            {
                if (Resolve(path) is not { } bar)
                    continue;
                bar.SetScale(1f, 1f);
                bar.Find("downArrow")?.MoveTo(0f, height - ArrowHeight);
                if (bar.Find("track") is { } track)
                    track.SetScale(1f, (height - 2f * ArrowHeight + 6f) / TrackArtHeight);
            }

            if (Resolve("mcJobChange") is { } job)
            {
                foreach (string area in new[] { "taJobQuestMent", "taQuestState" })
                {
                    if (job.Find(area) is not { } node)
                        continue;
                    node.SetScale(1f, 1f);
                    if (node.Find("textField") is { } text)
                        text.TextWrap = true;
                }
            }
        }

        private void PaintTabBands(GfxDrawContext context, GfxNode node, GfxMatrix world, float alpha)
        {
            for (int i = 0; i < TabCount; i++)
            {
                bool selected = i == _tab;
                if (!selected && !(_tabs[i].Hovered && _tabs[i].Enabled))
                    continue;
                float y = TabY - node.Y + TabPitch * i;
                context.FillBox(world, new GfxRect(-4f, y, TabWidth - 4f, y + TabPitch - 1f), (selected ? SelectedFill : HoverFill) * alpha);
            }
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                if (!Usable)
                {
                    Close();
                    return;
                }

                Refresh();
                if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                {
                    Scene?.ConsumeKeyboardEscape();
                    Close();
                }
            }

            base.Update(gameTime);
        }

        public override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);
            if (!Visible || !Ready || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            float left = DisplayRectangle.X + HeadingX * GfxMovie.InterfaceScale;
            float top = DisplayRectangle.Y + HeadingY * GfxMovie.InterfaceScale;
            PlayerShopUi.DrawText(spriteBatch, Text(3401, "My Quests"), new Vector2(left, top), HeadingColor, TextSize, Alpha, shadow: false);
        }

        /// <summary>Box of a part of the right panel on screen, from its place in the window (stage units).</summary>
        private Rectangle PanelBox(float x, float y, float width, float height)
        {
            const float scale = GfxMovie.InterfaceScale;
            return new Rectangle(
                DisplayRectangle.X + (int)((205f + x) * scale),
                DisplayRectangle.Y + (int)(y * scale),
                (int)(width * scale),
                (int)(height * scale));
        }

        private void Refresh()
        {
            _rows = QuestJournalWindow.BuildRows(_log);
            _selected = QuestJournalWindow.ResolveSelection(_log, _selectedGroup);

            var mouse = MuGame.Instance.UiMouseState;
            int wheel = Math.Sign(mouse.ScrollWheelValue - MuGame.Instance.PrevUiMouseState.ScrollWheelValue);
            if (wheel != 0 && _tab == TabQuest)
            {
                if (PanelBox(31f, 100f, 270f, 98f).Contains(mouse.Position)) _scroll -= wheel;
                else if (PanelBox(22f, 376f, 280f, 72f).Contains(mouse.Position)) _conditionScroll -= wheel;
                else if (PanelBox(22f, 479f, 280f, 72f).Contains(mouse.Position)) _rewardScroll -= wheel;
            }

            _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _rows.Count - QuestRows));

            for (int i = 0; i < TabCount; i++)
                _tabs[i].Selected = i == _tab;

            for (int i = 0; i < QuestRows; i++)
            {
                int index = _scroll + i;
                bool used = _tab == TabQuest && index < _rows.Count;
                _questRows[i].Visible = used;
                _questRows[i].Caption = used ? _rows[index].Title : null;
                _questRows[i].Selected = used && _selected != null && _rows[index].Id == _selected.Id;
            }

            _giveUp.Enabled = _selected != null;

            if (_selected is { } quest)
            {
                var conditions = QuestJournalWindow.ConditionLines(quest).Select(c => $"{c.Text}  {c.Value}").ToList();
                var rewards = QuestJournalWindow.RewardLines(quest);
                _conditionScroll = Math.Clamp(_conditionScroll, 0, Math.Max(0, conditions.Count - ConditionRows));
                _rewardScroll = Math.Clamp(_rewardScroll, 0, Math.Max(0, rewards.Count - RewardRows));

                SetText("mcMyQuest.taQuestMent.textField",
                    $"Quest {quest.Id.Group}/{quest.Id.Number}\n{Text(931, "Quest: In Progress")}");
                SetText("mcMyQuest.taConditionsValue.textField", string.Join("\n", conditions.Skip(_conditionScroll).Take(ConditionRows)));
                SetText("mcMyQuest.taRewardsValue.textField", string.Join("\n", rewards.Skip(_rewardScroll).Take(RewardRows)));
                SetThumb(2, _conditionScroll, conditions.Count, ConditionRows);
                SetThumb(3, _rewardScroll, rewards.Count, RewardRows);
            }
            else
            {
                _conditionScroll = _rewardScroll = 0;
                SetText("mcMyQuest.taQuestMent.textField", Text(2825, "There are no active quests."));
                SetText("mcMyQuest.taConditionsValue.textField", string.Empty);
                SetText("mcMyQuest.taRewardsValue.textField", string.Empty);
                SetThumb(2, 0, 0, ConditionRows);
                SetThumb(3, 0, 0, RewardRows);
            }

            SetText("mcMyQuest.tfConditions.textField", Text(2809, "Requirements"));
            SetText("mcMyQuest.tfRewards.textField", Text(2810, "Reward"));
            SetThumb(0, _scroll, _rows.Count, QuestRows);
            SetThumb(1, 0, 0, 1);

            RefreshClassChange();
        }

        /// <summary>The class change quest in progress, as the quest NPCs tell it.</summary>
        private void RefreshClassChange()
        {
            var state = MuGame.Network?.GetCharacterState();
            var quest = state == null ? null : LegacyQuestHandler.ActiveQuest(state);
            if (quest == null)
            {
                SetText("mcJobChange.tfQuestTitle.textField", string.Empty);
                SetText("mcJobChange.taJobQuestMent.textField", Text(2825, "There are no active quests."));
                SetText("mcJobChange.taQuestState.textField", string.Empty);
                return;
            }

            var lines = new List<string> { quest.Description.Replace("\\n", "\n"), string.Empty };
            lines.AddRange(quest.Requirements.Select(r => $"{r.Label}: {r.CurrentValue} / {r.RequiredValue}"));
            lines.AddRange(quest.RequiredItems.Select(i => $"{i.Name}: {i.CurrentCount} / {i.RequiredCount}"));

            SetText("mcJobChange.tfQuestTitle.textField", quest.Title);
            SetText("mcJobChange.taJobQuestMent.textField", string.Join("\n", lines));
            SetText("mcJobChange.taQuestState.textField", quest.State == LegacyQuestState.Complete
                ? Text(932, "Quest: Completed")
                : Text(931, "Quest: In Progress"));
        }

        /// <summary>The handle of a bar: hidden when everything fits, as long as the part of the list in view.</summary>
        private void SetThumb(int bar, int position, int total, int page)
        {
            if (Resolve(_bars[bar].Path + ".thumb") is not { } thumb)
                return;

            thumb.Visible = total > page;
            if (!thumb.Visible)
                return;

            float track = _bars[bar].Height - 2f * ArrowHeight;
            float height = Math.Clamp(track * page / total, 12f, track);
            thumb.SetScale(1f, height / ThumbArtHeight);
            thumb.MoveTo(thumb.X, ArrowHeight + (track - height) * position / Math.Max(1, total - page));
        }

        protected override void OnBeforeDraw()
        {
            // The frames of a line keep its text at different places; the scripts of the file line them up.
            for (int i = 0; i < TabCount; i++)
            {
                if (_tabs[i].Node?.Find("textField") is { } text)
                    text.MoveTo(TabTextX, text.Y);
            }

            if (Resolve("mcMyQuest") is { } quests)
                quests.Visible = _tab == TabQuest;
            if (Resolve("mcJobChange") is { } job)
                job.Visible = _tab == TabClass;
        }
    }
}

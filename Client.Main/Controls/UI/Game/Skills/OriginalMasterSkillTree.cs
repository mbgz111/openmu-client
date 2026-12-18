#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Client.Data.BMD;
using Client.Data.GFX;
using Client.Main.Content;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MUnique.OpenMU.Network.Packets;

namespace Client.Main.Controls.UI.Game.Skills
{
    /// <summary>
    /// The game's own master skill tree (Original interface): <c>mcMasterSkillTree</c> of
    /// <c>Data/Interface/GFx/MasterSkillTree</c>. Which skill sits in which of the 108 slots, and the line that
    /// leads from a skill to the one that needs it, come from <c>Data/Local/masterskilltreedata.bmd</c>; the icons
    /// from the sheet <c>Interface/new_Master_Icon</c> (20 x 28, 25 a row, counted from skill 300).
    /// A skill the server does not have yet is shown faded and cannot be learned.
    /// </summary>
    internal sealed class OriginalMasterSkillTree : GfxWindowControl
    {
        private const string MovieName = "MasterSkillTree";
        private const string IconPath = "Interface/new_Master_Icon.jpg";
        private const string DimIconPath = "Interface/new_Master_non_Icon.jpg";
        private const int FirstIconSkill = 300, IconsPerRow = 25, IconRows = 18;
        private const int RequiredLevel = 10;

        // Stage pixels of the file: the well of a slot, and the three boxes of the bar at the top.
        private static readonly GfxRect IconBox = new(7f, 5f, 33f, 41.4f);
        private static readonly float[] HeaderX = { 457f, 593f, 728f };
        private const float HeaderY = 43f, HeaderWidth = 100f, HeaderHeight = 16f;
        private const float TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;

        private static readonly Color HeaderColor = new(171, 171, 171);
        private static readonly Color NameColor = new(255, 192, 0);
        private static readonly Color TextColor = new(214, 214, 214);
        private static readonly Color MissingColor = new(220, 70, 60);
        private static readonly Color FadedColor = new(150, 150, 150);

        private static bool? _available;
        private static List<MasterSkillTreeSlot>? _file;

        private readonly CharacterState _state;
        private readonly MasterSkillTreeSlot?[] _slots = new MasterSkillTreeSlot?[MasterSkillTreeFile.SlotCount];
        private readonly GfxWindowButton[] _buttons = new GfxWindowButton[MasterSkillTreeFile.SlotCount];
        private readonly GfxNode?[] _nodes = new GfxNode?[MasterSkillTreeFile.SlotCount];
        private readonly Action<GfxDrawContext, GfxNode, GfxMatrix, float>[] _painters =
            new Action<GfxDrawContext, GfxNode, GfxMatrix, float>[MasterSkillTreeFile.SlotCount];
        private readonly HashSet<ushort> _onServer = new();
        private readonly Dictionary<ushort, ServerMasterSkills.Entry> _serverEntries = new();
        private readonly List<(string Text, bool Met)> _requirements = new();
        private readonly int[] _treePoints = new int[3];
        private int _builtClass = -1;

        public OriginalMasterSkillTree(CharacterState state)
            : base(MovieName, "g_MasterSkillTree.mcMasterSkillTree", new Point(926, 712))
        {
            _state = state;
            Visible = false;
            DragPath = "btnDrag";

            AddButton("btnClose", null, () => Visible = false);
            Hide("btnExp");
            // The three boxes of the bar are stretched fields of the file; their text is written by the code.
            Hide("tfLevel");
            Hide("tfPoint");
            Hide("tfExp");

            for (int i = 0; i < _buttons.Length; i++)
            {
                int index = i;
                _buttons[i] = AddButton($"mcSkillSlots.mcSkillSlot{i + 1}.mcSkillSlot.btnBase", null, () => Click(index));
                _painters[i] = (context, _, world, alpha) => Paint(context, world, alpha, index);
            }
        }

        /// <summary>True when the Original interface is active and the game data has the window and its table.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original
            && (_available ??= GfxMovie.Exists(MovieName) && FindTable() != null);

        /// <summary>True for the classes that have a master skill tree.</summary>
        public static bool IsMasterClass(CharacterClassNumber characterClass) =>
            ServerMasterSkills.ToMasterClass((byte)characterClass) == (byte)characterClass && ClassBit(characterClass) >= 0;

        /// <summary>Opens or closes the window; it opens in the middle of the screen.</summary>
        public void Toggle()
        {
            Visible = !Visible;
            if (!Visible)
                return;

            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, (screen.X - DisplaySize.X) / 2);
            Y = Math.Max(0, (screen.Y - DisplaySize.Y) / 2);
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
        }

        private static string? FindTable()
        {
            try
            {
                string folder = Path.Combine(Constants.DataPath ?? string.Empty, "Local");
                if (!Directory.Exists(folder))
                    return null;
                return Directory.EnumerateFiles(folder)
                    .FirstOrDefault(p => string.Equals(Path.GetFileName(p), MasterSkillTreeFile.FileName, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static List<MasterSkillTreeSlot> Table()
        {
            if (_file != null)
                return _file;
            try
            {
                _file = FindTable() is { } path ? MasterSkillTreeFile.Read(path) : new List<MasterSkillTreeSlot>();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"[MasterSkillTree] {e.Message}");
                _file = new List<MasterSkillTreeSlot>();
            }

            return _file;
        }

        /// <summary>The bit of a class in the table: knight, wizard, elf, summoner, gladiator, lord, fighter.</summary>
        private static int ClassBit(CharacterClassNumber characterClass) => ((int)characterClass >> 2) switch
        {
            0 => 1,
            1 => 0,
            2 => 2,
            3 => 4,
            4 => 5,
            5 => 3,
            6 => 6,
            _ => -1,
        };

        /// <summary>Text of the game for the name of a tree ("Peace: %d"); the summoner shares the wizard's.</summary>
        private static int TreeTextKey(CharacterClassNumber characterClass, int tree)
        {
            int group = (int)characterClass >> 2;
            return group switch
            {
                >= 0 and <= 4 => 1751 + group * 4 + tree,
                6 => 3330 + tree,
                _ => 1751 + tree,
            };
        }

        private void Build()
        {
            int characterClass = (int)_state.Class;
            if (characterClass == _builtClass)
                return;
            _builtClass = characterClass;

            Array.Clear(_slots);
            int bit = ClassBit(_state.Class);
            if (bit >= 0)
            {
                foreach (MasterSkillTreeSlot slot in Table())
                {
                    if ((slot.ClassFlags & (1 << bit)) != 0)
                        _slots[slot.Slot - 1] = slot;
                }
            }

            _onServer.Clear();
            _serverEntries.Clear();
            byte masterClass = ServerMasterSkills.ToMasterClass((byte)characterClass);
            foreach (ServerMasterSkills.Entry entry in ServerMasterSkills.All)
            {
                if (Array.IndexOf(entry.Classes, masterClass) < 0)
                    continue;
                _onServer.Add(entry.Number);
                _serverEntries[entry.Number] = entry;
            }
        }

        private int Level(ushort skill) => _state.GetSkillLevel(skill);

        /// <summary>
        /// What the skill of a slot needs: the skills the table names, at level 10, and the one the server asks
        /// for (a strengthener needs the skill it strengthens).
        /// </summary>
        private List<(string Text, bool Met)> Requirements(in MasterSkillTreeSlot slot)
        {
            _requirements.Clear();
            AddMaster(slot.Required1);
            AddMaster(slot.Required2);
            if (_serverEntries.TryGetValue(slot.Skill, out ServerMasterSkills.Entry entry))
            {
                ushort required = entry.Required;
                if (required != 0 && required != slot.Required1 && required != slot.Required2)
                {
                    if (_onServer.Contains(required))
                        AddMaster(required);
                    else
                        _requirements.Add((SkillName(required), _state.KnowsSkill(required)));
                }

                // The server opens a rank of a tree once a skill of the rank before has reached level 10.
                if (entry.Rank > 1)
                {
                    bool open = false;
                    foreach (ServerMasterSkills.Entry other in _serverEntries.Values)
                        open |= other.Root == entry.Root && other.Rank == entry.Rank - 1 && Level(other.Number) >= RequiredLevel;
                    _requirements.Add(($"Rank {entry.Rank - 1} skill Lv. {RequiredLevel}", open));
                }
            }

            return _requirements;

            void AddMaster(ushort skill)
            {
                if (skill != 0)
                    _requirements.Add(($"{SkillName(skill)} Lv. {RequiredLevel}", Level(skill) >= RequiredLevel));
            }
        }

        private static string SkillName(ushort skill)
        {
            string name = SkillDatabase.GetSkillName(skill);
            if (!string.IsNullOrWhiteSpace(name) && !name.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase))
                return name;
            foreach (ServerMasterSkills.Entry entry in ServerMasterSkills.All)
            {
                if (entry.Number == skill)
                    return entry.Name;
            }

            return "Skill " + skill;
        }

        private static string Format(int key, string fallback, object value)
        {
            string text = GlobalText.Get(key);
            if (string.IsNullOrEmpty(text))
                text = fallback;
            int at = text.IndexOf("%d", StringComparison.Ordinal);
            return at < 0 ? text : text[..at] + value + text[(at + 2)..];
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                Build();
                Array.Clear(_treePoints);
                for (int i = 0; i < _slots.Length; i++)
                {
                    _buttons[i].Enabled = _slots[i] != null;
                    if (_slots[i] is { } slot && slot.Tree < _treePoints.Length)
                        _treePoints[slot.Tree] += Level(slot.Skill);
                }
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            _ = TextureLoader.Instance.Prepare(IconPath);
            _ = TextureLoader.Instance.Prepare(DimIconPath);
        }

        protected override void OnBeforeDraw()
        {
            if (Window == null)
                return;

            SetText("tfClass.textField", CharacterClassDatabase.GetClassName(_state.Class));
            for (int tree = 0; tree < 3; tree++)
                SetText($"tfAttribute{tree + 1}.textField", Format(TreeTextKey(_state.Class, tree), "Tree: %d", _treePoints[tree]));

            for (int i = 0; i < _slots.Length; i++)
            {
                GfxNode? node = _nodes[i] ??= Window.Find($"mcSkillSlots.mcSkillSlot{i + 1}");
                if (node == null)
                    continue;

                node.Visible = _slots[i] != null;
                if (_slots[i] is not { } slot)
                    continue;

                node.GotoFrame(slot.Arrow);
                if (node.Find("mcSkillSlot") is not { } well)
                    continue;

                bool onServer = _onServer.Contains(slot.Skill);
                well.Alpha = onServer ? 1f : 0.4f;
                well.Painter = _painters[i];
                if (well.Find("tfSkillRank") is { } rank)
                {
                    // The file squeezes the number field; the game's script sets it straight.
                    rank.SetScale(1f, 1f);
                    if (rank.Find("textField") is { } field)
                    {
                        int level = Level(slot.Skill);
                        field.Text = onServer ? level.ToString() : null;
                        field.TextColor = level > 0 ? NameColor : null;
                    }
                }
            }
        }

        private void Paint(GfxDrawContext context, in GfxMatrix world, float alpha, int index)
        {
            if (_slots[index] is not { } slot)
                return;

            int icon = slot.Skill - FirstIconSkill;
            if (icon < 0 || icon >= IconsPerRow * IconRows)
                return;

            Texture2D? texture = TextureLoader.Instance.GetTexture2D(Level(slot.Skill) > 0 ? IconPath : DimIconPath)
                ?? TextureLoader.Instance.GetTexture2D(IconPath);
            if (texture == null)
                return;

            var cell = new Rectangle(icon % IconsPerRow * SkillIconAtlas.IconWidth, icon / IconsPerRow * SkillIconAtlas.IconHeight,
                SkillIconAtlas.IconWidth, SkillIconAtlas.IconHeight);
            // The sheet is 512 wide in the game data; a remastered one keeps the same grid.
            var source = new Rectangle(cell.X * texture.Width / 512, cell.Y * texture.Height / 512,
                cell.Width * texture.Width / 512, cell.Height * texture.Height / 512);
            context.DrawTexture(texture, world, IconBox, source, Color.White * alpha, straightAlpha: false);
        }

        private void Click(int index)
        {
            if (_slots[index] is not { } slot)
                return;

            if (!_onServer.Contains(slot.Skill))
            {
                Say("This skill is not on the server yet.");
                return;
            }

            if (Level(slot.Skill) >= slot.MaxLevel)
            {
                Say(Text(3326, "You can't raise any more levels."));
                return;
            }

            if (Requirements(slot).Any(r => !r.Met))
            {
                Say(Text(3327, "You must meet all skill requirements."));
                return;
            }

            if (_state.MasterLevelUpPoints == 0)
            {
                Say(Format(3325, "You lack %d points.", 1));
                return;
            }

            ushort skill = slot.Skill;
            RequestDialog.Show(Text(1771, "Would you like to strengthen the skill?"), () =>
            {
                if (MuGame.Network?.GetCharacterService() is { } service)
                    _ = service.SendAddMasterSkillPointRequestAsync(skill);
            });
        }

        private static string Text(int key, string fallback)
        {
            string text = GlobalText.Get(key);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        private static void Say(string message)
        {
            if (MuGame.Instance?.ActiveScene is Scenes.GameScene scene)
                scene.ChatLog?.AddMessage("System", message, MessageType.System);
        }

        public override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);
            if (!Visible || !Ready || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            double next = _state.MasterExperienceForNextLevel;
            double percent = next > 0 ? Math.Clamp(_state.MasterExperience / next * 100.0, 0.0, 100.0) : 0.0;
            DrawHeader(spriteBatch, 0, Format(1746, "Master level: %d", _state.MasterLevel));
            DrawHeader(spriteBatch, 1, Format(1747, "Level point: %d", _state.MasterLevelUpPoints));
            DrawHeader(spriteBatch, 2, $"EXP: {percent:0.00}%");
        }

        private void DrawHeader(SpriteBatch spriteBatch, int box, string text)
        {
            GfxMatrix stage = StageTransform;
            var (left, top) = stage.Apply(HeaderX[box], HeaderY);
            float width = HeaderWidth * stage.A, height = HeaderHeight * stage.D;
            float size = TextSize;
            Vector2 measured = PlayerShopUi.Measure(text, size);
            if (measured.X > width && measured.X > 0f)
            {
                size *= width / measured.X;
                measured = PlayerShopUi.Measure(text, size);
            }

            PlayerShopUi.DrawText(spriteBatch, text, new Vector2(left, top + (height - measured.Y) / 2f), HeaderColor, size, Alpha, shadow: false);
        }

        public override void DrawAfter(GameTime gameTime)
        {
            base.DrawAfter(gameTime);
            if (!Visible || !Ready || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            int hovered = Array.FindIndex(_buttons, b => b.Hovered);
            if (hovered < 0 || _slots[hovered] is not { } slot)
                return;

            bool onServer = _onServer.Contains(slot.Skill);
            int level = Level(slot.Skill);
            var lines = new List<(string Text, Color Color)>(5) { (SkillName(slot.Skill), NameColor) };
            if (onServer)
            {
                lines.Add(($"{Format(1774, "Level: %d", level)} / {slot.MaxLevel}", TextColor));
                foreach (var (text, met) in Requirements(slot))
                    lines.Add((text, met ? TextColor : MissingColor));
            }
            else
            {
                lines.Add(("Not on the server yet", FadedColor));
            }

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            GfxTooltip.Draw(spriteBatch, lines, _buttons[hovered].Bounds);
        }
    }
}

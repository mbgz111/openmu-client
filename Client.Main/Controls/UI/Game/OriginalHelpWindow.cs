#nullable enable
using System;
using System.Collections.Generic;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own help window (Original interface, F1): <c>mcHelpWindow</c> of
    /// <c>Data/Interface/GFx/HelpWindow</c>, a page of keys and a page of chat instructions. The lines name the
    /// keys this client really reads, in the words of the game's own help where it has them.
    /// </summary>
    internal sealed class OriginalHelpWindow : GfxWindowControl
    {
        private const string MovieName = "HelpWindow";
        private const float BarHeight = 365f, ArrowHeight = 14f, TrackArtHeight = 40f;

        private static bool? _available;
        private static OriginalHelpWindow? _instance;

        private readonly GfxWindowButton _keysTab, _chatTab;
        private bool _chat;

        private OriginalHelpWindow()
            : base(MovieName, "g_mcHelpWindow.mcHelpWindow", new Point(327, 639))
        {
            Visible = false;
            DragPath = "btnDrag";
            AddButton("btnClose", null, () => Visible = false);
            _keysTab = AddButton("btnHotKey", "Keys", () => _chat = false);
            _chatTab = AddButton("btnChatHotKey", "Chat", () => _chat = true);
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override bool NonDisposable => true;

        /// <summary>Opens or closes the help of the scene; nothing happens with the other interfaces.</summary>
        public static void Toggle(BaseScene scene)
        {
            if (!Usable)
                return;

            _instance ??= new OriginalHelpWindow();
            if (!ReferenceEquals(_instance.Parent, scene))
                scene.Controls.Add(_instance);
            if (_instance.Visible)
            {
                _instance.Visible = false;
                return;
            }

            Point screen = UiScaler.VirtualSize;
            _instance.X = Math.Max(0, (screen.X - _instance.DisplaySize.X) / 2);
            _instance.Y = Math.Max(0, (screen.Y - _instance.DisplaySize.Y) / 2);
            _instance.Visible = true;
            _instance.BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
        }

        private static string Text(int key, string fallback)
        {
            string text = GlobalText.Get(key);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        private static IEnumerable<string> KeyLines()
        {
            yield return Text(121, "F1 : Help On/Off");
            yield return "Esc : " + Text(3450, "System Menu");
            yield return Text(126, "C : Character Info");
            yield return Text(127, "I,V : Inventory").TrimEnd();
            yield return "A : Master Skill Tree";
            yield return Text(129, "G : Guild Window");
            yield return "F : Friends";
            yield return "T : Quests";
            yield return "N : Gens";
            yield return "M : " + Text(3445, "Move");
            yield return "Tab : Map";
            yield return "O : Options";
            yield return "Home : MU Helper";
            yield return "Q,W,E,R : Use the item of the slot";
            yield return Text(135, "Num: Use skill hot keys");
            yield return "Space : Pick up the nearest item";
            yield return Text(137, "Alt+items: Select items in primary order");
            yield return "Alt+Right click : Commands on a player";
        }

        private static IEnumerable<string> ChatLines()
        {
            yield return Text(125, "Enter: Chatting Mode");
            yield return "F2 : Kinds of messages shown";
            yield return "F3 : Whisper field on/off";
            yield return Text(124, "F4 : Adjust Chat Window size");
            yield return "F5 : Chat window frame on/off";
            yield return "F6 : Chat window opacity";
            yield return "PgUp,PgDn : Scroll the messages";
            yield return "~text : Chat to party members";
            yield return "@text : Chat to guild members";
            yield return "$text : Chat to Gens members";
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

                _keysTab.Selected = !_chat;
                _chatTab.Selected = _chat;

                // "Key Function" (120) heads the two columns of the page; the lines carry both.
                string[] heads = Text(120, "Key Function").Split(' ', 2);
                string page = _chat ? "mcChatHotKey" : "mcHotKey";
                SetText("tfTitle.textField", _chat ? Text(140, "Chatting Instructions") : "Help");
                SetText(page + (_chat ? ".tfChatFunction" : ".tfFunction") + ".textField", heads[0]);
                SetText(page + (_chat ? ".tfChatFunctionMent" : ".tfFunctionMent") + ".textField", heads.Length > 1 ? heads[1] : string.Empty);
                SetText(page + (_chat ? ".scrollingChatKey" : ".scrollingHotKey") + ".textField",
                    string.Join("\n", _chat ? ChatLines() : KeyLines()));
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            if (Window == null)
                return;

            // The heads and the lists of the file are stretched; its scripts show them at their real size.
            foreach (string path in new[] { "mcHotKey.scrollingHotKey", "mcChatHotKey.scrollingChatKey" })
            {
                if (Resolve(path) is not { } node)
                    continue;
                node.SetScale(1f, 1f);
                if (node.Find("textField") is { } lines)
                {
                    lines.SetScale(1f, 1f);
                    lines.TextWrap = true;
                }
            }

            // The bars of the file are stretched to the height of the lists; its scripts straighten them.
            // Every line fits the page, so the handle has nothing to move.
            foreach (string path in new[] { "mcHotKey.sbHotKey", "mcChatHotKey.sbChatHotKey" })
            {
                if (Resolve(path) is not { } bar)
                    continue;
                bar.SetScale(1f, 1f);
                bar.Find("downArrow")?.MoveTo(0f, BarHeight - ArrowHeight);
                if (bar.Find("track") is { } track)
                    track.SetScale(1f, (BarHeight - 2f * ArrowHeight + 6f) / TrackArtHeight);
                if (bar.Find("thumb") is { } thumb)
                    thumb.Visible = false;
            }
        }

        protected override void OnBeforeDraw()
        {
            if (Resolve("mcHotKey") is { } keys)
                keys.Visible = !_chat;
            if (Resolve("mcChatHotKey") is { } chat)
                chat.Visible = _chat;
        }
    }
}

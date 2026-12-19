#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.PauseMenu.Settings;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Graphics;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own option window (Original interface, O): <c>mcOption</c> of <c>Data/Interface/GFx/Option</c>.
    /// Whisper beep is kept with the key configuration on the server, like the game does; music, volume and the
    /// effect limit drive the settings of this client. Boxes for things this client does not have stay grey.
    /// </summary>
    internal sealed class OriginalOptionsWindow : GfxWindowControl
    {
        private const string MovieName = "Option";
        private const int VolumeSteps = 9, EffectSteps = 5, FramesPerLevel = 5;

        private static readonly GraphicsQualityPreset[] EffectPresets =
        {
            GraphicsQualityPreset.High, GraphicsQualityPreset.High, GraphicsQualityPreset.Medium,
            GraphicsQualityPreset.Low, GraphicsQualityPreset.Low,
        };

        private static bool? _available;
        private static OriginalOptionsWindow? _instance;

        private readonly GfxWindowButton _whisper, _music, _mute, _characterInfo, _monsterInfo;
        private readonly GfxWindowButton[] _effects = new GfxWindowButton[EffectSteps];

        private OriginalOptionsWindow()
            : base(MovieName, "g_mcOption.mcOption", new Point(312, 418))
        {
            Visible = false;
            SetText("tfTitle.textField", Text(385, "Option"));
            SetText("tfVolumelabel.textField", Text(389, "Volume"));
            SetText("tfEffectLimitlabel.textField", Text(1840, "Effect limitation").TrimStart('+'));

            // Not in this client yet: shown, but grey.
            AddButton("cbAutoAttack", Text(386, "Automatic Attack"), null).Enabled = false;
            AddButton("cbSlideHelp", Text(919, "Slide Help"), null).Enabled = false;
            _characterInfo = AddButton("cbCharacterInfo", "Character Info", () => ToggleInfo(character: true));
            _monsterInfo = AddButton("cbMonsterInfo", "Monster Info", () => ToggleInfo(character: false));

            // The game's line (387, "Beep sound for whispering") is too long for the box of this file.
            _whisper = AddButton("cbWhisper", "Whisper Sound", ToggleWhisper);
            _music = AddButton("cbMusicPlay", "Music", ToggleMusic);
            _mute = AddButton("btnMute", "Mute", ToggleMute);

            for (int i = 0; i < VolumeSteps; i++)
            {
                int level = i + 1;
                AddButton("mcRatio.button" + level, null, () => SetVolume(level));
            }

            for (int i = 0; i < EffectSteps; i++)
            {
                int level = i + 1;
                _effects[i] = AddButton("btnEffect" + level, level.ToString(), () => SetEffectLimit(level));
            }

            AddButton("btnClose", Text(388, "Close"), () => Visible = false);
            // Not in the game: the page with the display and graphics settings of this client.
            AddButton("btnGraphics", "Graphics", OpenGraphics);
        }

        private void OpenGraphics()
        {
            Visible = false;
            OriginalGraphicsWindow.Toggle(Scene as BaseScene);
        }

        /// <summary>True when the Original interface is active and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>Whether a whisper beeps: the game's own option, kept on the server with the keys.</summary>
        public static bool WhisperSound
        {
            get
            {
                if (UiThemeManager.CurrentId != UiThemeId.Original)
                    return true;   // the other interfaces have no box for it
                var config = MuGame.Network?.GetCharacterState()?.ServerKeyConfiguration;
                return config != null && (config.GameOptions & KeyConfiguration.WhisperSoundOn) != 0;
            }
        }

        public override bool NonDisposable => true;

        /// <summary>Opens or closes the options of the scene; nothing happens with the other interfaces.</summary>
        public static void Toggle(BaseScene scene)
        {
            if (!Usable)
                return;

            _instance ??= new OriginalOptionsWindow();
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

        private static int VolumeLevel =>
            Math.Clamp((int)MathF.Round(Constants.SOUND_EFFECTS_VOLUME * VolumeSteps / 100f), 0, VolumeSteps);

        /// <summary>1 = nothing held back … 5 = least effects; 0 while the client picks the quality itself.</summary>
        private static int EffectLimit => GraphicsQualityManager.UserPreset switch
        {
            GraphicsQualityPreset.High => 1,
            GraphicsQualityPreset.Medium => 3,
            GraphicsQualityPreset.Low => 5,
            _ => 0,
        };

        private static void ToggleWhisper()
        {
            var state = MuGame.Network?.GetCharacterState();
            if (state == null)
                return;

            // A copy with the one flag turned: the hotkeys stored with it stay as they are.
            var current = state.ServerKeyConfiguration ?? new KeyConfiguration();
            var config = KeyConfiguration.Parse(current.ToBytes()) ?? new KeyConfiguration();
            config.GameOptions ^= KeyConfiguration.WhisperSoundOn;
            state.SetServerKeyConfiguration(config);
            _ = MuGame.Network?.GetCharacterService()?.SendSaveKeyConfigurationAsync(config.ToBytes());
        }

        private static void ToggleInfo(bool character)
        {
            if (character)
                Constants.SHOW_CHARACTER_INFO = !Constants.SHOW_CHARACTER_INFO;
            else
                Constants.SHOW_MONSTER_INFO = !Constants.SHOW_MONSTER_INFO;
            SettingsPersistence.Save();
        }

        private static void ToggleMusic()
        {
            Constants.BACKGROUND_MUSIC = !Constants.BACKGROUND_MUSIC;
            SettingsActions.ApplyBackgroundMusicSetting(Constants.BACKGROUND_MUSIC);
            SettingsPersistence.Save();
        }

        private static void ToggleMute()
        {
            Constants.SOUND_EFFECTS = !Constants.SOUND_EFFECTS;
            SoundController.Instance.ApplySoundEffectsVolume();
            SettingsPersistence.Save();
        }

        private static void SetVolume(int level)
        {
            float volume = MathF.Round(level * 100f / VolumeSteps);
            Constants.SOUND_EFFECTS_VOLUME = volume;
            Constants.BACKGROUND_MUSIC_VOLUME = volume;
            SoundController.Instance.ApplySoundEffectsVolume();
            if (Constants.BACKGROUND_MUSIC)
                SoundController.Instance.ApplyBackgroundMusicVolume();
            SettingsPersistence.Save();
        }

        private static void SetEffectLimit(int level)
        {
            GraphicsQualityPreset preset = EffectPresets[level - 1];
            SettingsActions.ApplyQualityPreset(preset);
        }

        protected override void OnLoaded()
        {
            // The label is cut for a shorter word; a wider owner keeps the size of the letters.
            Resolve("tfEffectLimitlabel")?.SetScale(2.3f, 1f);

            // A second button of the file beside Close.
            if (Window != null && Movie != null)
            {
                Resolve("btnClose")?.MoveTo(164f, 368f);
                Movie.Attach(Window, "MuButton_S01", "btnGraphics", 78f, 368f);
            }
        }

        protected override void OnBeforeDraw()
        {
            _whisper.Selected = WhisperSound;
            _characterInfo.Selected = Constants.SHOW_CHARACTER_INFO;
            _monsterInfo.Selected = Constants.SHOW_MONSTER_INFO;
            _music.Selected = Constants.BACKGROUND_MUSIC;
            _mute.Selected = !Constants.SOUND_EFFECTS;

            int volume = Constants.SOUND_EFFECTS ? VolumeLevel : 0;
            // The bar holds each level for five frames; after the last level it is empty again.
            Resolve("mcRatio.statusIndicator")?.GotoFrame(volume * FramesPerLevel + 1);
            if (Resolve("tfVolume.textField") is { } volumeText)
                volumeText.Text = volume.ToString();

            int limit = EffectLimit;
            for (int i = 0; i < EffectSteps; i++)
                _effects[i].Selected = i + 1 == limit;
            if (Resolve("tfEffectLimit.textField") is { } limitText)
                limitText.Text = limit > 0 ? limit.ToString() : "Auto";
        }
    }
}

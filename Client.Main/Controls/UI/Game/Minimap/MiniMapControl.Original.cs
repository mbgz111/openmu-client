#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Content;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Objects;
using Client.Main.Objects.Player;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own map (Tab): the drawing of the world from <c>Data/Interface/GFx/NaviMap</c>, turned 45 degrees
    /// like the camera and laid over the screen around the hero, with the markers and the key panel of
    /// <c>hudMap</c>. "[" and "]" change its transparency, "-" and "+" its size.
    /// </summary>
    public sealed partial class MiniMapControl
    {
        private const string OriginalMovieName = "hudMap";

        // The drawings are 512 pixels for the 256 tiles of a world.
        private const float NaviMapPixels = 512f;
        private const float Diagonal = 0.70710678f;

        private static readonly float[] OriginalSizes = { 0.6f, 0.8f, 1f, 1.25f, 1.5f, 2f };
        private static readonly float[] OriginalOpacities = { 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f };

        /// <summary>Frames of the NPC marker of the file: shield, speech bubble, hammer, potion and lock.</summary>
        private enum NpcIcon { Guard = 0, Talk = 1, Smith = 2, Shop = 3, Vault = 4 }

        private static bool? _originalAvailable;
        private static readonly Dictionary<Type, ushort> NpcTypeIds = new();

        private Task<GfxMovie?>? _originalLoad;
        private GfxMovie? _originalMovie;
        private GfxNode? _originalKeys;
        private GfxNode? _originalMonster, _originalUser, _originalParty;
        private readonly GfxNode?[] _originalNpc = new GfxNode?[5];
        private Texture2D? _originalHeroTexture;
        private Rectangle _originalHeroSource;
        private Vector2 _originalHeroSize;

        private Texture2D? _originalMap;
        private short _originalMapWorld = -1;
        private int _originalMapLoad;
        private int _originalSize = 2;
        private int _originalOpacity = 5;

        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        /// <summary>True when the map of this world is drawn the original way; worlds without a drawing keep the terrain map.</summary>
        private bool OriginalActive => IsOriginal && _originalMap is { IsDisposed: false };

        private static string? FindNaviMap(short worldIndex)
        {
            string folder = Path.Combine(Constants.DataPath, "Interface", "GFx", "NaviMap");
            if (!Directory.Exists(folder))
                return null;
            string wanted = "Navimap" + worldIndex.ToString("00");
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                if (string.Equals(Path.GetFileNameWithoutExtension(file), wanted, StringComparison.OrdinalIgnoreCase))
                    return "Interface/GFx/NaviMap/" + Path.GetFileName(file);
            }

            return null;
        }

        private void LoadOriginalMap(short worldIndex)
        {
            if (!IsOriginal || worldIndex == _originalMapWorld)
                return;
            _originalMapWorld = worldIndex;
            _originalMap = null;
            int load = ++_originalMapLoad;

            string? path = FindNaviMap(worldIndex);
            if (path == null)
                return;
            _ = LoadAsync();

            async Task LoadAsync()
            {
                try
                {
                    Texture2D texture = await TextureLoader.Instance.PrepareAndGetTexture(path);
                    if (load == _originalMapLoad)
                        _originalMap = texture;
                }
                catch (Exception e) when (e is IOException or ApplicationException or InvalidDataException)
                {
                    Console.WriteLine($"[MiniMap] {path}: {e.Message}");
                }
            }
        }

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || !IsOriginal)
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            GfxMovie movie = _originalMovie = _originalLoad.Result;

            // The map itself is drawn turned, which the stage cannot do: only the key panel stays on it.
            _originalKeys = movie.Root.FindDeep("_hotKeyInfo");
            GfxNode? hero = movie.Root.FindDeep("_hero");
            if (_originalKeys?.Parent is { } hud)
            {
                foreach (GfxNode child in hud.Children)
                    child.Visible = ReferenceEquals(child, _originalKeys);
            }

            _originalKeys?.MoveTo(0f, 0f);

            if (hero != null && FirstBitmap(hero) is { } fill
                && movie.TryGetBitmap(fill.BitmapId, out Texture2D? texture, out RectangleF source, out Vector2 size))
            {
                _originalHeroTexture = texture;
                _originalHeroSource = source.ToRectangle();
                _originalHeroSize = size;
            }

            _originalMonster = movie.CreateExported("MapIcon_Monster");
            _originalUser = movie.CreateExported("MapIcon_User");
            _originalParty = movie.CreateExported("MapIcon_Party");
            for (int frame = 0; frame < _originalNpc.Length; frame++)
            {
                _originalNpc[frame] = movie.CreateExported("MapIcon_npc");
                _originalNpc[frame]?.GotoFrame(frame);
            }
        }

        private static GfxFill? FirstBitmap(GfxNode node)
        {
            if (node.Character is GfxShape shape)
            {
                foreach (GfxFill fill in shape.Fills)
                {
                    if (fill.Kind == GfxFillKind.Bitmap)
                        return fill;
                }
            }

            foreach (GfxNode child in node.Children)
            {
                if (FirstBitmap(child) is { } found)
                    return found;
            }

            return null;
        }

        private void UpdateOriginal()
        {
            EnsureOriginalMovie();
            if (_gameScene.World is { } world)
                LoadOriginalMap(world.WorldIndex);

            if (_gameScene.IsTextInputActive || Scene?.FocusControl is TextFieldControl { Visible: true })
                return;

            if (Pressed(Keys.OemOpenBrackets))
                _originalOpacity = Math.Max(0, _originalOpacity - 1);
            if (Pressed(Keys.OemCloseBrackets))
                _originalOpacity = Math.Min(OriginalOpacities.Length - 1, _originalOpacity + 1);
            if (Pressed(Keys.OemMinus) || Pressed(Keys.Subtract))
                _originalSize = Math.Max(0, _originalSize - 1);
            if (Pressed(Keys.OemPlus) || Pressed(Keys.Add))
                _originalSize = Math.Min(OriginalSizes.Length - 1, _originalSize + 1);

            static bool Pressed(Keys key) =>
                MuGame.Instance.Keyboard.IsKeyDown(key) && MuGame.Instance.PrevKeyboard.IsKeyUp(key);
        }

        private void DrawOriginal(SpriteBatch spriteBatch)
        {
            GfxMovie? movie = _originalMovie;
            Texture2D? map = _originalMap;
            if (movie == null || map == null || !TryGetPlayer(out PlayerObject player))
                return;

            Point screen = UiScaler.VirtualSize;
            Vector2 center = new(screen.X * 0.5f, screen.Y * 0.5f - 30f);
            Vector2 hero = GetPlayerTilePosition(player);
            float unit = GfxMovie.InterfaceScale * OriginalSizes[_originalSize];
            float opacity = OriginalOpacities[_originalOpacity] * Alpha;

            using var context = new GfxDrawContext(movie, spriteBatch);

            // The drawing has the tile row 255 at its top; the hero's tile sits under the centre.
            float pixelsPerTile = map.Width / 256f;
            Vector2 origin = new(hero.X * pixelsPerTile, (256f - hero.Y) * pixelsPerTile);
            context.DrawRotated(map, center, null, new Color(Color.White, opacity), MathHelper.PiOver4, origin,
                unit * NaviMapPixels / map.Width, straightAlpha: true);

            float tile = unit * (NaviMapPixels / 256f) * Diagonal;
            float icon = GfxMovie.InterfaceScale;
            Rectangle visible = new(0, 0, screen.X, screen.Y);
            float markerAlpha = MathHelper.Clamp(opacity + 0.3f, 0f, 1f);

            if (_gameScene.World is { } world)
            {
                var party = MuGame.Network?.GetPartyManager();

                // Monsters first, then players and NPCs with their names on top.
                for (int pass = 0; pass < 3; pass++)
                {
                    foreach (WalkerObject walker in world.Walkers)
                    {
                        if (ReferenceEquals(walker, player) || walker.IsMainWalker || !walker.Visible)
                            continue;

                        GfxNode? node;
                        string? name = null;
                        switch (walker)
                        {
                            case NPCObject npc when pass == 2:
                                node = _originalNpc[(int)IconOf(npc)];
                                name = npc.DisplayName;
                                break;
                            case MonsterObject when pass == 0 && walker is not NPCObject:
                                node = _originalMonster;
                                break;
                            case PlayerObject other when pass == 1:
                                bool member = party?.IsMember(other.NetworkId) == true;
                                node = member ? _originalParty : _originalUser;
                                name = member ? other.DisplayName : null;
                                break;
                            default:
                                continue;
                        }

                        if (node == null)
                            continue;
                        Vector2 at = center + ToScreen(walker.Location + new Vector2(0.5f, 0.5f) - hero, tile);
                        if (!visible.Contains(at))
                            continue;
                        if (node.Find("_iconName.textField") is { } label)
                            label.Text = name;
                        context.DrawNode(node, new GfxMatrix(icon, 0f, 0f, icon, at.X, at.Y), markerAlpha, null);
                    }
                }
            }

            // The arrow of the hero points where the character looks: 0 degrees is one tile up the Y axis.
            if (_originalHeroTexture != null)
            {
                float facing = MathHelper.ToRadians(225f) - player.Angle.Z;
                Vector2 middle = new(_originalHeroSource.Width * 0.5f, _originalHeroSource.Height * 0.5f);
                context.DrawRotated(_originalHeroTexture, center, _originalHeroSource, Color.White, facing, middle,
                    icon * _originalHeroSize.X / Math.Max(1, _originalHeroSource.Width), straightAlpha: true);
            }

            DrawOriginalKeys(movie, context, screen);
        }

        /// <summary>Offset on screen of a point <paramref name="tiles"/> away from the hero: +X runs down right, +Y up right.</summary>
        private static Vector2 ToScreen(Vector2 tiles, float tile) =>
            new((tiles.X + tiles.Y) * tile, (tiles.X - tiles.Y) * tile);

        private void DrawOriginalKeys(GfxMovie movie, GfxDrawContext context, Point screen)
        {
            if (_originalKeys == null)
                return;

            SetKey("txAlphaControl", "Opacity");
            SetKey("txAlphaDownKey.textField", "[");
            SetKey("txAlphaUpKey.textField", "]");
            SetKey("txAlphaDownText", "Down");
            SetKey("txAlphaUpText", "Up");
            SetKey("txSizeControl", "Size");
            SetKey("txSizeDownKey.textField", "-");
            SetKey("txSizeUpKey.textField", "+");
            SetKey("txSizeDownText", "Down");
            SetKey("txSizeUpText", "Up");

            // The panel keeps the place it has on the stage of the file: the bottom right corner.
            float scale = GfxMovie.InterfaceScale;
            float x = screen.X - (170f + 32f) * scale, y = screen.Y - (116f + 22f) * scale;
            context.DrawNode(movie.Root, new GfxMatrix(scale, 0f, 0f, scale, x, y), Alpha, null);

            void SetKey(string path, string text)
            {
                if (_originalKeys.Find(path) is { } node)
                    node.Text = text;
            }
        }

        private static NpcIcon IconOf(NPCObject npc)
        {
            Type type = npc.GetType();
            if (!NpcTypeIds.TryGetValue(type, out ushort id))
                NpcTypeIds[type] = id = type.GetCustomAttribute<global::NpcInfoAttribute>()?.TypeId ?? 0;
            if (id != 0 && NpcDatabase.CanNpcRepair(id))
                return NpcIcon.Smith;

            string name = npc.DisplayName ?? string.Empty;
            if (Has("Vault") || Has("Safety") || Has("Keeper"))
                return NpcIcon.Vault;
            if (Has("Guard") || Has("Soldier") || Has("Archer") || Has("Spearman"))
                return NpcIcon.Guard;
            if (Has("Merchant") || Has("Potion") || Has("Barmaid") || Has("Wizard") || Has("Mage") || Has("Peddler")
                || Has("Wandering") || Has("Weapon") || Has("Trader") || Has("Craftsman"))
                return NpcIcon.Shop;
            return NpcIcon.Talk;

            bool Has(string word) => name.Contains(word, StringComparison.OrdinalIgnoreCase);
        }
    }
}

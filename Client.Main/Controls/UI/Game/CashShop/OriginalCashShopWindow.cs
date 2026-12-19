#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Client.Main.Content;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Core.Client.CashShop;
using Client.Main.Core.Utilities;
using Client.Main.Helpers;
using Client.Main.Models;
using Client.Main.Networking.Services;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.CashShop
{
    /// <summary>
    /// The game's own item shop (Original interface, key X): the stone sheet of
    /// <c>Data/Interface/GFx/IngameShop</c> (<c>mcIgsMain</c>: nine product boxes, the points of the account,
    /// the storage list) with the buttons, tabs and purchase sheet of the game in
    /// <c>Data/Interface/InGameShop</c>, which are drawn 1.6 times their size to fit the sheet. Gifts are
    /// written in the gift box of the same file (<see cref="OriginalCashShopGiftBox"/>).
    /// </summary>
    internal sealed class OriginalCashShopWindow : UIControl
    {
        internal const string MovieName = "IngameShop";
        private const string ArtFolder = "Interface/InGameShop/";

        // The art of the shop was made for a 640 wide screen; the sheet of the file is 1024 wide.
        private const float K = 1.6f;
        private const float TextSize = 12f * GfxMovie.InterfaceScale * 0.86f;
        private static readonly Point StageSize = new(1024, 686);

        // Stage pixels of the sheet.
        private const float CategoryX = 22f, CategoryY = 58f, CategoryPitch = 45f;
        private const int CategoryRows = 13;
        private const float BoxX = 160f, BoxY = 53f, BoxPitchX = 195f, BoxPitchY = 193f, BoxWidth = 180f, BoxHeight = 144f;
        private const int BoxesPerPage = 9;
        private const float PagerY = 634f, PagerCentre = 447f;
        private const float PointsLabelX = 802f, PointsValueRight = 1002f, PointsY = 64f, PointsPitch = 23f;
        private const float TabX = 778f, TabY = 196f, TabPitch = 78f;
        private const float ListX = 786f, ListSplit = 946f, ListRight = 1004f, ListHeaderY = 231f, ListY = 256f, ListPitch = 22f;
        private const int ListRows = 11;
        private const float StoragePagerY = 546f;
        private const float ButtonsY = 610f;
        private static readonly Rectangle SearchBox = new(784, 515, 129, 16);

        // The purchase sheet (ingame_pack_back01, 198 x 291), in its own pixels.
        private const float SheetX = 222f, SheetY = 110f;

        private static readonly Color Gold = new(255, 192, 0);
        private static readonly Color Words = new(198, 198, 198);
        private static readonly Color Dim = new(140, 140, 140);
        private static readonly Color Value = new(255, 225, 160);

        private static bool? _available;

        private readonly CashShopManager _shop;
        private readonly Panel _panel;
        private readonly TextFieldControl _search;
        private readonly OriginalCashShopGiftBox _giftBox;
        private readonly ConcurrentDictionary<string, Texture2D?> _art = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _artAsked = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> _artReady = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Zone> _zones = new();

        private int _category, _categoryScroll, _page;
        private bool _giftTab;
        private int? _selectedStorage;
        private CashShopPackage? _sheetPackage;
        private int _sheetOption;
        private bool _sheetGift;
        private string? _hover;
        private bool _opening;

        private readonly record struct Zone(string Id, Rectangle Bounds, bool Enabled, Action? Run);

        public OriginalCashShopWindow(CashShopManager shop)
        {
            _shop = shop;
            AutoViewSize = false;
            Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, StageSize.X, StageSize.Y));
            ControlSize = new Point(size.Width, size.Height);
            ViewSize = ControlSize;
            Interactive = true;
            Visible = false;

            _panel = new Panel();
            Controls.Add(_panel);

            _search = TextFieldControl.Create();
            GfxTextInput.Place(_search, SearchBox);
            _search.ValueChanged += (_, _) => _page = 0;
            _search.Click += (_, _) => _search.OnFocus();
            Controls.Add(_search);

            _giftBox = new OriginalCashShopGiftBox();
            _shop.OpenStateReceived += OnOpenState;
            _shop.ResultReceived += OnResult;
        }

        /// <summary>True when the Original interface is on and the game data has the sheet of the shop.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        private static CashShopService? Service => MuGame.Network?.GetCashShopService();

        private static string Text(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        private static string Number(double value) => value.ToString("N0", CultureInfo.InvariantCulture);

        public override void Dispose()
        {
            _shop.OpenStateReceived -= OnOpenState;
            _shop.ResultReceived -= OnResult;
            foreach (var (name, copy) in _artReady)
            {
                if (!_art.TryGetValue(name, out Texture2D? original) || !ReferenceEquals(original, copy))
                    copy.Dispose();
            }

            _artReady.Clear();
            base.Dispose();
        }

        // ─────────────────────────────── Opening and closing ───────────────────────────────

        /// <summary>Asks the server to open the shop, or closes it; the sheet shows on the answer of the server.</summary>
        public void Toggle()
        {
            if (Visible)
            {
                Close();
                return;
            }

            if (!_shop.IsAvailable)
            {
                RequestDialog.ShowInfo("The item shop is not available on this server.");
                return;
            }

            _opening = true;
            _ = Service?.SendOpenStateAsync(isClosed: false);
        }

        private void OnOpenState(bool allowed)
        {
            if (!_opening)
                return;
            _opening = false;
            if (!Usable)
                return;
            if (!allowed)
            {
                RequestDialog.ShowInfo("The item shop can only be opened in a safe zone, while not trading or talking to an NPC.");
                return;
            }

            _sheetPackage = null;
            _page = 0;
            _search.Value = string.Empty;
            Point screen = UiScaler.VirtualSize;
            X = Math.Max(0, (screen.X - ViewSize.X) / 2);
            Y = Math.Max(0, (screen.Y - ViewSize.Y) / 2 - 30);
            Visible = true;
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
            _ = Service?.SendPointInfoRequestAsync();
            RequestStorage(_giftTab, 1);
        }

        /// <summary>Closes the shop and tells the server.</summary>
        public void Close()
        {
            _giftBox.Hide();
            _sheetPackage = null;
            _search.Blur();
            if (Scene?.FocusControl == _search)
                Scene.FocusControl = null;
            if (_shop.IsOpen)
            {
                _shop.MarkClosed();
                _ = Service?.SendOpenStateAsync(isClosed: true);
            }

            Visible = false;
        }

        private void OnResult(bool success, string message)
        {
            if (!Visible)
                return;
            RequestDialog.ShowInfo(message);
            if (!success)
                return;

            // The points and the storage changed with a purchase or a use.
            _ = Service?.SendPointInfoRequestAsync();
            RequestStorage(_shop.IsGiftStorage, _shop.StoragePage);
        }

        private void RequestStorage(bool gift, int page)
        {
            _giftTab = gift;
            _shop.IsGiftStorage = gift;
            _selectedStorage = null;
            _ = Service?.SendStorageListRequestAsync(Math.Max(1, page), gift);
        }

        // ─────────────────────────────── Data ───────────────────────────────

        private IReadOnlyList<CashShopCategory> Categories =>
            _shop.Catalog?.Categories ?? (IReadOnlyList<CashShopCategory>)Array.Empty<CashShopCategory>();

        /// <summary>The packages shown: those of the category, or with words in the search box those that carry them.</summary>
        private List<CashShopPackage> Packages()
        {
            if (_shop.Catalog is not { } catalog)
                return new List<CashShopPackage>();

            string wanted = _search.Value.Trim();
            if (wanted.Length > 0)
            {
                return catalog.Packages
                    .Where(package => package.IsForSale && package.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(package => package.Seq).Select(group => group.First()).ToList();
            }

            var categories = catalog.Categories;
            if (categories.Count == 0)
                return new List<CashShopPackage>();
            _category = Math.Clamp(_category, 0, categories.Count - 1);
            return catalog.GetPackages(categories[_category].Seq).ToList();
        }

        private static int PriceSeqAt(CashShopPackage package, int option) =>
            package.PriceSeqs.Length == 0 ? 0 : package.PriceSeqs[Math.Clamp(option, 0, package.PriceSeqs.Length - 1)];

        private int PriceOf(CashShopPackage package, int option)
        {
            if (package.IsBundle || _shop.Catalog is not { } catalog)
                return package.Price;
            var lines = catalog.GetPriceOption(PriceSeqAt(package, option));
            return lines.Count > 0 ? lines[0].Price : package.Price;
        }

        /// <summary>What a price option gives ("7 Day(s)", "5 ea"); empty when the script says nothing.</summary>
        private string OptionWords(CashShopPackage package, int option)
        {
            if (package.IsBundle || _shop.Catalog is not { } catalog)
                return string.Empty;
            var lines = catalog.GetPriceOption(PriceSeqAt(package, option));
            return string.Join(", ", lines.Where(line => line.Value.Length > 0).Select(line => (line.Value + " " + line.Unit).Trim()));
        }

        /// <summary>What a bought item holds, for the storage list ("1 ea", "7 Day(s)").</summary>
        private string StorageOption(int priceSeq)
        {
            if (_shop.Catalog is not { } catalog)
                return string.Empty;
            return string.Join(", ", catalog.GetPriceOption(priceSeq).Where(line => line.Value.Length > 0).Select(line => (line.Value + " " + line.Unit).Trim()));
        }

        private string StorageName(CashShopStorageEntry entry) =>
            _shop.Catalog?.GetProductName(entry.ProductSeq) ?? "Item " + entry.ProductSeq;

        private static ItemDefinition? Definition(CashShopPackage package) =>
            package.ItemCode > 0 ? ItemDatabase.GetItemDefinition((byte)(package.ItemCode / 512), (short)(package.ItemCode % 512)) : null;

        // ─────────────────────────────── Actions ───────────────────────────────

        private void OpenSheet(CashShopPackage package, bool gift)
        {
            if (gift && !package.IsGiftable)
            {
                RequestDialog.ShowInfo(Text(2906, "This item cannot be sent as a gift."));
                return;
            }

            _sheetPackage = package;
            _sheetGift = gift;
            _sheetOption = 0;
        }

        private void ConfirmSheet()
        {
            if (_sheetPackage is not { } package || _shop.Catalog is not { } catalog)
                return;

            int category = package.CategorySeq;
            int priceSeq = package.PriceSeqs.Length > 1 ? PriceSeqAt(package, _sheetOption) : 0;
            int option = _sheetOption;
            _sheetPackage = null;
            if (!_sheetGift)
            {
                _ = Service?.SendBuyRequestAsync(package.Seq, category, priceSeq, package.CashType);
                return;
            }

            string price = PriceOf(package, option) + " " + CashShopCatalog.CoinName(package.CashType);
            _giftBox.Show(Scene, package.Name, price, OptionWords(package, option), (receiver, message) =>
            {
                if (string.Equals(receiver, MuGame.Network?.GetCharacterState()?.Name, StringComparison.OrdinalIgnoreCase))
                {
                    RequestDialog.ShowInfo("You cannot send a gift to yourself.");
                    return;
                }

                _ = Service?.SendGiftRequestAsync(package.Seq, category, priceSeq, package.CashType, receiver, message);
            });
        }

        private void UseSelected()
        {
            if (_shop.Storage.FirstOrDefault(entry => entry.StorageIndex == _selectedStorage) is not { } entry)
                return;
            string words = Text(2923, "Do you wish to use %s?").Replace("%s", StorageName(entry)).Replace("##", "\n");
            RequestDialog.Show(words, onAccept: () => _ = Service?.SendUseStorageItemAsync(entry.StorageIndex, entry.ItemSequence, entry.ItemType));
        }

        // ─────────────────────────────── Layout ───────────────────────────────

        private Vector2 At(float x, float y) =>
            UiScaler.SnapToPixel(DisplayRectangle.Location.ToVector2() + new Vector2(x, y) * GfxMovie.InterfaceScale);

        private Rectangle Area(float x, float y, float width, float height)
        {
            const float scale = GfxMovie.InterfaceScale;
            Point origin = DisplayRectangle.Location;
            return new Rectangle(origin.X + (int)MathF.Round(x * scale), origin.Y + (int)MathF.Round(y * scale),
                (int)MathF.Round(width * scale), (int)MathF.Round(height * scale));
        }

        private static (float X, float Y) BoxAt(int index) =>
            (BoxX + BoxPitchX * (index % 3), BoxY + BoxPitchY * (index / 3));

        /// <summary>Everything that answers the pointer this frame; later entries lie above earlier ones.</summary>
        private void BuildZones(List<CashShopPackage> packages)
        {
            _zones.Clear();
            bool sheet = _sheetPackage != null;
            bool free = !sheet && !_giftBox.Visible;

            var categories = Categories;
            for (int row = 0; row < CategoryRows && _categoryScroll + row < categories.Count; row++)
            {
                int index = _categoryScroll + row;
                _zones.Add(new Zone("cat:" + index, Area(CategoryX, CategoryY + CategoryPitch * row, 73 * K, 27 * K), free, () =>
                {
                    _category = index;
                    _page = 0;
                    _search.Value = string.Empty;
                }));
            }

            int pages = Math.Max(1, (packages.Count + BoxesPerPage - 1) / BoxesPerPage);
            _page = Math.Clamp(_page, 0, pages - 1);
            for (int i = 0; i < BoxesPerPage && _page * BoxesPerPage + i < packages.Count; i++)
            {
                CashShopPackage package = packages[_page * BoxesPerPage + i];
                (float x, float y) = BoxAt(i);
                _zones.Add(new Zone("box:" + i, Area(x, y, BoxWidth, BoxHeight), free, () => OpenSheet(package, false)));
                _zones.Add(new Zone("gift:" + i, Area(x + 94, y + 82, 25 * K, 25 * K), free && package.IsGiftable, () => OpenSheet(package, true)));
                _zones.Add(new Zone("buy:" + i, Area(x + 136, y + 82, 25 * K, 25 * K), free, () => OpenSheet(package, false)));
            }

            _zones.Add(new Zone("pageL", Area(PagerCentre - 78, PagerY, 20 * K, 23 * K), free && _page > 0, () => _page--));
            _zones.Add(new Zone("pageR", Area(PagerCentre + 46, PagerY, 20 * K, 23 * K), free && _page < pages - 1, () => _page++));
            _zones.Add(new Zone("refresh", Area(964, 136, 25 * K, 25 * K), free, () => _ = Service?.SendPointInfoRequestAsync()));

            _zones.Add(new Zone("tab:0", Area(TabX, TabY, 49 * K, 20 * K), free, () => RequestStorage(false, 1)));
            _zones.Add(new Zone("tab:1", Area(TabX + TabPitch, TabY, 49 * K, 20 * K), free, () => RequestStorage(true, 1)));
            for (int row = 0; row < ListRows && row < _shop.Storage.Count; row++)
            {
                int storageIndex = _shop.Storage[row].StorageIndex;
                _zones.Add(new Zone("row:" + row, Area(ListX - 6, ListY + ListPitch * row - 3, ListRight - ListX + 8, ListPitch), free,
                    () => _selectedStorage = storageIndex));
            }

            int storagePages = Math.Max(1, _shop.StorageTotalPages);
            _zones.Add(new Zone("stL", Area(812, StoragePagerY + 4, 18 * K, 20 * K), free && _shop.StoragePage > 1,
                () => RequestStorage(_giftTab, _shop.StoragePage - 1)));
            _zones.Add(new Zone("stR", Area(948, StoragePagerY + 4, 18 * K, 20 * K), free && _shop.StoragePage < storagePages,
                () => RequestStorage(_giftTab, _shop.StoragePage + 1)));
            _zones.Add(new Zone("use", Area(800, ButtonsY, 52 * K, 26 * K), free && _selectedStorage != null, UseSelected));
            _zones.Add(new Zone("close", Area(905, ButtonsY, 52 * K, 26 * K), free, Close));

            if (_sheetPackage is { } chosen && !_giftBox.Visible)
            {
                // The sheet takes every click while it is open.
                _zones.Add(new Zone("sheet", Area(0, 0, StageSize.X, StageSize.Y), false, null));
                int options = chosen.IsBundle ? 0 : chosen.PriceSeqs.Length;
                for (int i = 0; i < options && i < 6; i++)
                {
                    int option = i;
                    _zones.Add(new Zone("opt:" + i, Area(SheetX + 10 * K, SheetY + (108 + 16 * i) * K, 178 * K, 16 * K), true, () => _sheetOption = option));
                }

                _zones.Add(new Zone("sheetOk", Area(SheetX + 38 * K, SheetY + 250 * K, 52 * K, 26 * K), true, ConfirmSheet));
                _zones.Add(new Zone("sheetCancel", Area(SheetX + 108 * K, SheetY + 250 * K, 52 * K, 26 * K), true, () => _sheetPackage = null));
            }
        }

        private Zone? Find(string id)
        {
            foreach (Zone zone in _zones)
            {
                if (zone.Id == id)
                    return zone;
            }

            return null;
        }

        // ─────────────────────────────── Frame ───────────────────────────────

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (Status != GameControlStatus.Ready || !Visible)
                return;
            if (!Usable)
            {
                Close();
                return;
            }

            KeyboardState keys = MuGame.Instance.Keyboard;
            if (keys.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape) && !_giftBox.Visible)
            {
                Scene?.ConsumeKeyboardEscape();
                if (_sheetPackage != null)
                    _sheetPackage = null;
                else
                    Close();
                return;
            }

            BuildZones(Packages());

            var mouse = MuGame.Instance.UiMouseState;
            _hover = null;
            Zone? hovered = null;
            if (!_giftBox.Visible && Scene?.MouseHoverControl is { } over && (over == this || over == _panel || over == _search))
            {
                for (int i = _zones.Count - 1; i >= 0; i--)
                {
                    if (!_zones[i].Bounds.Contains(mouse.Position))
                        continue;
                    hovered = _zones[i];
                    break;
                }
            }

            if (hovered is { Enabled: true } live)
            {
                _hover = live.Id;
                bool released = mouse.LeftButton == ButtonState.Released && MuGame.Instance.PrevUiMouseState.LeftButton == ButtonState.Pressed;
                if (released && live.Run != null)
                {
                    SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                    live.Run();
                }
            }
        }

        /// <summary>A click on the sheet is used by it.</summary>
        public override bool OnClick()
        {
            base.OnClick();
            return true;
        }

        public override bool ProcessMouseScroll(int scrollDelta)
        {
            if (!Visible || _sheetPackage != null)
                return Visible;

            var mouse = MuGame.Instance.UiMouseState.Position;
            if (Area(CategoryX, CategoryY, 73 * K, CategoryPitch * CategoryRows).Contains(mouse))
                _categoryScroll = Math.Clamp(_categoryScroll - Math.Sign(scrollDelta), 0, Math.Max(0, Categories.Count - CategoryRows));
            else if (Area(BoxX, BoxY, BoxPitchX * 3, BoxPitchY * 3).Contains(mouse))
                _page = Math.Max(0, _page - Math.Sign(scrollDelta));
            return true;
        }

        // ─────────────────────────────── Drawing ───────────────────────────────

        /// <summary>A picture of the shop art; null until it is loaded (it is asked for on first use).</summary>
        private Texture2D? Art(string name)
        {
            if (_artReady.TryGetValue(name, out Texture2D? ready) && !ready.IsDisposed)
                return ready;
            if (_art.TryGetValue(name, out Texture2D? texture))
            {
                if (texture is not { IsDisposed: false })
                    return null;
                return _artReady[name] = Premultiplied(texture);
            }

            if (_artAsked.Add(name))
                _ = LoadAsync(name);
            return null;

            async Task LoadAsync(string file)
            {
                try
                {
                    _art[file] = await TextureLoader.Instance.PrepareAndGetTexture(ArtFolder + file);
                }
                catch (Exception e) when (e is IOException or ApplicationException or InvalidDataException)
                {
                    Console.WriteLine($"[ItemShop] {file}: {e.Message}");
                    _art[file] = null;
                }
            }
        }

        /// <summary>
        /// The pictures keep full colour in their see-through pixels, which shows as a pale edge when they are
        /// drawn like the rest of the interface; this makes a copy with the colour weighted by its opacity.
        /// </summary>
        private static Texture2D Premultiplied(Texture2D texture)
        {
            if (texture.Format != SurfaceFormat.Color)
                return texture;
            var pixels = new Color[texture.Width * texture.Height];
            texture.GetData(pixels);
            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                if (c.A != 255)
                    pixels[i] = new Color((byte)(c.R * c.A / 255), (byte)(c.G * c.A / 255), (byte)(c.B * c.A / 255), c.A);
            }

            var copy = new Texture2D(texture.GraphicsDevice, texture.Width, texture.Height, false, SurfaceFormat.Color);
            copy.SetData(pixels);
            return copy;
        }

        // Pixels of the pictures in their files; the loader pads them to powers of two, so the sizes are kept here.
        private static readonly Dictionary<string, Point> ArtSizes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ingame_Bt01.tga"] = new Point(73, 27),
            ["ingame_Bt03.tga"] = new Point(52, 26),
            ["ingame_Bt_Cash.tga"] = new Point(25, 25),
            ["ingame_Bt_Gift.tga"] = new Point(25, 25),
            ["ingame_Bt_Reset.tga"] = new Point(25, 25),
            ["ingame_Bt_page_L.tga"] = new Point(20, 23),
            ["ingame_Bt_page_R.tga"] = new Point(20, 23),
            ["IGS_Storage_Page.tga"] = new Point(80, 25),
            ["IGS_Storage_Page_Left.tga"] = new Point(18, 20),
            ["IGS_Storage_Page_Right.tga"] = new Point(18, 20),
            ["ingame_Tab01.tga"] = new Point(49, 20),
            ["ingame_Tab02.tga"] = new Point(49, 20),
            ["ingame_pack_back01.tga"] = new Point(198, 291),
            ["ingame_pack_check.tga"] = new Point(15, 15),
        };

        /// <summary>One of the looks a picture holds one below the other, at a place of the sheet.</summary>
        private void Sprite(SpriteBatch spriteBatch, string name, float x, float y, int look = 0)
        {
            if (Art(name) is not { } texture || !ArtSizes.TryGetValue(name, out Point size))
                return;
            var source = new Rectangle(0, size.Y * look, size.X, size.Y);
            spriteBatch.Draw(texture, Area(x, y, size.X * K, size.Y * K), source, Color.White * Alpha);
        }

        /// <summary>Look of a three-look button: plain, under the pointer, pressed (or switched off).</summary>
        private int Look(string id, bool enabled = true)
        {
            if (!enabled)
                return 2;
            if (_hover != id)
                return 0;
            return MuGame.Instance.UiMouseState.LeftButton == ButtonState.Pressed ? 2 : 1;
        }

        private void Write(SpriteBatch spriteBatch, string text, float x, float y, Color color) =>
            OrnateDraw.Text(spriteBatch, text, At(x, y), TextSize, color, Alpha);

        private void WriteCentred(SpriteBatch spriteBatch, string text, float left, float width, float y, Color color)
        {
            Vector2 size = OrnateDraw.Measure(text, TextSize);
            OrnateDraw.Text(spriteBatch, text, At(left, y) + new Vector2((width * GfxMovie.InterfaceScale - size.X) / 2f, 0f), TextSize, color, Alpha);
        }

        private void WriteRight(SpriteBatch spriteBatch, string text, float right, float y, Color color)
        {
            Vector2 size = OrnateDraw.Measure(text, TextSize);
            OrnateDraw.Text(spriteBatch, text, At(right, y) - new Vector2(size.X, 0f), TextSize, color, Alpha);
        }

        private static string Fit(string text, float stageWidth) =>
            PlayerShopUi.Ellipsize(text, TextSize, (int)(stageWidth * GfxMovie.InterfaceScale));

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            _panel.Draw(gameTime);
            using (PlayerShopUi.BeginUiBatch())
            {
                var packages = Packages();
                DrawCategories(spriteBatch);
                DrawBoxes(spriteBatch, packages);
                DrawAccount(spriteBatch);
                DrawStorage(spriteBatch);
                DrawSearch(spriteBatch);
                if (_sheetPackage is { } package && !_giftBox.Visible)
                    DrawSheet(spriteBatch, package);
            }

            _search.Draw(gameTime);
        }

        /// <summary>The search field of the file has no art of its own: a dark box with a word in it marks the place.</summary>
        private void DrawSearch(SpriteBatch spriteBatch)
        {
            Rectangle box = Area(SearchBox.X - 4, SearchBox.Y - 3, SearchBox.Width + 8, SearchBox.Height + 6);
            spriteBatch.Draw(GraphicsManager.Instance.Pixel, box, new Color(70, 70, 70) * Alpha);
            box.Inflate(-1, -1);
            spriteBatch.Draw(GraphicsManager.Instance.Pixel, box, new Color(8, 8, 8) * Alpha);
            if (_search.Value.Length == 0 && Scene?.FocusControl != _search)
                Write(spriteBatch, "Search", SearchBox.X, SearchBox.Y + 2, Dim);
        }

        private void DrawCategories(SpriteBatch spriteBatch)
        {
            var categories = Categories;
            bool searching = _search.Value.Trim().Length > 0;
            for (int row = 0; row < CategoryRows && _categoryScroll + row < categories.Count; row++)
            {
                int index = _categoryScroll + row;
                bool chosen = index == _category && !searching;
                float y = CategoryY + CategoryPitch * row;
                Sprite(spriteBatch, "ingame_Bt01.tga", CategoryX, y, chosen ? 1 : Look("cat:" + index));
                WriteCentred(spriteBatch, Fit(categories[index].Name, 100), CategoryX, 73 * K, y + 14, chosen ? Gold : Words);
            }
        }

        private void DrawBoxes(SpriteBatch spriteBatch, List<CashShopPackage> packages)
        {
            if (_shop.Catalog == null)
            {
                WriteCentred(spriteBatch, "The list of items of this shop is not in the game data.", BoxX, BoxPitchX * 3 - 15, BoxY + BoxPitchY + 60, Dim);
            }

            for (int i = 0; i < BoxesPerPage && _page * BoxesPerPage + i < packages.Count; i++)
            {
                CashShopPackage package = packages[_page * BoxesPerPage + i];
                (float x, float y) = BoxAt(i);
                bool over = _hover == "box:" + i || _hover == "buy:" + i || _hover == "gift:" + i;
                WriteCentred(spriteBatch, Fit(package.Name, BoxWidth - 16), x, BoxWidth, y + 9, over ? Gold : Words);

                if (Definition(package) is { } definition)
                {
                    Texture2D? figure = BmdPreviewRenderer.TryGetCachedPreview(definition, 96, 96) ?? BmdPreviewRenderer.GetPreview(definition, 96, 96);
                    if (figure != null)
                        spriteBatch.Draw(figure, Area(x + 14, y + 32, 86, 86), Color.White * Alpha);
                }

                if (package.IsGiftable)
                    Sprite(spriteBatch, "ingame_Bt_Gift.tga", x + 94, y + 82, Look("gift:" + i));
                Sprite(spriteBatch, "ingame_Bt_Cash.tga", x + 136, y + 82, Look("buy:" + i));
                WriteCentred(spriteBatch, PriceOf(package, 0) + " " + CashShopCatalog.CoinName(package.CashType), x, BoxWidth, y + 127, Value);
            }

            int pages = Math.Max(1, (packages.Count + BoxesPerPage - 1) / BoxesPerPage);
            Sprite(spriteBatch, "ingame_Bt_page_L.tga", PagerCentre - 78, PagerY, Look("pageL", _page > 0));
            Sprite(spriteBatch, "ingame_Bt_page_R.tga", PagerCentre + 46, PagerY, Look("pageR", _page < pages - 1));
            WriteCentred(spriteBatch, (_page + 1) + " / " + pages, PagerCentre - 46, 92, PagerY + 12, Words);
        }

        private void DrawAccount(SpriteBatch spriteBatch)
        {
            WriteCentred(spriteBatch, MuGame.Network?.GetCharacterState()?.Name ?? string.Empty, 790, 205, 29, Gold);
            (string Label, double Points)[] lines =
            {
                ("W Coin (C)", _shop.WCoinC),
                ("W Coin (P)", _shop.WCoinP),
                ("Goblin Points", _shop.GoblinPoints),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                float y = PointsY + PointsPitch * i;
                Write(spriteBatch, lines[i].Label, PointsLabelX, y, Words);
                WriteRight(spriteBatch, Number(lines[i].Points), PointsValueRight, y, Value);
            }

            Sprite(spriteBatch, "ingame_Bt_Reset.tga", 964, 136, Look("refresh"));
        }

        private void DrawStorage(SpriteBatch spriteBatch)
        {
            Sprite(spriteBatch, _giftTab ? "ingame_Tab02.tga" : "ingame_Tab01.tga", TabX, TabY);
            Sprite(spriteBatch, _giftTab ? "ingame_Tab01.tga" : "ingame_Tab02.tga", TabX + TabPitch, TabY);
            WriteCentred(spriteBatch, Text(2888, "Storage"), TabX, 49 * K, TabY + 10, _giftTab ? Dim : Gold);
            WriteCentred(spriteBatch, Text(2892, "Gift"), TabX + TabPitch, 49 * K, TabY + 10, _giftTab ? Gold : Dim);

            Write(spriteBatch, Text(2951, "Item Name"), ListX, ListHeaderY, Gold);
            Write(spriteBatch, _giftTab ? "From" : "Option", ListSplit + 4, ListHeaderY, Gold);
            var storage = _shop.Storage;
            for (int row = 0; row < ListRows && row < storage.Count; row++)
            {
                CashShopStorageEntry entry = storage[row];
                bool chosen = entry.StorageIndex == _selectedStorage;
                float y = ListY + ListPitch * row;
                if (chosen)
                    spriteBatch.Draw(GraphicsManager.Instance.Pixel, Area(ListX - 6, y - 3, ListRight - ListX + 8, ListPitch), Gold * (0.18f * Alpha));
                Color color = chosen ? Gold : _hover == "row:" + row ? Color.White : Words;
                Write(spriteBatch, Fit(StorageName(entry), ListSplit - ListX - 6), ListX, y, color);
                string extra = _giftTab ? entry.Sender ?? string.Empty : StorageOption(entry.PriceSeq);
                Write(spriteBatch, Fit(extra, ListRight - ListSplit - 8), ListSplit + 4, y, Dim);
            }

            int pages = Math.Max(1, _shop.StorageTotalPages);
            Sprite(spriteBatch, "IGS_Storage_Page.tga", 830, StoragePagerY);
            Sprite(spriteBatch, "IGS_Storage_Page_Left.tga", 812, StoragePagerY + 4, Look("stL", _shop.StoragePage > 1));
            Sprite(spriteBatch, "IGS_Storage_Page_Right.tga", 948, StoragePagerY + 4, Look("stR", _shop.StoragePage < pages));
            WriteCentred(spriteBatch, Math.Max(1, _shop.StoragePage) + " / " + pages, 830, 80 * K, StoragePagerY + 14, Words);

            Sprite(spriteBatch, "ingame_Bt03.tga", 800, ButtonsY, Look("use", _selectedStorage != null));
            WriteCentred(spriteBatch, Text(2887, "Use"), 800, 52 * K, ButtonsY + 14, _selectedStorage != null ? Words : Dim);
            Sprite(spriteBatch, "ingame_Bt03.tga", 905, ButtonsY, Look("close"));
            WriteCentred(spriteBatch, "Close", 905, 52 * K, ButtonsY + 14, Words);
        }

        /// <summary>The purchase sheet of the game over the boxes: the item, its price options and the two answers.</summary>
        private void DrawSheet(SpriteBatch spriteBatch, CashShopPackage package)
        {
            spriteBatch.Draw(GraphicsManager.Instance.Pixel, Area(0, 0, StageSize.X, StageSize.Y), Color.Black * (0.55f * Alpha));
            Sprite(spriteBatch, "ingame_pack_back01.tga", SheetX, SheetY);
            float Sx(float x) => SheetX + x * K;
            float Sy(float y) => SheetY + y * K;

            WriteCentred(spriteBatch, _sheetGift ? Text(2907, "Gift Confirmation") : Text(2896, "Purchase Confirmation"), Sx(0), 198 * K, Sy(5), Gold);
            if (Definition(package) is { } definition)
            {
                Texture2D? figure = BmdPreviewRenderer.TryGetCachedPreview(definition, 96, 96) ?? BmdPreviewRenderer.GetPreview(definition, 96, 96);
                if (figure != null)
                    spriteBatch.Draw(figure, Area(Sx(72), Sy(25), 54 * K, 54 * K), Color.White * Alpha);
            }

            WriteCentred(spriteBatch, Fit(package.Name, 180 * K), Sx(0), 198 * K, Sy(88), Words);
            int options = package.IsBundle ? 0 : package.PriceSeqs.Length;
            if (options == 0)
            {
                Write(spriteBatch, "Bundle", Sx(14), Sy(110), Words);
            }

            for (int i = 0; i < options && i < 6; i++)
            {
                bool chosen = i == Math.Clamp(_sheetOption, 0, options - 1);
                float y = Sy(108 + 16 * i);
                Sprite(spriteBatch, "ingame_pack_check.tga", Sx(11), y + 1, chosen ? 1 : 0);
                string words = OptionWords(package, i);
                Color color = chosen ? Gold : _hover == "opt:" + i ? Color.White : Words;
                Write(spriteBatch, words.Length > 0 ? words : "1 ea", Sx(29), y + 5, color);
                WriteRight(spriteBatch, PriceOf(package, i).ToString(CultureInfo.InvariantCulture), Sx(186), y + 5, color);
            }

            // The strip has room for a short line beside its coins; a long coin name is left out.
            string price = PriceOf(package, _sheetOption).ToString(CultureInfo.InvariantCulture);
            string priceAndCoin = price + " " + CashShopCatalog.CoinName(package.CashType);
            bool fits = OrnateDraw.Measure(priceAndCoin, TextSize).X <= 74 * K * GfxMovie.InterfaceScale;
            WriteRight(spriteBatch, fits ? priceAndCoin : price, Sx(189), Sy(222), Value);
            WriteCentred(spriteBatch, _sheetGift ? Text(2908, "Do you want to gift the following item(s)?") : Text(2897, "Do you wish to buy the following item(s)?"),
                Sx(0), 198 * K, Sy(240), Dim);

            Sprite(spriteBatch, "ingame_Bt03.tga", Sx(38), Sy(250), Look("sheetOk"));
            WriteCentred(spriteBatch, _sheetGift ? Text(2892, "Gift") : Text(2886, "Buy"), Sx(38), 52 * K, Sy(250) + 14, Gold);
            Sprite(spriteBatch, "ingame_Bt03.tga", Sx(108), Sy(250), Look("sheetCancel"));
            WriteCentred(spriteBatch, Text(229, "Cancel"), Sx(108), 52 * K, Sy(250) + 14, Words);
        }

        /// <summary>The stone sheet of the file; everything on it is drawn by the window.</summary>
        private sealed class Panel : GfxWindowControl
        {
            public Panel()
                : base(MovieName, "g_mcIngameShop.mcIgsMain", StageSize)
            {
                Solo = true;
                SetText("tiSearchItem.textField", null);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using tContentPatch;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.UI;

namespace ImproveGameLite
{
    /// <summary>大背包存档条目 (精简三元组, 避免序列化整个 Item)</summary>
    public class BagItem
    {
        public int type;
        public int stack;
        public int prefix;
    }

    /// <summary>
    /// 大背包系统: 200 格, 存档在 setting.json 的 Data.BigBagItems, 运行时为 Item[200]。
    /// - 拾取: Player.GetItem postfix 把"背包装不下的剩余"收进大背包 (背包满 = 全部进大背包)
    /// - 制作: Recipe.CollectItemsToCraftWithFrom postfix 把大背包计入 _ownedItems 材料缓存;
    ///   CraftingRequests.Consume prefix 大背包先扣, 不足部分走原版 (背包/箱子);
    ///   CraftingRequests.CanCraftLocally postfix 使"背包+大背包够"也判定为本地可制作;
    ///   便携制作站 prefix 额外把大背包内放置物计入 adjTile (工作台/铁砧/熔炉等)
    /// </summary>
    internal static class BigBag
    {
        public const int MaxSlots = 200;

        /// <summary>运行时容器 (进入世界后可用)</summary>
        public static readonly Item[] Inv = new Item[MaxSlots];

        private static Action<Item[], int> _collectItems;
        private static Action _addGroupFake;
        private static bool _reflectDone;

        public static void EnsureInit()
        {
            for (int i = 0; i < MaxSlots; i++)
                if (Inv[i] == null) Inv[i] = new Item();
        }

        /// <summary>从存档重建 (OnEnterWorld)</summary>
        public static void LoadFromData()
        {
            EnsureInit();
            for (int i = 0; i < MaxSlots; i++) Inv[i].TurnToAir();

            List<BagItem> list = Setting.data?.BigBagItems;
            if (list == null) return;
            for (int i = 0; i < list.Count && i < MaxSlots; i++)
            {
                BagItem b = list[i];
                if (b == null || b.type <= 0 || b.stack <= 0) continue;
                Inv[i].SetDefaults(b.type);
                Inv[i].stack = b.stack;
                if (b.prefix > 0) Inv[i].prefix = (byte)b.prefix;
            }
        }

        /// <summary>写回存档数据并请求框架保存</summary>
        public static void SaveToData()
        {
            if (Setting.data == null) return;
            List<BagItem> list = new List<BagItem>(MaxSlots);
            for (int i = 0; i < MaxSlots; i++)
            {
                Item it = Inv[i];
                if (it == null || it.type <= 0 || it.stack <= 0) continue;
                list.Add(new BagItem { type = it.type, stack = it.stack, prefix = it.prefix });
            }
            Setting.data.BigBagItems = list;
            Setting.MarkDirty();
        }

        /// <summary>整理: 同类 (类型+前缀相同) 合并堆叠, 再按类型 id 排序, 空格沉底</summary>
        public static int SortAll()
        {
            EnsureInit();
            // 先做快照 (Inv 引用不能跨 TurnToAir 存活), 按类型 id 排序
            List<BagItem> items = new List<BagItem>(MaxSlots);
            for (int i = 0; i < MaxSlots; i++)
            {
                Item it = Inv[i];
                if (it != null && it.type > 0 && it.stack > 0)
                    items.Add(new BagItem { type = it.type, stack = it.stack, prefix = it.prefix });
            }
            items.Sort(delegate (BagItem a, BagItem b) { return a.type.CompareTo(b.type); });

            for (int i = 0; i < MaxSlots; i++) Inv[i].TurnToAir();
            int w = 0;
            for (int i = 0; i < items.Count; i++)
            {
                BagItem b = items[i];
                // 与前一格同类同前缀且未满 -> 并入
                if (w > 0)
                {
                    Item prev = Inv[w - 1];
                    if (prev.type == b.type && prev.prefix == b.prefix && prev.stack < prev.maxStack)
                    {
                        int take = Math.Min(prev.maxStack - prev.stack, b.stack);
                        prev.stack += take;
                        b.stack -= take;
                        if (b.stack <= 0) continue;
                    }
                }
                Item dst = Inv[w];
                dst.SetDefaults(b.type);
                dst.stack = b.stack;
                dst.prefix = (byte)b.prefix;
                w++;
            }
            SaveToData();
            return w;
        }

        /// <summary>
        /// 把大背包里与周围箱子 (玩家中心 30 格内) 已有同 id+前缀物品合并存入, 返回存入件数。
        /// 只并入箱子已有堆叠 (题目要求"与箱子相同的物品"), 箱子空位不动。
        /// </summary>
        public static int DepositToNearbyChests()
        {
            EnsureInit();
            Player p = Main.LocalPlayer;
            if (p == null || Main.chest == null) return 0;

            int px = (int)(p.Center.X / 16f);
            int py = (int)(p.Center.Y / 16f);
            const int range = 30;
            int moved = 0;

            for (int c = 0; c < Main.chest.Length; c++)
            {
                Chest ch = Main.chest[c];
                if (ch == null || ch.item == null) continue;
                if (Math.Abs(ch.x - px) > range || Math.Abs(ch.y - py) > range) continue;

                for (int i = 0; i < MaxSlots; i++)
                {
                    Item it = Inv[i];
                    if (it == null || it.type <= 0 || it.stack <= 0) continue;
                    for (int s = 0; s < ch.item.Length; s++)
                    {
                        Item ci = ch.item[s];
                        if (ci == null || ci.type != it.type || ci.prefix != it.prefix) continue;
                        if (ci.stack <= 0 || ci.stack >= ci.maxStack) continue;
                        int take = Math.Min(ci.maxStack - ci.stack, it.stack);
                        ci.stack += take;
                        it.stack -= take;
                        moved += take;
                        if (it.stack <= 0) { it.TurnToAir(); break; }
                    }
                    if (it.stack <= 0) continue;
                }
            }

            if (moved > 0) SaveToData();
            return moved;
        }

        /// <summary>
        /// 放回玩家背包: 每件物品先并入背包里同 id+前缀的可叠加堆叠, 再从第 1 格 (快捷栏) 往后放空格;
        /// 背包满即止, 放不下的留在大背包。只操作 0~53 格 (快捷栏+背包), 不碰钱币/弹药自动格。
        /// 返回放入的总件数。
        /// </summary>
        public static int MoveToInventory()
        {
            EnsureInit();
            Player p = Main.LocalPlayer;
            if (p == null || p.inventory == null) return 0;
            Item[] inv = p.inventory;
            const int bagEnd = 54; // 0-9 快捷栏, 10-53 背包
            int moved = 0;

            for (int i = 0; i < MaxSlots; i++)
            {
                Item it = Inv[i];
                if (it == null || it.type <= 0 || it.stack <= 0) continue;

                // 1) 先并入同类可叠加堆叠 (同 id+前缀且未满), 全背包扫一遍
                for (int s = 0; s < bagEnd && it.stack > 0; s++)
                {
                    Item dst = inv[s];
                    if (dst == null || dst.type != it.type || dst.prefix != it.prefix) continue;
                    if (dst.stack <= 0 || dst.stack >= dst.maxStack) continue;
                    int take = Math.Min(dst.maxStack - dst.stack, it.stack);
                    dst.stack += take;
                    it.stack -= take;
                    moved += take;
                }

                // 2) 再从第 1 格往后放空格
                for (int s = 0; s < bagEnd && it.stack > 0; s++)
                {
                    Item dst = inv[s];
                    if (dst != null && dst.type > 0 && dst.stack > 0) continue; // 非空
                    int take = Math.Min(it.maxStack, it.stack);
                    if (dst == null)
                    {
                        dst = new Item();
                        inv[s] = dst;
                    }
                    dst.SetDefaults(it.type);
                    dst.stack = take;
                    dst.prefix = it.prefix;
                    it.stack -= take;
                    moved += take;
                }

                if (it.stack <= 0) it.TurnToAir();
            }

            if (moved > 0) SaveToData();
            return moved;
        }

        /// <summary>
        /// 一键把玩家背包物品放进大背包: 每件先并入大背包同 id+前缀的可叠加堆叠, 剩余放大背包空格;
        /// 大背包满即止, 放不下的留在玩家背包。只操作 0~53 格 (快捷栏+背包), 不碰钱币/弹药自动格。
        /// </summary>
        public static int MoveToBigBag()
        {
            EnsureInit();
            Player p = Main.LocalPlayer;
            if (p == null || p.inventory == null) return 0;
            Item[] inv = p.inventory;
            const int bagEnd = 54;
            int moved = 0;

            for (int s = 0; s < bagEnd; s++)
            {
                Item it = inv[s];
                if (it == null || it.type <= 0 || it.stack <= 0) continue;

                // 1) 先并入大背包同类可叠加堆叠
                for (int i = 0; i < MaxSlots && it.stack > 0; i++)
                {
                    Item dst = Inv[i];
                    if (dst == null || dst.type != it.type || dst.prefix != it.prefix) continue;
                    if (dst.stack <= 0 || dst.stack >= dst.maxStack) continue;
                    int take = Math.Min(dst.maxStack - dst.stack, it.stack);
                    dst.stack += take;
                    it.stack -= take;
                    moved += take;
                }

                // 2) 再放大背包空格
                for (int i = 0; i < MaxSlots && it.stack > 0; i++)
                {
                    Item dst = Inv[i];
                    if (dst != null && dst.type > 0 && dst.stack > 0) continue; // 非空
                    int take = Math.Min(it.maxStack, it.stack);
                    if (dst == null)
                    {
                        dst = new Item();
                        Inv[i] = dst;
                    }
                    dst.SetDefaults(it.type);
                    dst.stack = take;
                    dst.prefix = it.prefix;
                    it.stack -= take;
                    moved += take;
                }

                if (it.stack <= 0) it.TurnToAir();
            }

            if (moved > 0) SaveToData();
            return moved;
        }

        /// <summary>大背包内某物品总数 (真实 id)</summary>
        public static int Count(int type)
        {
            if (type <= 0) return 0;
            int sum = 0;
            for (int i = 0; i < MaxSlots; i++)
            {
                Item it = Inv[i];
                if (it != null && it.type == type && it.stack > 0) sum += it.stack;
            }
            return sum;
        }

        /// <summary>大背包内某配方组成员总数</summary>
        public static int CountGroup(RecipeGroup g)
        {
            if (g == null || g.ValidItems == null) return 0;
            int sum = 0;
            for (int i = 0; i < MaxSlots; i++)
            {
                Item it = Inv[i];
                if (it != null && it.stack > 0 && g.ValidItems.Contains(it.type)) sum += it.stack;
            }
            return sum;
        }

        /// <summary>玩家背包 (前 58 格) 计数</summary>
        public static int CountInventory(int type)
        {
            Player p = Main.LocalPlayer;
            if (p?.inventory == null || type <= 0) return 0;
            int sum = 0;
            for (int i = 0; i < 58; i++)
            {
                Item it = p.inventory[i];
                if (it != null && it.type == type && it.stack > 0) sum += it.stack;
            }
            return sum;
        }

        public static int CountInventoryGroup(RecipeGroup g)
        {
            Player p = Main.LocalPlayer;
            if (p?.inventory == null || g?.ValidItems == null) return 0;
            int sum = 0;
            for (int i = 0; i < 58; i++)
            {
                Item it = p.inventory[i];
                if (it != null && it.stack > 0 && g.ValidItems.Contains(it.type)) sum += it.stack;
            }
            return sum;
        }

        /// <summary>按 id 找配方组 (fakeId 匹配, 组数很少直接遍历)</summary>
        public static RecipeGroup FindGroup(int idOrFake)
        {
            foreach (KeyValuePair<int, RecipeGroup> kv in RecipeGroup.recipeGroups)
                if (kv.Value != null && kv.Value.GetGroupFakeItemId() == idOrFake)
                    return kv.Value;
            return null;
        }

        /// <summary>尝试收下, 返回 true = 全部收下 (item.stack 会清零)</summary>
        public static bool TryAdd(Item item)
        {
            if (item == null || item.type <= 0 || item.stack <= 0) return false;
            EnsureInit();
            int type = item.type;
            int max = item.maxStack;
            // 1) 先堆叠
            for (int i = 0; i < MaxSlots && item.stack > 0; i++)
            {
                Item it = Inv[i];
                if (it != null && it.type == type && it.stack > 0 && it.stack < max)
                {
                    int space = max - it.stack;
                    int take = item.stack < space ? item.stack : space;
                    it.stack += take;
                    item.stack -= take;
                }
            }
            // 2) 空位
            for (int i = 0; i < MaxSlots && item.stack > 0; i++)
            {
                Item it = Inv[i];
                if (it == null || it.type <= 0 || it.stack <= 0)
                {
                    int take = item.stack < max ? item.stack : max;
                    it.SetDefaults(type);
                    it.stack = take;
                    item.stack -= take;
                }
            }
            return item.stack <= 0;
        }

        /// <summary>扣除指定数量 (同 id, 从后往前)</summary>
        public static void Remove(int type, int qty)
        {
            if (type <= 0 || qty <= 0) return;
            for (int i = MaxSlots - 1; i >= 0 && qty > 0; i--)
            {
                Item it = Inv[i];
                if (it == null || it.type != type || it.stack <= 0) continue;
                int take = it.stack < qty ? it.stack : qty;
                it.stack -= take;
                qty -= take;
                if (it.stack <= 0) it.TurnToAir();
            }
        }

        /// <summary>扣除配方组成员数量 (从后往前)</summary>
        public static void RemoveGroup(RecipeGroup g, int qty)
        {
            if (g?.ValidItems == null || qty <= 0) return;
            for (int i = MaxSlots - 1; i >= 0 && qty > 0; i--)
            {
                Item it = Inv[i];
                if (it == null || it.stack <= 0 || !g.ValidItems.Contains(it.type)) continue;
                int take = it.stack < qty ? it.stack : qty;
                it.stack -= take;
                qty -= take;
                if (it.stack <= 0) it.TurnToAir();
            }
        }

        /// <summary>
        /// 把大背包计入配方材料缓存 _ownedItems:
        /// 反射调用原版 Recipe.CollectItems (累加进 _ownedItems) + AddFakeCountsForItemGroups
        /// (组假计数是全量重算 set, 重复调用幂等)
        /// </summary>
        public static void CollectTick()
        {
            if (!_reflectDone)
            {
                _reflectDone = true;
                try
                {
                    var mi1 = AccessTools.Method(typeof(Recipe), "CollectItems");
                    var mi2 = AccessTools.Method(typeof(Recipe), "AddFakeCountsForItemGroups");
                    if (mi1 != null) _collectItems = (Action<Item[], int>)mi1.CreateDelegate(typeof(Action<Item[], int>));
                    if (mi2 != null) _addGroupFake = (Action)mi2.CreateDelegate(typeof(Action));
                }
                catch { /* 反射失败: 大背包材料不参与制作, 其他功能不受影响 */ }
            }
            try
            {
                _collectItems?.Invoke(Inv, MaxSlots);
                _addGroupFake?.Invoke();
            }
            catch { }
        }
    }

    /// <summary>
    /// 大背包 UI: F 键开关, 20 格 × 10 行, 格子直接用原版 ItemSlot 绘制与交互
    /// (左键拿/放/交换, 右键取一半, 自动堆叠, 拖拽均走原版逻辑)
    /// </summary>
    internal class BigBagUI : PatchMain
    {
        private const int SlotPitchMax = 44;

        /// <summary>
        /// 大背包格子的交互 context。
        /// 不能用 InventoryItem(0): context 0 + slot&lt;10 会画 hotbar 数字 1-9/0, 且 CoinSlot 钱包系统会介入显示金币状态;
        /// ChestItem(3) 的 PickItemMovementAction 与背包完全一致 (result=0, 标准拿放/交换/堆叠), 无数字无钱包联动。
        /// </summary>
        internal const int Ctx = ItemSlot.Context.ChestItem;

        private static UIState _state;
        private static UserInterface _ui;
        private static bool _open;
        private static bool _prevF;
        private static BigBagPanel _panel;
        private static int _builtCols;          // 当前布局按几列构建, 与设置不符时重建
        private static int _builtScreenH;       // 构建时的可见 UI 高度 (UIScale 换算后), 变化时重建
        private static UIElement _content;      // 格子容器 (滚动时整体移动, 标题/滚动条固定)
        private static int _rows;               // 内容总行数
        private static float _pitch;            // 构建时的格距
        private static int _visibleRows;        // 视口内可见行数
        private static int _scrollRow;          // 当前滚动行 (0 = 顶部)
        private static int _maxScrollRow;       // 最大滚动行
        private static bool _barDrag;           // 滚动条拖动中
        private static int _barGrab;            // 拖动起始相对偏移 (px)
        private static bool _prevBarLeft;       // 滚动条交互: 上帧 mouseLeft (update 阶段判按下沿)
        private static readonly List<BigBagSlot> _slots = new List<BigBagSlot>();

        /// <summary>
        /// 可见 UI 尺寸。
        /// 注意: UpdateUIStates/Toggle 所在帧阶段 Main.screenWidth/Height 已被 PlayerInput.SetZoom_UI()
        /// 换算为 UI 空间值 (物理像素 ÷ UIScale), 直接用即可, 再除 UIScale 会双重缩小导致格距过小互相重叠。
        /// </summary>
        private static float UiH => Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        private static float UiW => Main.screenWidth > 0 ? Main.screenWidth : 1920f;

        /// <summary>格距下限: ItemSlot 画出的格子约 52*0.75=39px, 间距小于它会互相重叠</summary>
        private const float SlotPitchMin = 42f;

        /// <summary>按当前设置构建/重建界面 (列数滑条或屏幕/缩放改动后下次打开即生效)</summary>
        private static void Build()
        {
            int cols = Utils.Clamp(Setting.data.BigBagColumns, 5, 20);
            int rows = (BigBag.MaxSlots + cols - 1) / cols;
            _builtCols = cols;
            _builtScreenH = (int)UiH;
            _rows = rows;

            // 格距: 只按宽度自适应 (不低于重叠下限); 高度方向装不下不再压小格子, 改为纵向滚动
            float pitch = SlotPitchMax;
            float pw = (UiW - 90f) / cols;
            if (pw < pitch) pitch = pw;
            if (pitch < SlotPitchMin) pitch = SlotPitchMin;
            _pitch = pitch;

            float contentH = 36f + rows * pitch + 10f; // 内容总高 (含标题行)

            // 可视行数: 屏幕内放不下的部分滚动查看 (按整行对齐, 无半格裁剪问题)
            float maxPanelH = UiH - 110f;
            if (maxPanelH < 36f + pitch + 10f) maxPanelH = 36f + pitch + 10f;
            float panelH = Math.Min(contentH, maxPanelH);
            _visibleRows = (int)Math.Max(1, Math.Floor((panelH - 46f) / pitch));
            if (_visibleRows > rows) _visibleRows = rows;
            panelH = 36f + _visibleRows * pitch + 10f;
            _maxScrollRow = rows - _visibleRows;
            if (_scrollRow > _maxScrollRow) _scrollRow = _maxScrollRow;
            if (_scrollRow < 0) _scrollRow = 0;

            // 右侧留 36px: 20 边距 + 滚动条轨道; 下限保证标题栏 5 个按钮放得下
            float width = Math.Max(cols * pitch + 36f, 286f);

            _state = new UIState();

            _panel = new BigBagPanel();
            _panel.Width.Set(width, 0f);
            _panel.Height.Set(panelH, 0f);
            _panel.HAlign = 0.5f;
            _panel.VAlign = 0.5f;
            _state.Append(_panel);

            // 标题尽量短, 右侧让给 [整理] [存箱] 两个按钮
            // 内容容器: 承载全部格子, 滚动时整体移动 Top (标题固定在面板上, 不随滚动)
            _content = new UIElement();
            _content.Width.Set(width - 36f, 0f);
            _content.Height.Set(rows * pitch, 0f);
            _content.Top.Set(36f, 0f);
            _panel.Append(_content);

            _slots.Clear();
            for (int i = 0; i < BigBag.MaxSlots; i++)
            {
                BigBagSlot slot = new BigBagSlot(i);
                slot.Left.Set(10f + (i % cols) * pitch, 0f);
                slot.Top.Set((i / cols) * pitch, 0f);
                slot.Width.Set(pitch, 0f);
                slot.Height.Set(pitch, 0f);
                _content.Append(slot);
                _slots.Add(slot);
            }
            UpdateContentTop();

            if (_ui != null) _ui.SetState(_open ? _state : null);
        }

        /// <summary>滚动后内容容器整体位移 (格子相对行号不变)</summary>
        private static void UpdateContentTop()
        {
            if (_content != null) _content.Top.Set(36f - _scrollRow * _pitch, 0f);
        }

        /// <summary>格子所在行是否在可视行内 (视口外的格子不画、不响应 hover/点击)</summary>
        internal static bool IsSlotVisible(int slot)
        {
            if (_builtCols <= 0) return true;
            int rel = (slot / _builtCols) - _scrollRow;
            return rel >= 0 && rel < _visibleRows;
        }

        /// <summary>滚动条轨道与滑块矩形 (绘制与交互共用; canScroll=false 时无需滚动)</summary>
        internal static void GetBarRects(out Rectangle track, out Rectangle thumb, out bool canScroll)
        {
            track = Rectangle.Empty;
            thumb = Rectangle.Empty;
            canScroll = _maxScrollRow > 0 && _panel != null;
            if (!canScroll) return;

            Rectangle p = _panel.GetDimensions().ToRectangle();
            track = new Rectangle(p.Right - 18, p.Top + 40, 10, p.Height - 50);
            int th = Math.Max(24, track.Height * _visibleRows / _rows);
            int travel = track.Height - th;
            int y = track.Y + (int)((long)travel * _scrollRow / _maxScrollRow);
            thumb = new Rectangle(track.X, y, track.Width, th);
        }

        /// <summary>标题栏控件: [X 关闭] [入包] [入仓] [存箱] [整理]</summary>
        internal static void GetButtonRects(out Rectangle sort, out Rectangle deposit, out Rectangle take,
            out Rectangle store, out Rectangle close)
        {
            sort = Rectangle.Empty;
            deposit = Rectangle.Empty;
            take = Rectangle.Empty;
            store = Rectangle.Empty;
            close = Rectangle.Empty;
            if (_panel == null) return;
            Rectangle p = _panel.GetDimensions().ToRectangle();
            const int w = 52, h = 24;
            int y = p.Top + 5;
            close = new Rectangle(p.Right - 8 - 22, y + 1, 22, 22); // 最右上角小方块
            take = new Rectangle(close.X - 6 - w, y, w, h);
            store = new Rectangle(take.X - 6 - w, y, w, h);
            deposit = new Rectangle(store.X - 6 - w, y, w, h);
            sort = new Rectangle(deposit.X - 6 - w, y, w, h);
        }

        /// <summary>滚轮: 每格一行; 滑条: 拖动/点轨道跳转。
        /// 在 update 阶段调用 (与 BigBagPanel 拖动同构): 需先于 _ui.Update 改完 _content.Top 本帧绘制才生效;
        /// update 阶段读到的 mouseLeft 是上帧值 (本帧 UpdateInput 还没跑), 用本地 prev 判按下沿;
        /// ScrollWheelDelta 此时是上帧值, 但每帧只被这里消费一次, 不会漏/重。</summary>
        private static void HandleScrollBar()
        {
            if (!_open || _panel == null) return;
            Rectangle p = _panel.GetDimensions().ToRectangle();
            bool overPanel = p.Contains(Main.mouseX, Main.mouseY);
            bool left = Main.mouseLeft;

            // 标题栏按钮 [整理] [存箱] [入包]: hover + 点击都在 update 阶段做。
            // (DoDrawPrefix 阶段 Main.mouseX 是上帧末残留坐标系, 与 UI 逻辑坐标错位, 点击判不中;
            //  update 阶段坐标与 BigBagPanel 拖动同一套, 已实测可靠; mouseLeft 上帧值用本地 prev 判边沿)
            GetButtonRects(out Rectangle bSort, out Rectangle bDep, out Rectangle bTake,
                out Rectangle bStore, out Rectangle bClose);
            bool overSort = bSort.Contains(Main.mouseX, Main.mouseY);
            bool overDep = bDep.Contains(Main.mouseX, Main.mouseY);
            bool overTake = bTake.Contains(Main.mouseX, Main.mouseY);
            bool overStore = bStore.Contains(Main.mouseX, Main.mouseY);
            bool overClose = bClose.Contains(Main.mouseX, Main.mouseY);
            bool btnEdge = left && !_prevBarLeft;
            if (overSort || overDep || overTake || overStore || overClose) Main.LocalPlayer.mouseInterface = true;

            if (btnEdge && overSort)
            {
                BigBag.SortAll(); // 静默执行, 不刷屏
            }
            else if (btnEdge && overDep)
            {
                BigBag.DepositToNearbyChests(); // 静默执行, 不刷屏
            }
            else if (btnEdge && overStore)
            {
                int moved = BigBag.MoveToBigBag();
                if (moved > 0)
                    Main.NewText("已放入大背包 " + moved + " 件", Main.OurFavoriteColor);
                else
                    Main.NewText("大背包已满, 无处可放", Color.Gray);
            }
            else if (btnEdge && overTake)
            {
                int moved = BigBag.MoveToInventory();
                if (moved > 0)
                    Main.NewText("已放回背包 " + moved + " 件 (先并同类堆叠, 再从快捷栏往后)", Main.OurFavoriteColor);
                else
                    Main.NewText("背包已满, 无处可放", Color.Gray);
            }
            else if (btnEdge && overClose)
            {
                Toggle(); // 关闭 (手上物品自动收回大背包, 与快捷键关闭一致)
            }

            GetBarRects(out Rectangle track, out Rectangle thumb, out bool canScroll);

            // 滚轮 (悬停面板时): 滚上 (delta>0) 看更靠前的行
            int wheel = PlayerInput.ScrollWheelDelta / 120;
            if (canScroll && overPanel && wheel != 0)
                SetScrollRow(_scrollRow - wheel);

            if (overPanel || _barDrag) Main.LocalPlayer.mouseInterface = true;

            if (!canScroll)
            {
                _prevBarLeft = left;
                return;
            }

            bool downEdge = left && !_prevBarLeft;

            if (_barDrag)
            {
                if (!left) _barDrag = false;
                else
                {
                    int travel = track.Height - thumb.Height;
                    if (travel > 0)
                    {
                        float t = (Main.mouseY - track.Y - _barGrab) / travel;
                        SetScrollRow((int)Math.Round(t * _maxScrollRow));
                    }
                }
            }
            else if (downEdge && track.Contains(Main.mouseX, Main.mouseY))
            {
                if (thumb.Contains(Main.mouseX, Main.mouseY))
                {
                    _barDrag = true;
                    _barGrab = Main.mouseY - thumb.Y;
                }
                else
                {
                    // 点轨道: 跳到点击位置对应行
                    int travel = track.Height - thumb.Height;
                    if (travel > 0)
                    {
                        float t = (Main.mouseY - track.Y - thumb.Height / 2f) / travel;
                        SetScrollRow((int)Math.Round(t * _maxScrollRow));
                    }
                }
            }

            _prevBarLeft = left;
        }

        private static void SetScrollRow(int row)
        {
            if (row < 0) row = 0;
            if (row > _maxScrollRow) row = _maxScrollRow;
            if (row == _scrollRow) return;
            _scrollRow = row;
            UpdateContentTop();
        }

        public override void Initialize()
        {
            _ui = new UserInterface();
            _ui.SetState(null);
            ExpandItemSlotGlowArrays();
            Build();
        }

        /// <summary>
        /// 反射扩容 ItemSlot 的 4 个辉光数组 (inventoryGlowHue/Time/HueChest/TimeChest, 原版长 58)。
        /// context 0-4 的 Draw 会按 slot 下标访问它们, 大背包 slot≥58 时数组越界 → 绘制中断 (之前只显示 58 格的根因)。
        /// </summary>
        private static void ExpandItemSlotGlowArrays()
        {
            try
            {
                string[] names = { "inventoryGlowHue", "inventoryGlowTime", "inventoryGlowHueChest", "inventoryGlowTimeChest" };
                int len = BigBag.MaxSlots + 64;
                foreach (string n in names)
                {
                    System.Reflection.FieldInfo f = typeof(ItemSlot).GetField(n,
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    if (f == null) continue;
                    Array old = f.GetValue(null) as Array;
                    Array grown;
                    if (old is float[]) grown = new float[len];
                    else grown = new int[len];
                    if (old != null) Array.Copy(old, grown, Math.Min(old.Length, len));
                    f.SetValue(null, grown);
                }
            }
            catch (System.Exception ex)
            {
                PondMod.LogRuntimeError("BigBag.ExpandGlowArrays: " + ex);
            }
        }

        public override void OnEnterWorld()
        {
            BigBag.LoadFromData();
        }

        public override void UpdateUIStatesPostfix(GameTime gameTime)
        {
            if (_ui == null) return;

            try
            {
                if (Main.gameMenu || Main.mapFullscreen || Main.LocalPlayer == null)
                {
                    _open = false;
                    _ui.SetState(null);
                    return;
                }

                // 快捷键可自定义 (设置里按键绑定行); 解析失败回退 F
                Keys hotkey;
                string keyName = Setting.data != null ? Setting.data.BigBagKey : null;
                if (string.IsNullOrEmpty(keyName) || !Enum.TryParse(keyName, true, out hotkey))
                    hotkey = Keys.F;
                bool f = Main.keyState.IsKeyDown(hotkey);
                if (f && !_prevF && !Main.drawingPlayerChat && !Main.editChest && !Main.editSign)
                    Toggle();
                _prevF = f;

                if (_open)
                {
                    // 滚轮/滚动条在 _ui.Update 之前: 本帧绘制用滚动后的布局
                    HandleScrollBar();

                    _ui.SetState(_state);
                    _ui.Update(gameTime);
                }
                else
                {
                    _ui.SetState(null);
                }
            }
            catch (System.Exception ex)
            {
                PondMod.LogRuntimeError("BigBagUI.Update: " + ex);
            }
        }

        /// <summary>
        /// 点击交互必须放在 DoDraw 阶段 (与原版 Main.DrawInventory 同帧信号)。
        /// 教训: UpdateUIStates 在 Main.DoUpdate 中先于 DoUpdate_HandleInput (PlayerInput 更新 mouseLeft),
        /// 且上一帧 DoDraw 尾部已把 mouseLeftRelease 设为 !mouseLeft(上帧), 于是 update 阶段读到的
        /// mouseLeft(上帧) 与 mouseLeftRelease(=!上帧) 恒互反, "mouseLeft && mouseLeftRelease" 恒 false —— 交互完全无效。
        /// DoDrawPrefix 时: mouseLeft = 本帧值 (HandleInput 已跑), mouseLeftRelease = !上帧 —— 恰为按下沿, 与原版一致。
        /// </summary>
        public override void DoDrawPrefix(GameTime gameTime)
        {
            if (!_open || _slots == null) return;
            try
            {
                // (按钮点击已移到 update 阶段 HandleScrollBar —— 本阶段 mouseX 坐标系不可靠)
                for (int i = 0; i < _slots.Count; i++)
                {
                    BigBagSlot s = _slots[i];
                    if (s.IsMouseHovering && IsSlotVisible(i))
                    {
                        s.HandleClick();
                        break;
                    }
                }
            }
            catch (System.Exception ex)
            {
                PondMod.LogRuntimeError("BigBagUI.Click: " + ex);
            }
        }

        private static void Toggle()
        {
            _open = !_open;
            if (_open)
            {
                // 设置里改了每排列数, 或屏幕尺寸/缩放变化 → 重建布局
                if (_builtCols != Utils.Clamp(Setting.data.BigBagColumns, 5, 20)
                    || _builtScreenH != (int)UiH) Build();
                // 用户要求: F 打开大背包时同时打开原版背包 (方便直接拖放/制作); 关闭时不动, 用 ESC 自行关
                Main.playerInventory = true;
            }
            else
            {
                _barDrag = false;
                ReturnMouseItem();
            }
        }

        /// <summary>关闭界面时手上的物品: 优先收回大背包, 不行则掉落在脚下</summary>
        private static void ReturnMouseItem()
        {
            if (Main.mouseItem == null || Main.mouseItem.type <= 0 || Main.mouseItem.stack <= 0) return;
            Player p = Main.LocalPlayer;
            if (p == null) return;
            if (!BigBag.TryAdd(Main.mouseItem))
                p.QuickSpawnItem(p.GetItemSource_Misc(0), Main.mouseItem);
            Main.mouseItem.TurnToAir();
            BigBag.SaveToData();
        }

        public override void SetupDrawInterfaceLayersPostfix(List<GameInterfaceLayer> gameInterfaceLayers)
        {
            int index = gameInterfaceLayers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
            if (index == -1)
            {
                int inv = gameInterfaceLayers.FindIndex(l => l.Name == "Vanilla: Inventory");
                index = inv >= 0 ? inv + 1 : -1;
            }
            if (index == -1) return;

            gameInterfaceLayers.Insert(index, new LegacyGameInterfaceLayer(
                "ImproveGameLite: BigBag",
                () =>
                {
                    // 保险丝: 大背包绘制异常时中断不了后续层 (否则 vanilla "Vanilla: Cursor" 光标层不执行, 指针消失)
                    try
                    {
                        if (_open && _ui != null)
                            _ui.Draw(Main.spriteBatch, Main.gameTimeCache);
                    }
                    catch (System.Exception ex)
                    {
                        PondMod.LogRuntimeError("BigBagUI.Draw: " + ex);
                    }
                    return true;
                },
                InterfaceScaleType.UI));
        }
    }

    /// <summary>
    /// 大背包面板: 按住标题栏可拖动位置。
    /// 点击边沿在 update 阶段读不准 (mouseLeft 更新晚于 UpdateUIStates), 用本地 prev 自判边沿。
    /// </summary>
    internal class BigBagPanel : UIPanel
    {
        private bool _dragging;
        private bool _prevLeft;
        private Vector2 _grabOffset;

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            try
            {
                // 自绘滚动条: 轨道 + 滑块 (交互在 BigBagUI.HandleScrollBar)。
                // 注意: 无需滚动时只跳过滚动条, 按钮必须照画 (之前提前 return 导致按钮全消失)
                BigBagUI.GetBarRects(out Rectangle track, out Rectangle thumb, out bool canScroll);
                if (canScroll)
                {
                    spriteBatch.Draw(TextureAssets.MagicPixel.Value, track, Color.Black * 0.45f);
                    Color c = Main.mouseLeft && thumb.Contains(Main.mouseX, Main.mouseY)
                        ? Main.OurFavoriteColor : Color.White * 0.85f;
                    spriteBatch.Draw(TextureAssets.MagicPixel.Value, thumb, c);
                }

                // 标题栏按钮 [X] [入包] [入仓] [存箱] [整理]
                BigBagUI.GetButtonRects(out Rectangle bSort, out Rectangle bDep, out Rectangle bTake,
                    out Rectangle bStore, out Rectangle bClose);
                DrawButton(spriteBatch, bSort, "整理");
                DrawButton(spriteBatch, bDep, "存箱");
                DrawButton(spriteBatch, bStore, "入仓");
                DrawButton(spriteBatch, bTake, "入包");
                DrawButton(spriteBatch, bClose, "X", Color.OrangeRed);
            }
            catch (System.Exception ex)
            {
                PondMod.LogRuntimeError("BigBagPanel.Bar: " + ex);
            }
        }

        /// <summary>自绘小按钮 (悬停高亮)</summary>
        private static void DrawButton(SpriteBatch sb, Rectangle r, string label, Color? hoverCol = null)
        {
            if (r.IsEmpty) return;
            bool hover = r.Contains(Main.mouseX, Main.mouseY);
            Color hc = hoverCol ?? Main.OurFavoriteColor;
            sb.Draw(TextureAssets.MagicPixel.Value, r, hover ? hc * 0.5f : Color.Black * 0.55f);
            Color bc = hover ? hc : Color.White * 0.55f;
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Y, r.Width, 1), bc);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), bc);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.X, r.Y, 1, r.Height), bc);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(r.Right - 1, r.Y, 1, r.Height), bc);
            Vector2 sz = Utils.DrawBorderStringMeasured(sb, label, new Vector2(0f, -999f), Color.White, 0.8f);
            Utils.DrawBorderString(sb, label,
                new Vector2(r.X + (r.Width - sz.X) / 2f, r.Y + (r.Height - sz.Y) / 2f), Color.White, 0.8f);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            bool left = Main.mouseLeft;
            try
            {
                Rectangle dims = GetDimensions().ToRectangle();
                bool overTitle = dims.Contains(Main.mouseX, Main.mouseY) && Main.mouseY < dims.Top + 34;
                if (overTitle)
                {
                    // 标题栏上的 [X] [入包] [入仓] [存箱] [整理] 按钮不吃拖动 (那里是点击区)
                    BigBagUI.GetButtonRects(out Rectangle bSort, out Rectangle bDep, out Rectangle bTake,
                        out Rectangle bStore, out Rectangle bClose);
                    if (bSort.Contains(Main.mouseX, Main.mouseY) || bDep.Contains(Main.mouseX, Main.mouseY)
                        || bTake.Contains(Main.mouseX, Main.mouseY) || bStore.Contains(Main.mouseX, Main.mouseY)
                        || bClose.Contains(Main.mouseX, Main.mouseY))
                        overTitle = false;
                }

                if (left && !_prevLeft && overTitle)
                {
                    _dragging = true;
                    _grabOffset = new Vector2(Main.mouseX - dims.X, Main.mouseY - dims.Y);
                }

                if (_dragging)
                {
                    if (!left) _dragging = false;
                    else
                    {
                        // 转绝对定位后跟随鼠标
                        HAlign = 0f;
                        VAlign = 0f;
                        Left.Set(Main.mouseX - _grabOffset.X, 0f);
                        Top.Set(Main.mouseY - _grabOffset.Y, 0f);
                        Main.LocalPlayer.mouseInterface = true;
                    }
                }
            }
            catch (System.Exception ex)
            {
                _dragging = false;
                PondMod.LogRuntimeError("BigBagPanel.Drag: " + ex);
            }

            _prevLeft = left;
        }
    }

    /// <summary>
    /// 单个大背包格: 原版 ItemSlot 绘制, context 用箱子格 (ChestItem, 无 hotbar 数字/钱包联动, 交互与背包一致)。
    /// 点击在 HandleClick 中由 BigBagUI.DoDrawPrefix 调用 (按下沿帧, 与原版 DrawInventory 同构)。
    /// tooltip 只写 Main.hoverItemName (不写 Main.HoverItem), 避免 tooltipSlot 非原版背包格引发 MouseText 层异常。
    /// </summary>
    internal class BigBagSlot : UIElement
    {
        private readonly int _slot;

        public BigBagSlot(int slot)
        {
            _slot = slot;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!IsMouseHovering || !BigBagUI.IsSlotVisible(_slot)) return;

            Player p = Main.LocalPlayer;
            if (p != null) p.mouseInterface = true;

            Item item = BigBag.Inv[_slot];
            if (item != null && !item.IsAir)
                Main.hoverItemName = item.Name + (item.stack > 1 ? " (" + item.stack + ")" : "");
        }

        /// <summary>由 BigBagUI.DoDrawPrefix 在按下沿帧调用; 时序与原版背包点击一致</summary>
        public void HandleClick()
        {
            if (Main.mouseLeft && Main.mouseLeftRelease)
            {
                ItemSlot.LeftClick(BigBag.Inv, BigBagUI.Ctx, _slot);
                // 消费本次点击 (原版 DrawInventory 同款手法), 防止同帧点击穿透到重叠的原版背包格
                Main.mouseLeftRelease = false;
                BigBag.SaveToData();
            }
            else if (Main.mouseRight && Main.mouseRightRelease)
            {
                ItemSlot.RightClick(BigBag.Inv, BigBagUI.Ctx, _slot);
                Main.mouseRightRelease = false;
                BigBag.SaveToData();
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            if (!BigBagUI.IsSlotVisible(_slot)) return; // 视口外的行不画 (面板无裁剪)
            // 每格独立保险丝: 单格绘制异常只留该格空白, 不再连累其余 199 格 (之前整层一个 try, 一格崩全没)
            // 异常细节写 patch-errors.txt 用于定位 (slot + 物品 id)
            try
            {
                // 原版背包不受世界光照, 固定白光 (用玩家处光照会在地下把物品画黑)
                ItemSlot.Draw(spriteBatch, BigBag.Inv, BigBagUI.Ctx, _slot, GetDimensions().Position(), Color.White);
            }
            catch (System.Exception ex)
            {
                Item it = BigBag.Inv != null && _slot < BigBag.Inv.Length ? BigBag.Inv[_slot] : null;
                PondMod.LogRuntimeError("BigBag.Draw slot=" + _slot + " type=" + (it?.type ?? -1) + ": " + ex);
            }
        }
    }

    /// <summary>拾取拦截: 背包装不下的剩余直接进大背包</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.GetItem))]
    internal static class Patch_BigBagPickup
    {
        private static void Postfix(ref Item __result)
        {
            if (__result == null || __result.type <= 0 || __result.stack <= 0) return;
            if (BigBag.TryAdd(__result))
            {
                __result.TurnToAir();
                BigBag.SaveToData();
            }
        }
    }
}

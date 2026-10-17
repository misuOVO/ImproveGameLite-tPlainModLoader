using HarmonyLib;
using Microsoft.Xna.Framework;
using tContentPatch;
using Terraria;
using Terraria.ID;

namespace ImproveGameLite
{
    /// <summary>
    /// 多重钓鱼 (挂 PatchPlayer.UpdatePrefix + ItemCheck_PullFishingBobbers postfix):
    /// - 抛多线: 原版规则是"在场浮标 >= 1 时挥竿 = 收线, 不能再抛" (ItemCheck_TryStartUse 内
    ///   ItemCheck_PullFishingBobbers 返回 false 阻止使用)。放行必须用 postfix 改 __result ——
    ///   原版方法内部**先执行咬钩收货检查** (ConsumeBait → PullBobber), 若用 prefix 短路跳过,
    ///   线未抛满期间挥竿永远只抛不收, 咬钩的鱼一条都拉不上来 (实测"有饵料没鱼"根因);
    ///   postfix 只在原版跑完后把返回值改为 true (未满线), 收货与抛线两不误。
    ///   一咬全咬复制挪到 UpdatePrefix (玩家 Update 开头): 自动抛满是每帧挥竿, 收货检查跑在
    ///   原 UpdatePostfix 之前, 必须先复制后收货, 否则只收一条。
    /// - 一咬全咬: 任一浮标咬钩 (ai[1] &lt; 0 且 localAI[1] != 0, 即已 roll 出渔获) → 把咬钩三元组
    ///   ai[1] (拉扯倒计时) + localAI[1] (渔获类型) + localAI[2] (鱼饵类型) 复制给其余浮标,
    ///   收线时全部出货 (同一渔获复制 N 份)
    /// </summary>
    internal class MultiFishFeature : PatchPlayer
    {
        /// <summary>目标线数 (配置 clamp 到 1~1000), 抛多线/一键抛满线共用</summary>
        internal static int WantLines(Setting.Data d)
        {
            int want = d.FishLineCount < 1 ? 1 : (d.FishLineCount > 1000 ? 1000 : d.FishLineCount);
            return want;
        }

        /// <summary>场上该玩家的浮标数</summary>
        internal static int BobberCount(Player p)
        {
            int count = 0;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile pr = Main.projectile[i];
                if (pr.active && pr.bobber && pr.owner == p.whoAmI) count++;
            }
            return count;
        }

        public override void UpdatePrefix(Player This, int playerI)
        {
            var d = Setting.data;
            if (!d.MultiFish) return;
            if (Main.gameMenu || playerI != Main.myPlayer || This.dead) return;

            Projectile bitten = null;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.bobber && p.owner == This.whoAmI && Bitten(p))
                {
                    bitten = p;
                    break;
                }
            }
            if (bitten == null) return;

            // 给每条浮标独立的完整咬钩窗口 (照原版 SetFishingCheckResults 参数: rand(-240,-90) - 渔力)。
            // 不能复制 bitten 当帧的 ai[1]: 咬钩倒计时每帧 += rand(1,5), 复制当帧值会把所有浮标进度
            // 每帧强行拉齐 → 同一时刻集体到期脱钩 (localAI[1] 被清, 鱼全跑了), 线一多收线前就跑光
            // (实测"10 条以上咬钩收不到东西"根因)。独立窗口后各条脱钩时刻分散, 挥竿能收到。
            // 只发给"在钓鱼状态" (ai[0]==0, 未被收线/未飞回) 且尚未咬钩 (ai[1]>=0, localAI[1]==0) 的浮标,
            // 已咬钩的保留各自窗口不重复覆盖。
            float level = This.GetFishingConditions().FinalFishingLevel;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.bobber && p.owner == This.whoAmI
                    && p.ai[0] == 0f && p.ai[1] >= 0f && p.localAI[1] == 0f)
                {
                    p.ai[1] = Main.rand.Next(-240, -90) - level;
                    p.localAI[1] = bitten.localAI[1];
                    p.localAI[2] = bitten.localAI[2];
                    p.netUpdate = true;
                }
            }
        }

        /// <summary>咬钩判定 (与原版 PullFishingBobbers 的收货条件一致): 已 roll 出渔获的咬钩态</summary>
        private static bool Bitten(Projectile p) => p.ai[1] < 0f && p.localAI[1] != 0f;
    }

    /// <summary>
    /// 抛多线放行 (postfix, 不短路): 原版 PullFishingBobbers 内部先做咬钩收货检查, 必须让它完整执行;
    /// 只在结果为 false (有浮标在场) 且线数未满时改写为 true, 让 ItemCheck_TryStartUse 继续
    /// StartActualUse 抛出新浮标。达标后返回值原样, 挥竿 = 原版收线。
    /// </summary>
    [HarmonyPatch(typeof(Player), "ItemCheck_PullFishingBobbers")]
    internal static class Patch_MultiFishCast
    {
        private static void Postfix(Player __instance, Item sItem, ref bool __result)
        {
            var d = Setting.data;
            if (d == null || (!d.MultiFish && !d.AutoCastLine)) return;
            if (sItem == null || sItem.fishingPole <= 0) return;
            if (__result) return; // 无浮标在场: 原版本来就允许抛

            int count = MultiFishFeature.BobberCount(__instance);
            if (count < MultiFishFeature.WantLines(d))
                __result = true; // 未满线: 放行抛新浮标 (收货检查已由原版完整执行)
        }
    }

    /// <summary>
    /// 一键抛满线 (直接创建浮标, 与挥竿动画链彻底解耦):
    /// 1.4.5 模拟挥竿的两条路都踩了坑 (清动画 → 抛出条件 anim>0 恒假; 等动画 → 一次一竿太慢),
    /// 且"按住使用键"与原版"挥竿后等 itemTime 归零才抛"的时序难以稳定复现。
    /// 现改为在 Player.Update 开头按原版 ItemCheck_Shoot 的抛出参数直接 NewProjectile 浮标:
    /// 出点 = MountedCenter, 方向 = 鼠标方向归一化 × 鱼竿 shootSpeed, 一次性补齐到上限,
    /// 配一次挥竿动画 + 挥竿音效。之后收线/继续抛全部走原版 ItemCheck, 互不干扰。
    /// </summary>
    internal class AutoCastLineFeature : PatchPlayer
    {
        public override void UpdatePrefix(Player This, int playerI)
        {
            var d = Setting.data;
            if (d == null || !d.AutoCastLine) return;
            if (Main.gameMenu || playerI != Main.myPlayer || This.dead) return;
            if (Main.drawingPlayerChat || Main.editChest || Main.editSign
                || Main.inFancyUI || Main.mapFullscreen) return;

            Item held = This.inventory[This.selectedItem];
            if (held == null || held.fishingPole <= 0) return;

            int want = MultiFishFeature.WantLines(d);
            int count = MultiFishFeature.BobberCount(This);
            if (count >= want) return; // 已满

            // 鼠标悬停原版 UI (背包格/按钮等) 时不自动抛, 避免整理物品时甩线
            if (This.mouseInterface) return;

            int bobberType = This.overrideFishingBobber > -1 ? This.overrideFishingBobber : held.shoot;
            if (bobberType <= 0) return; // 弹幕表异常, 放弃

            // 抛出参数抄自 ItemCheck_Shoot 通用出口: 出点玩家中心, 速度 = 鼠标方向 × shootSpeed
            Vector2 spawn = This.MountedCenter;
            Vector2 dir = Main.MouseWorld - spawn;
            if (dir == Vector2.Zero) dir = new Vector2(This.direction, 0f);
            dir.Normalize();
            float speed = held.shootSpeed > 0f ? held.shootSpeed : 11f;

            Terraria.Audio.SoundEngine.PlaySound(SoundID.Item1, This.position);

            int toCast = want - count;
            for (int k = 0; k < toCast; k++)
            {
                int idx = Projectile.NewProjectile(
                    This.GetProjectileSource_Item(held),
                    spawn.X, spawn.Y, dir.X * speed, dir.Y * speed,
                    bobberType, 0, 0f, This.whoAmI);
                if (idx >= 0 && idx < Main.maxProjectiles)
                {
                    Main.projectile[idx].noDropItem = true;
                    Main.projectile[idx].netUpdate2 = true;
                }
            }

            // 一次挥竿视觉: 置动画即可, itemTime > 0 保证原版不会同帧再抛自己的弹幕
            This.itemAnimation = This.itemAnimationMax = held.useAnimation;
            This.itemTime = held.useTime;
        }
    }
}

using ExpansionKele.Content.Audio;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Projectiles.MeleeProj
{
    /// <summary>
    /// 气刃居合斩的能量剑弧光。
    /// <para>三色剑光：<c>#A03030</c>（深红，后部）→ <c>#C43B36</c>（红，中部）→ <c>#D8D9CD</c>（白，刃口）。</para>
    /// <para>挥砍轨迹、碰撞锥与粒子全部来自 <see cref="EnergySwordProjectile"/>，这里只负责配色与缩放。</para>
    /// </summary>
    public class IaiSpiritBladeSlash : EnergySwordProjectile
    {
        /// <summary>直接用能量剑基类的原始贴图；染色由下面三个颜色钩子完成。</summary>
        public override string Texture => "ExpansionKele/Content/Projectiles/MeleeProj/EnergySwordProjectile";

        protected override float TextureScaleMultiplier => 1.3f;

        protected override Color backDarkColor => new Color(0xA0, 0x30, 0x30);

        protected override Color middleMediumColor => new Color(0xC4, 0x3B, 0x36);

        protected override Color frontLightColor => new Color(0xD8, 0xD9, 0xCD);

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 基类负责粒子与击退方向，这里只补一声命中音。
            base.OnHitNPC(target, hit, damageDone);
            SoundEngine.PlaySound(ExpansionKeleSounds.IaiBaseHit, target.Center);
        }
    }
}

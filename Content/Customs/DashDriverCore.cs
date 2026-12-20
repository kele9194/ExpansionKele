using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace ExpansionKele.Content.Customs
{
    /// <summary>
    /// 冲刺的纯计算核：速度包络、转向速率、朝鼠标对齐。
    /// <para/>
    /// 状态与同步不在这里 —— 计时存在驱动弹幕的 <c>ai</c> 上，
    /// 速度由 <see cref="DashPlayer.PreUpdateMovement"/> 写入（当帧生效，
    /// 因为它在走路/重力计算之后、<c>position += velocity</c> 之前）。
    /// </summary>
    public static class DashDriverCore
    {
        /// <summary>速度包络：<c>Lerp(min, max, |sin(πp)|^k)</c>。</summary>
        public static float ComputeSpeed(DashPlayer.DashSettings settings, float progress)
        {
            float wave = (float)Math.Pow(Math.Abs(Math.Sin(MathHelper.Pi * progress)), settings.SpeedCurvePower);
            return MathHelper.Lerp(settings.MinSpeed, settings.MaxSpeed, wave);
        }

        /// <summary>本帧最大转向弧度：<c>TurnStrength × p^TurnCurvePower</c>。</summary>
        public static float ComputeTurn(DashPlayer.DashSettings settings, float progress)
        {
            return settings.TurnStrength * (float)Math.Pow(progress, settings.TurnCurvePower);
        }

        /// <summary>
        /// 把方向转向鼠标。<paramref name="maxTurn"/> 为 0 时直接对齐（蓄力阶段），
        /// 否则按上限渐近（冲刺阶段的弱制导）。
        /// </summary>
        public static Vector2 SteerToMouse(Player player, Vector2 direction, float maxTurn)
        {
            Vector2 toMouse = Main.MouseWorld - player.MountedCenter;
            if (toMouse == Vector2.Zero)
            {
                return direction;
            }
            if (maxTurn <= 0f)
            {
                return toMouse.SafeNormalize(direction);
            }
            return direction.ToRotation().AngleTowards(toMouse.ToRotation(), maxTurn).ToRotationVector2();
        }
    }
}

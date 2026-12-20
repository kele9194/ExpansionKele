using System.IO;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ExpansionKele.Content.Customs
{
    /// <summary>
    /// ModPlayer 版的「标 <see cref="SyncAttribute"/> 即同步」。
    /// <para>与 <see cref="AutoSyncProjectile"/> / <see cref="AutoSyncNPC"/> / <see cref="AutoSyncItem"/> 共用
    /// <see cref="NetSerializer"/>，但那三者都是 GlobalType，覆盖不到玩家状态。玩家的跨端同步在 TML 里只能
    /// 自己覆写三件套（见 <c>ModPlayer.cs:164 / 178 / 188</c> 的文档）：</para>
    /// <list type="bullet">
    /// <item><see cref="CopyClientState"/> —— 每帧被 <c>Player.clientClone()</c> 调用，把状态写进快照。</item>
    /// <item><see cref="SendClientChanges"/> —— 与快照比较，<b>变了才发</b>，否则每帧发等于自杀式占带宽。</item>
    /// <item><see cref="SyncPlayer"/> —— 进服 / 新玩家加入时的全量同步。</item>
    /// </list>
    /// <para>包格式（首字节 <see cref="PacketMagic"/>，由 <see cref="ExpansionKele.HandlePacket"/> 分流）：
    /// <c>byte whoAmI | ushort Index | ushort 长度 | 字段</c>。带长度是为了服务端能原样转发，
    /// 而不依赖「地址后面的流已到末尾」这种在 TCP 上不成立的假设。</para>
    /// </summary>
    public abstract class AutoSyncPlayer : ModPlayer
    {
        /// <summary>玩家状态包的首字节。需避开 <see cref="DeathOfPlaceSystem.MessageType"/>（当前 0 与 1）。</summary>
        internal const byte PacketMagic = 200;

        /// <summary>
        /// <c>Player.modPlayers</c> 的反射句柄。
        /// <para>它在不同 TML 版本里可能是 public 也可能是 internal，直接访问有编译失败风险；
        /// 反射一次并缓存字段，逻辑不变且两边都能编过。</para>
        /// </summary>
        private static readonly FieldInfo ModPlayersField = typeof(Player).GetField(
            "modPlayers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <inheritdoc/>
        public override void CopyClientState(ModPlayer targetCopy)
        {
            if (targetCopy is AutoSyncPlayer snapshot && snapshot.GetType() == GetType())
                NetSerializer.Copy(this, snapshot);
        }

        /// <inheritdoc/>
        public override void SendClientChanges(ModPlayer clientPlayer)
        {
            if (clientPlayer is AutoSyncPlayer snapshot
                && snapshot.GetType() == GetType()
                && !NetSerializer.AreEqual(this, snapshot))
            {
                // 客户端 → 服务端；服务端在 HandlePacket 里转发给其他人。
                SendState();
            }
        }

        /// <inheritdoc/>
        public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
        {
            // 客户端只负责发自己；服务端负责把自己保存的那份广播给新来的客户端。
            if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI != Main.myPlayer)
                return;

            SendState(toWho, fromWho);
        }

        /// <summary>把本实例的全部同步字段打成 1 个包。</summary>
        /// <param name="toWho">接收方；-1 表示按当前网络模式默认。</param>
        /// <param name="fromWho">要排除的接收方；-1 表示不排除。</param>
        private void SendState(int toWho = -1, int fromWho = -1)
        {
            byte[] payload;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer))
            {
                NetSerializer.Write(this, writer);
                writer.Flush();
                payload = buffer.ToArray();
            }

            ModPacket packet = Mod.GetPacket();
            packet.Write(PacketMagic);
            packet.Write((byte)Player.whoAmI);
            packet.Write((ushort)Index);
            packet.Write((ushort)payload.Length);
            packet.Write(payload);
            packet.Send(toWho, fromWho);
        }

        /// <summary>由 <see cref="ExpansionKele.HandlePacket"/> 在读到 <see cref="PacketMagic"/> 后调用。</summary>
        /// <param name="whoAmI">发送者索引；服务端转发时仍是原始发送者。</param>
        /// <param name="reader">已经读过首字节的包体。</param>
        internal static void HandlePacket(int whoAmI, BinaryReader reader)
        {
            // 自己的状态以本地为准：服务端回声里可能是 0，会把真实值冲掉。
            if (Main.netMode == NetmodeID.MultiplayerClient && whoAmI == Main.myPlayer)
                return;

            if (whoAmI < 0 || whoAmI >= Main.maxPlayers)
                return;

            ushort index = reader.ReadUInt16();
            ushort length = reader.ReadUInt16();
            byte[] payload = reader.ReadBytes(length);
            if (payload.Length != length)
                return;

            Player player = Main.player[whoAmI];
            if (ModPlayersField?.GetValue(player) is not ModPlayer[] states
                || index >= states.Length
                || states[index] is not AutoSyncPlayer state)
            {
                return;
            }

            using (var body = new MemoryStream(payload))
            using (var bodyReader = new BinaryReader(body))
            {
                NetSerializer.Read(state, bodyReader);
            }

            // 服务端：把原样字节转发给其他客户端（排除发送者本人）。
            if (Main.netMode == NetmodeID.Server)
            {
                ModPacket relay = ModLoader.GetMod("ExpansionKele").GetPacket();
                relay.Write(PacketMagic);
                relay.Write((byte)whoAmI);
                relay.Write(index);
                relay.Write(length);
                relay.Write(payload);
                relay.Send(-1, whoAmI);
            }
        }
    }
}

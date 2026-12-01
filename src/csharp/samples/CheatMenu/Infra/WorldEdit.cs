using System;
using System.Numerics;
using Il2CppMicrosoft.Xna.Framework.Graphics;
using Terraria;
using SpriteBatch = Il2CppMicrosoft.Xna.Framework.Graphics.SpriteBatch;
using XnaVector2 = Il2CppMicrosoft.Xna.Framework.Vector2;
using Matrix = Il2CppMicrosoft.Xna.Framework.Matrix;

namespace CheatMenu.Infra;

internal static class WorldEdit
{
    public static XnaVector2 AimWorldPos() => WorldDraw.TouchWorldPos();

    public static XnaVector2 AimTilePos() => WorldDraw.TouchTilePos();

    public static bool IsWorldHeld() => WorldDraw.IsWorldHeld();

    public static XnaVector2 WorldToScreen(XnaVector2 world) => WorldDraw.WorldToScreenWorld(world);

    public static Vector2 WorldToScreen(Vector2 world) => WorldDraw.WorldToScreenWorld(world);

    public static bool InWorld(int x, int y) => WorldDraw.InWorld(x, y);

    public static Tile TileAt(int x, int y) => Main.tile[x, y];

    public static void SendTileManipulation(int op, int x, int y, int data = 0, int data2 = 0)
    {
        if (Main.netMode != 1) return;
        NetMessage.SendData(17, -1, -1, null, op, (float)x, (float)y, (float)data, data2, 0, 0);
    }

    public static void SendFakeInventorySlot(int slot, int itemId, int stack = 1, int prefix = 0)
    {
        if (Main.netMode != 1) return;
        var packet = new RawPacket();
        packet.Packet(5, w =>
        {
            w.Write((byte)slot);
            w.Write((short)stack);
            w.Write((byte)prefix);
            w.Write((short)itemId);
        });
        packet.Send();
    }

    public static void ResetInventorySlot(int slot)
    {
        if (Main.netMode != 1) return;
        var self = Game.LocalPlayer;
        var item = self?.inventory[slot];
        if (item is null) return;
        SendFakeInventorySlot(slot, item.type, item.stack, item.prefix);
    }

    public static bool BeginWorldBatch(SpriteBatch batch, SamplerState sampler = null)
    {
        if (batch is null || batch._beginCalled) return false;
        try
        {
            batch.Begin(SpriteSortMode.Deferred, null, sampler, null, null, null,
                new Il2CppSystem.Nullable<Matrix>(), true);
            return true;
        }
        catch (Exception e)
        {
            var text = e.GetType().Name + ": " + e.Message;
            for (var inner = e.InnerException; inner is not null; inner = inner.InnerException)
                text += " <- " + inner.GetType().Name + ": " + inner.Message;
            CheatMenuMod.Log?.Warn("[copypaste] Begin(单位矩阵) 异常：" + text);
            return false;
        }
    }

    public static void EndWorldBatch(SpriteBatch batch)
    {
        if (batch is null) return;
        try { batch.End(); }
        catch { }
    }
}

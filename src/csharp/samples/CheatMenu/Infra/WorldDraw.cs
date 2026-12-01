using System;
using System.Numerics;
using Pylon.ModLoader.ImGuiHost;
using Pylon.NaviteAPI.ImGui;
using Terraria;
using XnaVector2 = Il2CppMicrosoft.Xna.Framework.Vector2;

namespace CheatMenu.Infra;

internal static class WorldDraw
{
    public static bool IsFullscreenMap => Main.mapFullscreen;

    public static bool IsWorldHeld()
    {
        if (Main.gameMenu) return false;
        return Main.mouseLeft || Main.worldMouseLeft;
    }

    public static bool InWorld(int x, int y) =>
        x >= 0 && y >= 0 && x < Main.maxTilesX && y < Main.maxTilesY;

    public static XnaVector2 WorldToScreenWorld(XnaVector2 world) =>
        XNAUnityRunner.AdjustWorldForRealScreen(world);

    public static Vector2 WorldToScreenWorld(Vector2 world)
    {
        var p = XNAUnityRunner.AdjustWorldForRealScreen(new XnaVector2(world.X, world.Y));
        return new Vector2(p.X, p.Y);
    }

    public static XnaVector2 TouchWorldPos()
    {
        var io = ImGui.GetIO();
        var mouse = io.MousePos;
        var display = io.DisplaySize;
        var origin = Main.screenPosition;
        var sx = display.X > 0f && Main.screenWidth > 0 ? Main.screenWidth / display.X : 1f;
        var sy = display.Y > 0f && Main.screenHeight > 0 ? Main.screenHeight / display.Y : 1f;
        return new XnaVector2(origin.X + mouse.X * sx, origin.Y + mouse.Y * sy);
    }

    public static XnaVector2 TouchTilePos()
    {
        var w = TouchWorldPos();
        return new XnaVector2(MathF.Floor(w.X / 16f), MathF.Floor(w.Y / 16f));
    }

    public static Vector2 WorldToScreenFullscreenMap(Vector2 worldPx)
    {
        var scale = Main.mapFullscreenScale;
        if (scale <= 0f) return default;
        var pos = Main.mapFullscreenPos;
        var display = ImGui.GetIO().DisplaySize;
        return new Vector2(
            (worldPx.X / 16f - pos.X) * scale + display.X * 0.5f,
            (worldPx.Y / 16f - pos.Y) * scale + display.Y * 0.5f);
    }

    public static Vector2 ScreenToWorldFullscreenMap(Vector2 screen)
    {
        var scale = Main.mapFullscreenScale;
        if (scale <= 0f) return default;
        var pos = Main.mapFullscreenPos;
        var display = ImGui.GetIO().DisplaySize;
        return new Vector2(
            ((screen.X - display.X * 0.5f) / scale + pos.X) * 16f,
            ((screen.Y - display.Y * 0.5f) / scale + pos.Y) * 16f);
    }

    public static Vector2 TouchMapTilePos()
    {
        var m = ImGui.GetIO().MousePos;
        var w = ScreenToWorldFullscreenMap(new Vector2(m.X, m.Y));
        return new Vector2(MathF.Floor(w.X / 16f), MathF.Floor(w.Y / 16f));
    }

    public static Vector2 WorldToScreenDynamic(Vector2 world) =>
        IsFullscreenMap ? WorldToScreenFullscreenMap(world) : WorldToScreenWorld(world);

    public static uint ColorU32(byte r, byte g, byte b, byte a) =>
        (uint)r | ((uint)g << 8) | ((uint)b << 16) | ((uint)a << 24);

    public static readonly uint PreviewRed = ColorU32(255, 0, 0, 130);
    public static readonly uint PreviewRedMap = ColorU32(255, 0, 0, 140);
    public static readonly uint SelectFill = ColorU32(255, 0, 0, 50);
    public static readonly uint SelectStroke = ColorU32(255, 0, 0, 220);
    public static readonly uint CopiedStroke = ColorU32(50, 255, 50, 220);
    public static readonly uint PasteStroke = ColorU32(255, 255, 0, 240);

    public static void FillTileRect(ImDrawListPtr dl, int x1, int y1, int x2, int y2, uint col)
    {
        if (x2 < x1 || y2 < y1) return;
        var a = WorldToScreenDynamic(new Vector2(x1 * 16f, y1 * 16f));
        var b = WorldToScreenDynamic(new Vector2((x2 + 1) * 16f, (y2 + 1) * 16f));
        dl.AddRectFilled(a, b, col);
    }

    public static void StrokeTileRect(ImDrawListPtr dl, int x1, int y1, int x2, int y2, uint col, float thickness = 2f)
    {
        if (x2 < x1 || y2 < y1) return;
        var a = WorldToScreenDynamic(new Vector2(x1 * 16f, y1 * 16f));
        var b = WorldToScreenDynamic(new Vector2((x2 + 1) * 16f, (y2 + 1) * 16f));
        dl.AddRect(a, b, col, 0f, 0, thickness);
    }

    public static void TileRect(ImDrawListPtr dl, int x1, int y1, int x2, int y2, uint fill, uint stroke, float thickness = 2f)
    {
        FillTileRect(dl, x1, y1, x2, y2, fill);
        StrokeTileRect(dl, x1, y1, x2, y2, stroke, thickness);
    }

    public static void FillTile(ImDrawListPtr dl, int tx, int ty, uint col) =>
        FillTileRect(dl, tx, ty, tx, ty, col);

    public static void FillCircleWorld(ImDrawListPtr dl, float worldX, float worldY, float offsetWorldPx, uint col, int segments)
    {
        var a = WorldToScreenWorld(new Vector2(worldX, worldY));
        var b = WorldToScreenWorld(new Vector2(worldX + offsetWorldPx, worldY));
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var radius = MathF.Sqrt(dx * dx + dy * dy);
        if (radius <= 0f) return;
        dl.AddCircleFilled(a, radius, col, segments);
    }

    public static void FillCircleMap(ImDrawListPtr dl, float worldX, float worldY, float offsetWorldPx, uint col, int segments)
    {
        var a = WorldToScreenFullscreenMap(new Vector2(worldX, worldY));
        var b = WorldToScreenFullscreenMap(new Vector2(worldX + offsetWorldPx, worldY));
        var radius = MathF.Abs(b.X - a.X) * 0.5f;
        if (radius <= 0f) return;
        dl.AddCircleFilled(a, radius, col, segments);
    }

    public static void FillCircle(ImDrawListPtr dl, float worldX, float worldY, float offsetWorldPx, uint col, int segments)
    {
        if (IsFullscreenMap) FillCircleMap(dl, worldX, worldY, offsetWorldPx, col, segments);
        else FillCircleWorld(dl, worldX, worldY, offsetWorldPx, col, segments);
    }

    public sealed class TileSelection
    {
        public bool Armed;
        public bool Selecting;
        public int StartX, StartY;
        public int EndX, EndY;
        public (int X1, int Y1, int X2, int Y2)? Result;

        private bool _wasHeld;
        private int _ticks;

        public void Arm(string toast)
        {
            Armed = true;
            Selecting = false;
            ModernUI.Toast(toast);
        }

        public void Cancel()
        {
            Armed = false;
            Selecting = false;
            _wasHeld = false;
            _ticks = 0;
        }

        public void Cancel(string toast)
        {
            Cancel();
            ModernUI.Toast(toast);
        }

        public bool Update()
        {
            Result = null;
            if (Main.gameMenu)
            {
                Armed = Selecting = false;
                _wasHeld = false;
                return false;
            }

            var held = WorldDraw.IsWorldHeld();
            bool completed = false;

            if (Selecting && held)
            {
                var tile = TouchTilePos();
                EndX = (int)tile.X;
                EndY = (int)tile.Y;
                _ticks++;
            }

            if (Selecting && !held && _wasHeld)
            {
                Selecting = false;
                completed = true;
                Result = Inclusive();
                var r = Inclusive();
                var touch = TouchWorldPos();
                var io = ImGui.GetIO().MousePos;
                var origin = Main.screenPosition;
                CheatMenuMod.Log?.Info(
                    $"[copypaste] 圈选完成：({r.X1},{r.Y1})-({r.X2},{r.Y2}) = {r.X2 - r.X1 + 1}x{r.Y2 - r.Y1 + 1}，" +
                    $"tick={_ticks}，zoom={Main.GameViewMatrix.Zoom.X:0.000}，" +
                    $"mouse=({Main.MouseScreen.X:0},{Main.MouseScreen.Y:0})，io=({io.X:0},{io.Y:0})，" +
                    $"screenPos=({origin.X:0},{origin.Y:0})，world=({touch.X:0},{touch.Y:0})");
            }

            if (held && !_wasHeld && Armed)
            {
                var tile = TouchTilePos();
                StartX = (int)tile.X;
                StartY = (int)tile.Y;
                EndX = StartX;
                EndY = StartY;
                Armed = false;
                Selecting = true;
                _ticks = 0;
                var io = ImGui.GetIO().MousePos;
                CheatMenuMod.Log?.Info(
                    $"[copypaste] 圈选按下：({StartX},{StartY})，" +
                    $"mouse=({Main.MouseScreen.X:0},{Main.MouseScreen.Y:0})，io=({io.X:0},{io.Y:0})");
            }

            _wasHeld = held;
            return completed;
        }

        public (int X1, int Y1, int X2, int Y2) Inclusive()
        {
            int x1 = Math.Min(StartX, EndX), x2 = Math.Max(StartX, EndX);
            int y1 = Math.Min(StartY, EndY), y2 = Math.Max(StartY, EndY);
            return (x1, y1, x2, y2);
        }

        public void Draw(ImDrawListPtr dl)
        {
            if (!Selecting || IsFullscreenMap) return;
            var (x1, y1, x2, y2) = Inclusive();
            TileRect(dl, x1, y1, x2, y2, SelectFill, SelectStroke, 2f);
        }
    }
}

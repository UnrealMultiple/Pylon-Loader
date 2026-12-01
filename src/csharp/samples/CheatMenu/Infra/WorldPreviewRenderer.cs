using System;
using System.Collections.Generic;
using Terraria;
using Terraria.GameContent;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMicrosoft.Xna.Framework.Graphics;
using Color = Il2CppMicrosoft.Xna.Framework.Graphics.Color;
using SpriteBatch = Il2CppMicrosoft.Xna.Framework.Graphics.SpriteBatch;
using XnaRectangle = Il2CppMicrosoft.Xna.Framework.Rectangle;
using XnaVector2 = Il2CppMicrosoft.Xna.Framework.Vector2;

namespace CheatMenu.Infra;

internal sealed class WorldPreviewRenderer
{
    public delegate PreviewTile TileGetter(int x, int y);

    public readonly struct PreviewTile
    {
        public PreviewTile(bool active, int type, short frameX, short frameY, int paint,
            int wall, short wallFrameX, short wallFrameY, int wallPaint)
        {
            Active = active;
            Type = type;
            FrameX = frameX;
            FrameY = frameY;
            Paint = paint;
            Wall = wall;
            WallFrameX = wallFrameX;
            WallFrameY = wallFrameY;
            WallPaint = wallPaint;
        }

        public readonly bool Active;
        public readonly int Type;
        public readonly short FrameX, FrameY;
        public readonly int Paint;
        public readonly int Wall;
        public readonly short WallFrameX, WallFrameY;
        public readonly int WallPaint;
    }

    private const int MaxDrawsPerFrame = 6000;

    private readonly Dictionary<int, Texture2D> _tileTextures = new();
    private readonly Dictionary<int, Texture2D> _wallTextures = new();

    public int Draw(SpriteBatch batch, int w, int h, TileGetter get,
        float originX, float originY, float stepX, float stepY, float viewW, float viewH)
    {
        if (batch is null || batch._beginCalled) return 0;
        if (w <= 0 || h <= 0 || stepX <= 0f || stepY <= 0f || viewW <= 0f || viewH <= 0f) return 0;

        var minX = (int)Math.Clamp(MathF.Floor((0f - originX) / stepX) - 1f, 0f, w);
        var maxX = (int)Math.Clamp(MathF.Ceiling((viewW - originX) / stepX) + 1f, 0f, w);
        var minY = (int)Math.Clamp(MathF.Floor((0f - originY) / stepY) - 1f, 0f, h);
        var maxY = (int)Math.Clamp(MathF.Ceiling((viewH - originY) / stepY) + 1f, 0f, h);
        if (minX >= maxX || minY >= maxY) return 0;

        if (!WorldEdit.BeginWorldBatch(batch, SamplerState.LinearClamp)) return 0;

        var scale = stepX / 16f;
        var drawn = 0;
        try
        {
            for (var y = minY; y < maxY && drawn < MaxDrawsPerFrame; y++)
            {
                for (var x = minX; x < maxX && drawn < MaxDrawsPerFrame; x++)
                {
                    var t = get(x, y);
                    if (t.Wall <= 0) continue;
                    var tex = WallTexture(t.Wall);
                    if (tex is null) continue;
                    batch.Draw(tex,
                        new XnaVector2(originX + x * stepX - 8f * scale, originY + y * stepY - 8f * scale),
                        new Il2CppSystem.Nullable<XnaRectangle>(new XnaRectangle(t.WallFrameX, t.WallFrameY, 32, 32)),
                        PaintTint(t.WallPaint), 0f, XnaVector2.Zero, scale,
                        Il2CppMicrosoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
                    drawn++;
                }
            }

            for (var y = minY; y < maxY && drawn < MaxDrawsPerFrame; y++)
            {
                for (var x = minX; x < maxX && drawn < MaxDrawsPerFrame; x++)
                {
                    var t = get(x, y);
                    if (!t.Active) continue;
                    var tex = TileTexture(t.Type);
                    if (tex is null) continue;
                    batch.Draw(tex,
                        new XnaVector2(originX + x * stepX, originY + y * stepY),
                        new Il2CppSystem.Nullable<XnaRectangle>(new XnaRectangle(t.FrameX, t.FrameY, 16, 16)),
                        PaintTint(t.Paint), 0f, XnaVector2.Zero, scale,
                        Il2CppMicrosoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
                    drawn++;
                }
            }
        }
        finally
        {
            WorldEdit.EndWorldBatch(batch);
        }
        return drawn;
    }

    private Texture2D TileTexture(int type)
    {
        if (_tileTextures.TryGetValue(type, out var tex)) return tex;
        var assets = TextureAssets.Tile;
        if (assets is null || type < 0 || type >= assets.Length) return null;
        try
        {
            var asset = assets[type];
            if (asset is null || asset.State != ReLogic.Content.AssetState.Loaded)
            {
                try { Main.instance.LoadTiles(type); }
                catch { }
                return null;
            }
            tex = asset.Value;
        }
        catch
        {
            return null;
        }
        _tileTextures[type] = tex;
        return tex;
    }

    private Texture2D WallTexture(int wall)
    {
        if (_wallTextures.TryGetValue(wall, out var tex)) return tex;
        var assets = TextureAssets.Wall;
        if (assets is null || wall <= 0 || wall >= assets.Length) return null;
        try
        {
            var asset = assets[wall];
            if (asset is null || asset.State != ReLogic.Content.AssetState.Loaded)
            {
                try { Main.instance.LoadWall(wall); }
                catch { }
                return null;
            }
            tex = asset.Value;
        }
        catch
        {
            return null;
        }
        _wallTextures[wall] = tex;
        return tex;
    }

    private Color PaintTint(int paint)
    {
        if (paint <= 0) return new Color(255, 255, 255, 255);
        var paints = PaintColors();
        if (paint >= paints.Length) return new Color(255, 255, 255, 255);
        var c = paints[paint];
        return new Color(c.R, c.G, c.B, 255);
    }

    private Il2CppStructArray<Color> _paints;

    private Il2CppStructArray<Color> PaintColors()
    {
        if (_paints is not null) return _paints;
        var paints = new Il2CppStructArray<Color>(32);
        for (var i = 0; i < 32; i++)
        {
            try { paints[i] = WorldGen.paintColor(i); }
            catch { paints[i] = new Color(255, 255, 255); }
        }
        _paints = paints;
        return paints;
    }
}

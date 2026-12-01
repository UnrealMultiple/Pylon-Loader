using System;
using System.Collections.Generic;

using Pylon.ModLoader.ImGuiHost;
using Pylon.NaviteAPI.ImGui;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using Il2CppMicrosoft.Xna.Framework;
using Il2CppMicrosoft.Xna.Framework.Graphics;

using CheatMenu.Infra;
using Game = CheatMenu.Infra.Game;
using SpriteBatch = Il2CppMicrosoft.Xna.Framework.Graphics.SpriteBatch;
using Matrix = Il2CppMicrosoft.Xna.Framework.Matrix;
using XnaVector2 = Il2CppMicrosoft.Xna.Framework.Vector2;

namespace CheatMenu.Features;

public sealed class WorldEditCopyPasteFeature : CheatFeature
{

    private sealed class CopiedTile
    {
        public bool active, inActive, halfBrick;
        public byte slope;
        public ushort type, wall;
        public byte liquid, liquidType;
        public byte color, wallColor;
        public bool fullbrightBlock, invisibleBlock, fullbrightWall, invisibleWall;
        public bool wire1, wire2, wire3, wire4, actuator;
        public short frameX, frameY, wallFrameX, wallFrameY;
        public byte frameNumber, wallFrameNumber;
        public bool tileFramed, checkingLiquid, skipLiquid;
        public short sTileHeader;
        public byte bTileHeader, bTileHeader2, bTileHeader3;

        public bool IsEmpty => !active && wall == 0 && liquid == 0;
    }

    private sealed class SavedChest
    {
        public int Ox, Oy, MaxItems;
        public string Name;
        public List<ChestItem> Items = new();
    }

    private sealed class SavedSign
    {
        public int Ox, Oy;
        public string Text;
    }

    private sealed class SavedEntity
    {
        public int Ox, Oy;
        public byte Type;
    }

    private sealed class Section
    {
        public int W, H;
        public List<CopiedTile> Tiles;
        public List<SavedChest> Chests = new();
        public List<SavedSign> Signs = new();
        public List<SavedEntity> Entities = new();
        public bool Ready;
    }

    private sealed class ChestItem
    {
        public short type;
        public short stack;
        public byte prefix;
        public bool favorited;
    }

    private const string OverlayKey = "CheatMenu/WorldEditCopyPaste";

    private Section _section = new();
    private bool _enabled;
    private readonly WorldDraw.TileSelection _selection = new();
    private bool _pasting;
    private int _pasteX, _pasteY;
    private int _pastePos, _pasteDone, _pasteTotal;
    private int _batchMinX, _batchMinY, _batchMaxX, _batchMaxY, _batchCount;
    private bool _hasAnchor;
    private int _anchorX, _anchorY;
    private int _pasteOffsetX, _pasteOffsetY;
    private readonly WorldPreviewRenderer _preview = new();

    private static bool _texturePreviewDrawn;
    private static bool _previewReported;

    private static Dictionary<int, int> _tileToItem;
    private static Dictionary<int, int> _wallToItem;

    public override string Id => "worldedit.copypaste";
    public override string Title => "剪贴板";
    public override CheatCategory Category => CheatCategory.World;
    public override string SubPage => "世界编辑";

    public override void Install()
    {
        RegisterOverlay(OverlayKey, DrawSelectionPreview);
    }

    private static CopiedTile ReadWorldTile(int wx, int wy)
    {
        var t = new CopiedTile();
        var index = Game.TileIndex(wx, wy);
        if (index < 0) return t;

        t.sTileHeader = Terraria.TileData.GetSHeader(index);
        t.bTileHeader = Terraria.TileData.GetBHeader(index);
        t.bTileHeader2 = Terraria.TileData.GetBHeader2(index);
        t.bTileHeader3 = Terraria.TileData.GetBHeader3(index);
        t.type = Terraria.TileData.GetType(index);
        t.wall = Terraria.TileData.GetWall(index);
        t.liquid = Terraria.TileData.GetLiquid(index);
        t.frameX = Terraria.TileData.GetFrameX(index);
        t.frameY = Terraria.TileData.GetFrameY(index);

        var tile = WorldEdit.TileAt(wx, wy);
        t.active = tile.active();
        t.inActive = tile.inActive();
        t.halfBrick = tile.halfBrick();
        t.slope = tile.slope();
        t.liquidType = tile.liquidType();
        t.color = tile.color();
        t.wallColor = tile.wallColor();
        t.fullbrightBlock = tile.fullbrightBlock();
        t.invisibleBlock = tile.invisibleBlock();
        t.fullbrightWall = tile.fullbrightWall();
        t.invisibleWall = tile.invisibleWall();
        t.wire1 = tile.wire();
        t.wire2 = tile.wire2();
        t.wire3 = tile.wire3();
        t.wire4 = tile.wire4();
        t.actuator = tile.actuator();
        t.frameNumber = tile.frameNumber();
        t.wallFrameNumber = tile.wallFrameNumber();
        t.tileFramed = tile.TileFramed();
        t.checkingLiquid = tile.checkingLiquid();
        t.skipLiquid = tile.skipLiquid();

        t.wallFrameX = (short)tile.wallFrameX();
        t.wallFrameY = (short)tile.wallFrameY();

        return t;
    }

    private static void ApplyCopiedTileToWorld(int wx, int wy, CopiedTile t)
    {
        var index = Game.TileIndex(wx, wy);
        if (index < 0) return;

        Terraria.TileData.SetType(index, t.type);
        Terraria.TileData.SetWall(index, t.wall);
        Terraria.TileData.SetLiquid(index, t.liquid);
        Terraria.TileData.SetSHeader(index, t.sTileHeader);
        Terraria.TileData.SetBHeader(index, t.bTileHeader);
        Terraria.TileData.SetBHeader2(index, t.bTileHeader2);
        Terraria.TileData.SetBHeader3(index, t.bTileHeader3);
        Terraria.TileData.SetFrameX(index, t.frameX);
        Terraria.TileData.SetFrameY(index, t.frameY);

        var tile = WorldEdit.TileAt(wx, wy);
        tile.wallFrameX(t.wallFrameX);
        tile.wallFrameY(t.wallFrameY);
    }

    private static bool IsGolfProp(int type) =>
        type == 476 || type == 493 || type == 494;

    private static bool IsTileSolid(int type)
    {
        var solid = Main.tileSolid;
        if (solid is null) return true;
        return type >= 0 && type < solid.Length && solid[type];
    }

    private static bool IsDirtGrass(int type) =>
        type is 2 or 23 or 199 or 109;

    private void ArmSelect() => _selection.Arm("按下并拖动圈出范围，抬手完成复制");

    private void CancelSelect() => _selection.Cancel("已取消复制");

    private bool Copy(int tlX, int tlY, int brX, int brY)
    {
        var maxX = Main.maxTilesX;
        var maxY = Main.maxTilesY;
        if (maxX <= 0 || maxY <= 0) return false;
        tlX = Math.Clamp(tlX, 0, maxX - 1);
        tlY = Math.Clamp(tlY, 0, maxY - 1);
        brX = Math.Clamp(brX, 0, maxX - 1);
        brY = Math.Clamp(brY, 0, maxY - 1);

        var w = brX - tlX + 1;
        var h = brY - tlY + 1;
        if (w <= 0 || h <= 0) return false;

        var sec = new Section
        {
            W = w,
            H = h,
            Tiles = new List<CopiedTile>(w * h),
        };
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                sec.Tiles.Add(ReadWorldTile(tlX + x, tlY + y));
        sec.Ready = true;

        CollectExtras(tlX, tlY, w, h, sec);

        _pasteOffsetX = 0;
        _pasteOffsetY = 0;
        _section = sec;
        _previewReported = false;
        CheatMenuMod.Log?.Info($"[copypaste] 复制完成：({tlX},{tlY})-({brX},{brY}) → {w}x{h} 格，" +
            $"箱子 {sec.Chests.Count} / 标牌 {sec.Signs.Count} / 实体 {sec.Entities.Count}；" +
            $"锚点 ({_anchorX},{_anchorY})");
        return true;
    }

    private static void CollectExtras(int tlX, int tlY, int w, int h, Section sec)
    {
        var chestArr = Main.chest;
        if (chestArr is not null)
        {
            foreach (var c in chestArr)
            {
                if (c is null) continue;
                var cx = c.x;
                var cy = c.y;
                var hit = (cx >= tlX && cx < tlX + w && cy >= tlY && cy < tlY + h) ||
                          (cx + 1 >= tlX && cx + 1 < tlX + w && cy + 1 >= tlY && cy + 1 < tlY + h);
                if (!hit) continue;

                var s = new SavedChest
                {
                    Ox = cx - tlX,
                    Oy = cy - tlY,
                    MaxItems = c.maxItems,
                    Name = c.name,
                };
                if (c.item is not null)
                {
                    foreach (var src in c.item)
                    {
                        s.Items.Add(new ChestItem
                        {
                            type = (short)src.type,
                            stack = (short)src.stack,
                            prefix = (byte)src.prefix,
                            favorited = src.favorited,
                        });
                    }
                }
                sec.Chests.Add(s);
            }
        }

        var signArr = Main.sign;
        if (signArr is not null)
        {
            foreach (var s in signArr)
            {
                if (s is null) continue;
                if (s.x < tlX || s.x >= tlX + w || s.y < tlY || s.y >= tlY + h) continue;
                sec.Signs.Add(new SavedSign
                {
                    Ox = s.x - tlX,
                    Oy = s.y - tlY,
                    Text = s.text,
                });
            }
        }

        try
        {
            foreach (var te in TileEntity.ByPosition.Values)
            {
                if (te is null) continue;
                var ex = te.Position.X;
                var ey = te.Position.Y;
                if (ex < tlX || ex >= tlX + w || ey < tlY || ey >= tlY + h) continue;
                sec.Entities.Add(new SavedEntity
                {
                    Ox = ex - tlX,
                    Oy = ey - tlY,
                    Type = te.type,
                });
            }
        }
        catch
        {
        }
    }

    private void StartPaste(int ox, int oy)
    {
        if (!_section.Ready)
        {
            ModernUI.Toast("请先复制一块区域");
            return;
        }
        _pasting = true;
        _pasteX = ox;
        _pasteY = oy;
        _pastePos = 0;
        _pasteDone = 0;
        _pasteTotal = _section.W * _section.H;
        _batchMinX = _batchMinY = int.MaxValue;
        _batchMaxX = _batchMaxY = -1;
        _batchCount = 0;
    }

    private void CancelPaste()
    {
        _pasting = false;
        ModernUI.Toast("已取消粘贴");
    }

    private void ClearCopied()
    {
        _section = new Section();
        _pasting = false;
        _batchCount = 0;
        _hasAnchor = false;
        _anchorX = _anchorY = 0;
        ModernUI.Toast("已清除复制内容");
    }

    private static void PasteDirect(int wx, int wy, CopiedTile copied, bool solidPass)
    {
        if (copied.IsEmpty) return;
        var isSolid = copied.active && !IsGolfProp(copied.type) && IsTileSolid(copied.type);
        if (solidPass != isSolid) return;
        ApplyCopiedTileToWorld(wx, wy, copied);
    }

    private void PasteTileMulti(int wx, int wy, CopiedTile copied)
    {
        var copiedWorld = ReadWorldTile(wx, wy);
        var packet = new RawPacket();
        var wroteAny = false;

        void Manip(int op, int data = 0, int data2 = 0)
        {
            packet.Packet(17, w =>
            {
                w.Write((byte)op);
                w.Write((short)wx);
                w.Write((short)wy);
                w.Write((short)data);
                w.Write((byte)data2);
            });
        }

        void WithItem(int itemId, Action op)
        {
            WritePlayerControls(packet, wx * 16f, wy * 16f);
            WriteInventorySlot(packet, 0, itemId, 1, 0);
            op();
        }

        if (copied.active)
        {
            if (IsDirtGrass(copied.type)) WithItem(2, () => Manip(1, 2));
            if (copied.type is 60 or 70 or 661 or 662) WithItem(59, () => Manip(1, 59));
            if (copied.type == 633) WithItem(57, () => Manip(1, 57));

            if (copiedWorld.active) WithItem(213, () => Manip(0));
            var itemId = TileItem(copied.type);
            if (itemId > 0) WithItem(itemId, () => Manip(1, copied.type));
            wroteAny = true;
        }
        else if (copiedWorld.active)
        {
            WithItem(213, () => Manip(0));
            wroteAny = true;
        }

        if (copied.active && (copied.slope > 0 || copied.halfBrick))
        {
            var slopeData = copied.halfBrick ? 1 : copied.slope;
            WithItem(213, () => Manip(14, slopeData));
        }

        if (copied.wall > 0)
        {
            var wallItem = WallItem(copied.wall);
            if (wallItem > 0) WithItem(wallItem, () => Manip(3, copied.wall));
            wroteAny = true;
        }
        else if (copiedWorld.wall > 0)
        {
            WithItem(213, () => Manip(2));
            wroteAny = true;
        }

        if (copied.liquid > 0)
        {
            packet.Packet(48, w =>
            {
                w.Write((short)wx);
                w.Write((short)wy);
                w.Write((byte)copied.liquid);
                w.Write((byte)copied.liquidType);
            });
        }

        if (copied.color > 0)
            WithItem(1071, () => packet.Packet(63, w =>
            {
                w.Write((short)wx);
                w.Write((short)wy);
                w.Write((byte)copied.color);
                w.Write((byte)0);
            }));
        if (copied.fullbrightBlock)
            WithItem(1071, () => packet.Packet(63, w =>
            {
                w.Write((short)wx);
                w.Write((short)wy);
                w.Write((byte)1);
                w.Write((byte)1);
            }));
        if (copied.invisibleBlock)
            WithItem(1071, () => packet.Packet(63, w =>
            {
                w.Write((short)wx);
                w.Write((short)wy);
                w.Write((byte)2);
                w.Write((byte)1);
            }));

        if (copied.wallColor > 0)
            WithItem(1072, () => packet.Packet(64, w =>
            {
                w.Write((short)wx);
                w.Write((short)wy);
                w.Write((byte)copied.wallColor);
                w.Write((byte)0);
            }));

        WireOps(packet, Manip, WithItem, copied, copiedWorld);
        wroteAny = true;

        if (wroteAny)
        {
            var self = Game.LocalPlayer;
            var real = self?.inventory?[0];
            WriteInventorySlot(packet, 0, real?.type ?? 0, real?.stack ?? 0, real?.prefix ?? 0);
            WritePlayerControls(packet, self?.Center.X ?? 0f, self?.Center.Y ?? 0f);
            packet.Send();
        }
    }

    private static void WireOps(RawPacket packet, Action<int, int, int> manip,
        Action<int, Action> withItem, CopiedTile copied, CopiedTile world)
    {
        void Wire(bool want, bool has, int placeOp, int killOp)
        {
            if (want) withItem(509, () => manip(placeOp, 0, 0));
            else if (has) withItem(509, () => manip(killOp, 0, 0));
        }
        Wire(copied.wire1, world.wire1, 5, 6);
        Wire(copied.wire2, world.wire2, 10, 11);
        Wire(copied.wire3, world.wire3, 12, 13);
        Wire(copied.wire4, world.wire4, 16, 17);

        if (copied.actuator) withItem(309, () => manip(8, 0, 0));
        else if (world.actuator) withItem(509, () => manip(9, 0, 0));

        if (copied.inActive)
        {
            if (!copied.actuator) withItem(309, () => manip(8, 0, 0));
            withItem(4271, () => manip(19, 0, 0));
            if (!copied.actuator) withItem(509, () => manip(9, 0, 0));
        }
    }

    private static void WritePlayerControls(RawPacket packet, float x, float y)
    {
        var self = Game.LocalPlayer;
        packet.Packet(13, w =>
        {
            w.Write((byte)Main.myPlayer);
            w.Write(ButcherFlags(self, 'c'));
            w.Write(ButcherFlags(self, 'm'));
            w.Write(ButcherFlags(self, 'x'));
            w.Write(ButcherFlags(self, 'e'));
            w.Write((byte)0);
            w.Write(x);
            w.Write(y);
        });
    }

    private static byte ButcherFlags(Player p, char kind) => 0;

    private static void WriteInventorySlot(RawPacket packet, int slot, int itemId, int stack, int prefix)
    {
        packet.Packet(5, w =>
        {
            w.Write((byte)Main.myPlayer);
            w.Write((short)slot);
            w.Write((short)stack);
            w.Write((byte)prefix);
            w.Write((short)itemId);
            w.Write((byte)0);
        });
    }

    private static int TileItem(int tile)
    {
        BuildMappings();
        return _tileToItem.TryGetValue(tile, out var item) ? item : 0;
    }

    private static int WallItem(int wall)
    {
        BuildMappings();
        return _wallToItem.TryGetValue(wall, out var item) ? item : 0;
    }

    private static void BuildMappings()
    {
        if (_tileToItem is not null) return;
        _tileToItem = new Dictionary<int, int>();
        _wallToItem = new Dictionary<int, int>();
        var scratch = new Item();
        try
        {
            for (var i = 1; i < ItemID.Count; i++)
            {
                try
                {
                    scratch.netDefaults(i);
                }
                catch
                {
                    continue;
                }
                var ct = scratch.createTile;
                var cw = scratch.createWall;
                if (ct > 0 && !_tileToItem.ContainsKey(ct)) _tileToItem[ct] = i;
                if (cw > 0 && !_wallToItem.ContainsKey(cw)) _wallToItem[cw] = i;
            }
        }
        catch
        {
        }
    }

    private void UpdatePaste()
    {
        if (!_pasting) return;
        if (Main.gameMenu)
        {
            _pasting = false;
            return;
        }

        var cfg = CheatFeatureHost.Config;
        var w = _section.W;
        var h = _section.H;
        var total = w * h;
        var directMode = (cfg?.PastePlaceMode ?? 0) == 0;

        var budget = directMode
            ? 1200
            : Math.Clamp((cfg?.PasteTilesPerSecond ?? 60) / 60, 1, 30);
        var done = 0;

        while (_pastePos < total && done < budget)
        {
            var idx = _pastePos++;
            var x = idx % w;
            var y = idx / w;
            var wx = _pasteX + x;
            var wy = _pasteY + y;
            _pasteDone++;
            done++;

            if (!WorldEdit.InWorld(wx, wy)) continue;
            var t = _section.Tiles[idx];

            if (directMode)
            {
                PasteDirect(wx, wy, t, true);
                PasteDirect(wx, wy, t, false);
                _batchMinX = Math.Min(_batchMinX, wx);
                _batchMinY = Math.Min(_batchMinY, wy);
                _batchMaxX = Math.Max(_batchMaxX, wx);
                _batchMaxY = Math.Max(_batchMaxY, wy);
                _batchCount++;
                if (_batchCount >= 256) FlushBatch();
            }
            else
            {
                if (t.IsEmpty) continue;
                PasteTileMulti(wx, wy, t);
            }
        }

        if (_pastePos >= total)
        {
            FlushBatch();
            _pasting = false;
            if (directMode)
            {
                Main.refreshMap = true;
                RestoreExtras();
            }
            ModernUI.Toast("复制粘贴完成");
            if (cfg is { PasteClearAfter: true })
            {
                _section = new Section();
                _hasAnchor = false;
                _anchorX = _anchorY = 0;
            }
        }
    }

    private void FlushBatch()
    {
        if (_batchCount <= 0) return;
        var size = Math.Max(_batchMaxX - _batchMinX + 1, _batchMaxY - _batchMinY + 1);
        NetMessage.SendTileSquare(Main.myPlayer, _batchMinX, _batchMinY, size, TileChangeType.None);
        _batchMinX = _batchMinY = int.MaxValue;
        _batchMaxX = _batchMaxY = -1;
        _batchCount = 0;
    }

    private void RestoreExtras()
    {
        foreach (var s in _section.Chests)
        {
            var wx = _pasteX + s.Ox;
            var wy = _pasteY + s.Oy;
            if (!WorldEdit.InWorld(wx, wy)) continue;

            var oldIdx = Chest.FindChest(wx, wy);
            if (oldIdx != -1) Chest.RemoveChest(oldIdx);

            var idx = Chest.CreateChest(wx, wy, -1);
            if (idx < 0 || idx >= Main.chest.Length) continue;
            var c = Main.chest[idx];
            if (c is null) continue;

            c.name = s.Name ?? string.Empty;
            if (c.item is not null && s.Items.Count > 0)
            {
                var mi = Math.Min(c.item.Length, s.Items.Count);
                for (var t = 0; t < mi; t++)
                {
                    var src = s.Items[t];
                    var slot = c.item[t];
                    slot.type = src.type;
                    slot.stack = src.stack;
                    slot.prefix = src.prefix;
                    slot.favorited = src.favorited;
                    c.item[t] = slot;
                }
            }
            Chest.Assign(c);
        }

        foreach (var s in _section.Signs)
        {
            var wx = _pasteX + s.Ox;
            var wy = _pasteY + s.Oy;
            if (!WorldEdit.InWorld(wx, wy)) continue;
            var idx = Sign.ReadSign(wx, wy, true);
            if (idx < 0 || idx >= Main.sign.Length) continue;
            var sg = Main.sign[idx];
            if (sg is not null && !string.IsNullOrEmpty(s.Text)) sg.text = s.Text;
        }

        foreach (var e in _section.Entities)
        {
            var wx = _pasteX + e.Ox;
            var wy = _pasteY + e.Oy;
            if (!WorldEdit.InWorld(wx, wy)) continue;
            TileEntity.PlaceEntityNet(wx, wy, e.Type);
        }
    }

    public override void Tick()
    {
        var cfg = CheatFeatureHost.Config;
        var enabled = cfg is { CopyPasteEnabled: true };
        if (!enabled)
        {
            _enabled = false;
            if (_pasting) _pasting = false;
            _selection.Cancel();
            return;
        }
        _enabled = true;
        if (Main.gameMenu) return;

        if (_pasting) UpdatePaste();

        if (_selection.Update())
        {
            var r = _selection.Result!.Value;
            if (Copy(r.X1, r.Y1, r.X2, r.Y2))
                ModernUI.Toast("复制完成");
            return;
        }

        UpdateAnchor();
    }

    private void UpdateAnchor()
    {
        if (_hasAnchor && !WorldDraw.IsWorldHeld()) return;
        var tile = WorldDraw.TouchTilePos();
        _anchorX = (int)tile.X;
        _anchorY = (int)tile.Y;
        _hasAnchor = true;
    }

    private void DrawSelectionPreview(ImDrawListPtr dl)
    {
        if (!_enabled) return;
        if (Main.gameMenu) return;
        if (Main.mapFullscreen) return;

        UpdateAnchor();

        if (_selection.Selecting)
        {
            _selection.Draw(dl);
            return;
        }

        if (_section.Ready)
        {
            var ax = _anchorX + _pasteOffsetX;
            var ay = _anchorY + _pasteOffsetY;
            if (WorldDraw.InWorld(ax, ay))
                WorldDraw.StrokeTileRect(dl, ax, ay,
                    ax + _section.W - 1, ay + _section.H - 1, WorldDraw.CopiedStroke, 2f);
        }

        if (_pasting)
        {
            WorldDraw.StrokeTileRect(dl, _pasteX, _pasteY,
                _pasteX + _section.W - 1, _pasteY + _section.H - 1,
                WorldDraw.PasteStroke, 3f);
        }
    }

    public override void DrawWorldTiles(SpriteBatch batch)
    {
        _texturePreviewDrawn = false;
        if (!_enabled || batch is null) return;
        if (Main.gameMenu || Main.mapFullscreen) return;
        if (!_section.Ready) return;
        if (_pasting) return;

        UpdateAnchor();

        var ax = _anchorX + _pasteOffsetX;
        var ay = _anchorY + _pasteOffsetY;
        if (!WorldEdit.InWorld(ax, ay)) return;

        if (batch._beginCalled)
        {
            if (!_previewReported)
            {
                _previewReported = true;
                CheatMenuMod.Log?.Warn("[copypaste] 贴图预览跳过：spriteBatch 已有活动批次");
            }
            return;
        }
        var a0 = WorldDraw.WorldToScreenWorld(new XnaVector2(ax * 16f, ay * 16f));
        var ax1 = WorldDraw.WorldToScreenWorld(new XnaVector2((ax + 1) * 16f, ay * 16f));
        var ay1 = WorldDraw.WorldToScreenWorld(new XnaVector2(ax * 16f, (ay + 1) * 16f));

        var physW = ImGui.GetIO().DisplaySize.X;
        var physH = ImGui.GetIO().DisplaySize.Y;
        var logW = (float)Main.screenWidth;
        var logH = (float)Main.screenHeight;
        var sx = physW > 0f && logW > 0f ? logW / physW : 1f;
        var sy = physH > 0f && logH > 0f ? logH / physH : 1f;

        var originX = a0.X * sx;
        var originY = a0.Y * sy;
        var stepX = (ax1.X - a0.X) * sx;
        var stepY = (ay1.Y - a0.Y) * sy;

        var w = _section.W;
        var h = _section.H;

        WorldPreviewRenderer.PreviewTile GetTile(int x, int y)
        {
            var t = _section.Tiles[y * w + x];
            return new WorldPreviewRenderer.PreviewTile(t.active, t.type, t.frameX, t.frameY, t.color,
                t.wall, t.wallFrameX, t.wallFrameY, t.wallColor);
        }

        var drawn = _preview.Draw(batch, w, h, GetTile, originX, originY, stepX, stepY, logW, logH);
        _texturePreviewDrawn = drawn > 0;

        if (!_previewReported)
        {
            _previewReported = true;
            CheatMenuMod.Log?.Info($"[copypaste] 贴图预览：{w}x{h} 格 → 画 {drawn} 格；" +
                $"锚点 ({ax},{ay})，起点 ({originX:0},{originY:0})，步长 ({stepX:0.00},{stepY:0.00})，" +
                $"逻辑 {logW:0}x{logH:0} / 物理 {physW:0}x{physH:0}，s=({sx:0.0000},{sy:0.0000})");
        }
    }

    public static string PreviewDiagnostics()
    {
        var inst = CheatFeatureHost.All;
        for (var i = 0; i < inst.Count; i++)
        {
            if (inst[i] is WorldEditCopyPasteFeature f) return f.DiagnoseSelf();
        }
        return "copypaste 未注册";
    }

    private string DiagnoseSelf() =>
        $"enabled={_enabled} ready={_section.Ready} {_section.W}x{_section.H} " +
        $"anchor=({_anchorX},{_anchorY}) offset=({_pasteOffsetX},{_pasteOffsetY}) " +
        $"texturePreviewDrawn={_texturePreviewDrawn} pasting={_pasting}";

    public override void DrawMenu()
    {
        var cfg = CheatFeatureHost.Config;
        if (cfg is null) return;

        ModernUI.BeginCard("区域复制粘贴", "COPY PASTE");

        RowToggle("##copypasteenabled", "启用", cfg.CopyPasteEnabled, v => cfg.CopyPasteEnabled = v);

        ModernUI.SectionTitle("复制");
        ModernUI.DimText("按下触摸起点，拖动圈范围，抬手即复制");
        if (!_selection.Armed && !_selection.Selecting)
        {
            if (ModernUI.PrimaryButton("开始复制（按下拖动抬手）")) ArmSelect();
        }
        else
        {
            if (_selection.Armed)
            {
                ModernUI.DimText("等待触摸：按下 = 起点，拖动预览，抬起即复制");
            }
            else
            {
                ModernUI.BeginRow();
                ModernUI.RowLabel("选区",
                    $"({_selection.StartX},{_selection.StartY}) → ({_selection.EndX},{_selection.EndY})");
                ModernUI.EndRow();
            }
            if (ModernUI.GhostButton("取消复制")) CancelSelect();
        }

        ModernUI.SectionTitle("粘贴");
        ModernUI.DimText("点击按钮，就地粘贴到预览位置");
        if (!_pasting && ModernUI.PrimaryButton("开始粘贴（预览落点）"))
        {
            StartPaste(_anchorX + _pasteOffsetX, _anchorY + _pasteOffsetY);
        }
        RowToggle("##pasteclear", "粘贴后清除复制", cfg.PasteClearAfter, v => cfg.PasteClearAfter = v);

        var mode = cfg.PastePlaceMode;
        ModernUI.BeginRow();
        ModernUI.RowLabel("粘贴方式");
        if (ModernUI.ComboField("##pastemode", ["直写 (SendTileRect)", "发包 (TileManipulation)"], ref mode))
            cfg.PastePlaceMode = Math.Clamp(mode, 0, 1);
        ModernUI.EndRow();
        if (cfg.PastePlaceMode == 1)
        {
            var tps = (float)cfg.PasteTilesPerSecond;
            if (ModernUI.RowSlider("##tps", "格/秒", "60-1800", ref tps, 60f, 1800f, "0"))
            {
                cfg.PasteTilesPerSecond = (int)Math.Clamp(tps, 60f, 1800f);
                CheatFeatureHost.MarkDirty();
            }
        }

        if (_section.Ready)
        {
            ModernUI.BeginRow();
            ModernUI.RowLabel("粘贴位置微调", "（格）");
            ModernUI.EndRow();
            var offX = (float)_pasteOffsetX;
            if (ModernUI.RowSlider("##pasteoffx", "左右", $"-{_section.W}-0", ref offX, -_section.W, 0f, "0"))
                _pasteOffsetX = (int)offX;
            var offY = (float)_pasteOffsetY;
            if (ModernUI.RowSlider("##pasteoffy", "上下", $"-{_section.H}-0", ref offY, -_section.H, 0f, "0"))
                _pasteOffsetY = (int)offY;

            ModernUI.BeginRow();
            ModernUI.RowLabel("已复制", $"{_section.W}x{_section.H} 格");
            ModernUI.EndRow();
            if (ModernUI.GhostButton("清除复制")) ClearCopied();
        }

        if (_pasting)
        {
            ModernUI.BeginRow();
            ModernUI.RowLabel("粘贴中", $"{_pasteDone}/{_pasteTotal}");
            ModernUI.EndRow();
            if (ModernUI.GhostButton("取消粘贴")) CancelPaste();
        }

        ModernUI.EndCard();
    }

    private static void RowToggle(string id, string label, bool value, Action<bool> set)
    {
        ModernUI.BeginRow();
        ModernUI.RowLabel(label);
        if (ModernUI.Toggle(id, value))
        {
            set(!value);
            CheatFeatureHost.MarkDirty();
        }
        ModernUI.EndRow();
    }
}

using System.IO.Compression;
using System.Security.Cryptography;
using GBX.NET;
using GBX.NET.Engines.Game;

namespace Tm2020Mcp.Maps;

/// <summary>A grid cell and a direction for the spawn block.</summary>
public sealed record SpawnCell(int X, int Y, int Z, string Direction = "North");

/// <summary>An item to place: a model the donor map embeds, a world position, a rotation in degrees.</summary>
public sealed record ComposedItem(string Model, float X, float Y, float Z, float Yaw = 0, float Pitch = 0, float Roll = 0, string Phase = "None");

/// <summary>
/// What to build: a base map (an empty canvas such as a No Stadium base), a donor map that supplies
/// the spawn block, the finish pieces and the item models, and where each goes.
/// </summary>
/// <param name="FinishAt">Where the minimum corner of the donor's finish pieces goes, in world units.</param>
public sealed record MapComposition(
    string BasePath,
    string DonorPath,
    string OutputPath,
    string MapName,
    SpawnCell? Spawn,
    Vector3? FinishAt,
    IReadOnlyList<ComposedItem> Items);

/// <summary>What was written, read back from the saved file.</summary>
public sealed record ComposedMap(string Path, string Uid, MapGbxFile Map);

/// <summary>
/// Builds a new map file outside the game: a base map plus a spawn, a finish and items copied from a
/// donor map, with only the item models it uses embedded. Proven in the game on 2026-12-12: a map
/// built this way with KR7 #497's movers loaded in 17 frames and its platforms moved in test mode.
/// A generated map still needs a person to drive and validate it.
/// </summary>
public sealed class MapComposer
{
    private const string ItemsFolder = "Items/";
    private const string UidAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_";

    // DeepClone is GBX.NET's own copy of a node, marked experimental in 2.5.0 (GBXNET10001). Each placed
    // item needs its own node, so it is used on purpose; after a GBX.NET bump, rerun the write round trip.
#pragma warning disable GBXNET10001
    public ComposedMap Compose(MapComposition c)
    {
        var output = Path.GetFullPath(c.OutputPath);
        if (output == Path.GetFullPath(c.BasePath) || output == Path.GetFullPath(c.DonorPath))
            throw new ArgumentException("Refusing to overwrite the base or the donor map; write to a different path.");

        MapGbxReader.EnsureLzo();
        var gbx = Gbx.Parse<CGameCtnChallenge>(c.BasePath);
        var map = gbx.Node;
        var donor = Gbx.ParseNode<CGameCtnChallenge>(c.DonorPath);
        var blocks = map.Blocks?.ToList() ?? [];

        if (c.Spawn is { } spawn)
        {
            var template = donor.GetBlocks().FirstOrDefault(b => !b.IsFree && b.WaypointSpecialProperty?.Tag == "Spawn")
                ?? throw new ArgumentException("The donor map has no grid spawn block.");
            var block = (CGameCtnBlock)template.DeepClone();
            block.Coord = new Int3(spawn.X, spawn.Y, spawn.Z);
            block.Direction = Enum.Parse<Direction>(spawn.Direction, ignoreCase: true);
            blocks.Add(block);
        }

        if (c.FinishAt is { } finishAt)
        {
            var pieces = donor.GetBlocks().Where(b => b.IsFree && b.WaypointSpecialProperty?.Tag == "Goal").ToArray();
            if (pieces.Length == 0)
                throw new ArgumentException("The donor map has no free finish pieces.");
            var moved = MoveGroup(pieces.Select(p => ToVector(p.AbsolutePositionInMap!.Value)).ToArray(), finishAt);
            for (var i = 0; i < pieces.Length; i++)
            {
                var piece = (CGameCtnBlock)pieces[i].DeepClone();
                piece.AbsolutePositionInMap = new Vec3(moved[i].X, moved[i].Y, moved[i].Z);
                blocks.Add(piece);
            }
        }

        map.Blocks = blocks;

        if (c.Items.Count > 0)
        {
            var donorItems = (donor.AnchoredObjects ?? []).GroupBy(i => i.ItemModel.Id).ToDictionary(g => g.Key, g => g.First());
            var missing = c.Items.Select(i => i.Model).Distinct().Where(m => !donorItems.ContainsKey(m)).ToArray();
            if (missing.Length > 0)
                throw new ArgumentException($"The donor map places no {string.Join(", ", missing)}.");

            var items = map.AnchoredObjects?.ToList() ?? [];
            foreach (var request in c.Items)
            {
                var item = (CGameCtnAnchoredObject)donorItems[request.Model].DeepClone();
                var (x, y, z) = BlockUnitCoord(new Vector3(request.X, request.Y, request.Z));
                item.AbsolutePositionInMap = new Vec3(request.X, request.Y, request.Z);
                item.YawPitchRoll = new Vec3(Radians(request.Yaw), Radians(request.Pitch), Radians(request.Roll));
                item.BlockUnitCoord = new Byte3((byte)x, (byte)y, (byte)z);
                item.AnimPhaseOffset = Enum.Parse<CGameCtnAnchoredObject.EPhaseOffset>(request.Phase, ignoreCase: true);
                items.Add(item);
            }

            map.AnchoredObjects = items;
            map.EmbeddedZipData = EmbeddedItems(donor.EmbeddedZipData ?? [], map.EmbeddedZipData, c.Items.Select(i => i.Model));
        }

        var uid = NewMapUid();
        map.MapName = c.MapName;
        map.MapUid = uid;

        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        gbx.Save(output);
        return new ComposedMap(output, uid, new MapGbxReader().Read(output));
    }
#pragma warning restore GBXNET10001

    /// <summary>The grid cell of a world position: 32 units across, 8 tall, grid y 8 at world y 0.</summary>
    public static (int X, int Y, int Z) BlockUnitCoord(Vector3 position) =>
        ((int)MathF.Floor(position.X / MapBlock.CellWidth),
         (int)MathF.Floor(position.Y / MapBlock.CellHeight) + MapBlock.GridYAtWorldZero,
         (int)MathF.Floor(position.Z / MapBlock.CellWidth));

    /// <summary>
    /// A new embedded zip: what the base map already embeds plus, from the donor, the file of every
    /// model used. A model id <c>Folder\Name.Item.Gbx</c> lives at <c>Items/Folder/Name.Item.Gbx</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The donor embeds none of some models; all are named.</exception>
    public static byte[] EmbeddedItems(byte[] donorZip, byte[]? baseZip, IEnumerable<string> models)
    {
        using var donor = new ZipArchive(new MemoryStream(donorZip));
        var wanted = models.Distinct().ToDictionary(m => ItemsFolder + m.Replace('\\', '/'), m => m);
        var found = donor.Entries.Where(e => wanted.ContainsKey(e.FullName)).ToArray();
        var missing = wanted.Where(w => found.All(e => e.FullName != w.Key)).Select(w => w.Value).ToArray();
        if (missing.Length > 0)
            throw new ArgumentException($"The donor map does not embed {string.Join(", ", missing)}.");

        using var buffer = new MemoryStream();
        using (var result = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var written = new HashSet<string>();
            if (baseZip is { Length: > 0 })
            {
                using var existing = new ZipArchive(new MemoryStream(baseZip));
                foreach (var entry in existing.Entries)
                    Copy(entry, result, written);
            }

            foreach (var entry in found)
                Copy(entry, result, written);
        }

        return buffer.ToArray();
    }

    /// <summary>A random 27-character map UID from the alphabet map UIDs use.</summary>
    public static string NewMapUid() =>
        string.Create(27, 0, (chars, _) =>
        {
            for (var i = 0; i < chars.Length; i++)
                chars[i] = UidAlphabet[RandomNumberGenerator.GetInt32(UidAlphabet.Length)];
        });

    /// <summary>Moves a group of positions so its minimum corner lands on the target; its shape stays.</summary>
    public static IReadOnlyList<Vector3> MoveGroup(IReadOnlyList<Vector3> positions, Vector3 target)
    {
        var min = new Vector3(positions.Min(p => p.X), positions.Min(p => p.Y), positions.Min(p => p.Z));
        return positions
            .Select(p => new Vector3(p.X - min.X + target.X, p.Y - min.Y + target.Y, p.Z - min.Z + target.Z))
            .ToArray();
    }

    private static void Copy(ZipArchiveEntry entry, ZipArchive into, HashSet<string> written)
    {
        if (!written.Add(entry.FullName))
            return;

        using var source = entry.Open();
        using var target = into.CreateEntry(entry.FullName).Open();
        source.CopyTo(target);
    }

    private static Vector3 ToVector(Vec3 v) => new(v.X, v.Y, v.Z);

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}

using System.IO.Compression;
using GBX.NET;
using GBX.NET.Engines.GameData;
using GBX.NET.Engines.Meta;
using GBX.NET.Engines.Plug;

namespace Tm2020Mcp.Maps;

/// <summary>
/// Reads the motion of every moving item embedded in a map. A moving item is a custom item whose
/// entity is a prefab (often nested) holding a kinematic <c>CPlugDynaObjectModel</c> and an
/// <see cref="NPlugDyna_SKinematicConstraint"/> as an entity model; the constraint carries the motion.
/// </summary>
internal static class ItemMotionReader
{
    private const string ItemsFolder = "Items/";

    /// <summary>
    /// Model id (as a placed item names it: <c>Folder\Name.Item.Gbx</c>) to its motion, for every
    /// embedded item that has one. An item file that fails to parse is skipped; it then reads as an
    /// item that never moves.
    /// </summary>
    public static IReadOnlyDictionary<string, ItemMotion> FromEmbedded(byte[]? embeddedZip)
    {
        var motions = new Dictionary<string, ItemMotion>(StringComparer.OrdinalIgnoreCase);
        if (embeddedZip is not { Length: > 0 })
            return motions;

        using var zip = new ZipArchive(new MemoryStream(embeddedZip));
        foreach (var entry in zip.Entries)
        {
            if (!entry.FullName.EndsWith(".Item.Gbx", StringComparison.OrdinalIgnoreCase))
                continue;

            using var buffer = new MemoryStream();
            using (var stream = entry.Open())
                stream.CopyTo(buffer);
            buffer.Position = 0;

            CGameItemModel? item;
            try
            {
                item = Gbx.ParseNode(buffer) as CGameItemModel;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                continue;
            }

            if (item?.EntityModel is CPlugPrefab prefab && FindConstraint(prefab) is { } constraint)
                motions[ModelId(entry.FullName)] = Flatten(constraint);
        }

        return motions;
    }

    /// <summary>The zip path <c>Items/Folder/Name.Item.Gbx</c> as a placed item names it.</summary>
    public static string ModelId(string zipPath) =>
        (zipPath.StartsWith(ItemsFolder, StringComparison.OrdinalIgnoreCase) ? zipPath[ItemsFolder.Length..] : zipPath)
            .Replace('/', '\\');

    private static NPlugDyna_SKinematicConstraint? FindConstraint(CPlugPrefab prefab)
    {
        foreach (var ent in prefab.Ents ?? [])
        {
            if (ent.Model is NPlugDyna_SKinematicConstraint constraint)
                return constraint;
            if (ent.Model is CPlugPrefab inner && FindConstraint(inner) is { } nested)
                return nested;
        }

        return null;
    }

    private static ItemMotion Flatten(NPlugDyna_SKinematicConstraint c) =>
        new(
            c.TransAxis.ToString(),
            c.TransMin,
            c.TransMax,
            Steps(c.TransAnimFunc),
            c.RotAxis.ToString(),
            c.AngleMinDeg,
            c.AngleMaxDeg,
            Steps(c.RotAnimFunc));

    private static IReadOnlyList<MotionStep> Steps(NPlugDyna_SKinematicConstraint.AnimFunc? func) =>
        (func?.SubFuncs ?? [])
            .Select(s => new MotionStep(s.Ease.ToString(), s.Reverse, s.Duration.TotalMilliseconds))
            .ToArray();
}

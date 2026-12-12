using GBX.NET;
using GBX.NET.Engines.Game;
using GBX.NET.Engines.Plug;
using GBX.NET.Engines.Scene;
using GBX.NET.Inputs;
using GBX.NET.ZLib;
using Tm2020Mcp.Maps;

namespace Tm2020Mcp.Ghosts;

/// <summary>
/// Reads the car path out of .Ghost.Gbx and .Replay.Gbx files. Needs no running game. The rules for
/// which recorded entity is the player's car live in <see cref="GhostPath.From"/>; this class only
/// flattens what GBX.NET decodes.
/// </summary>
public sealed class GhostReader
{
    /// <summary>The record data class of a car (CSceneVehicleVis).</summary>
    private const uint VehicleClassId = 0x0A018000;

    private static readonly Lock ZLibGate = new();
    private static bool _zlibReady;

    /// <summary>Ghost record data is zlib-compressed; GBX.NET needs this set once, globally.</summary>
    private static void EnsureZLib()
    {
        if (_zlibReady)
            return;

        lock (ZLibGate)
        {
            if (_zlibReady)
                return;

            Gbx.ZLib = new ZLib();
            _zlibReady = true;
        }
    }

    /// <summary>One path per ghost: a ghost file holds one, a replay can hold several.</summary>
    public IReadOnlyList<GhostPath> Read(string path)
    {
        MapGbxReader.EnsureLzo();
        EnsureZLib();

        var node = Gbx.ParseNode(path);
        var ghosts = node switch
        {
            CGameCtnGhost ghost => [ghost],
            CGameCtnReplayRecord replay => replay.GetGhosts().ToArray(),
            _ => throw new InvalidDataException($"{Path.GetFileName(path)} is neither a ghost nor a replay."),
        };

        return ghosts.Select(ToPath).ToArray();
    }

    private static GhostPath ToPath(CGameCtnGhost ghost) =>
        GhostPath.From(
            ghost.Validate_ChallengeUid,
            ghost.RaceTime?.TotalMilliseconds,
            Entities(ghost.RecordData),
            (ghost.PlayerInputs ?? [])
                .SelectMany(p => p.Inputs ?? [])
                .Where(i => i is RespawnTM2020 or Respawn { Pressed: true })
                .Select(i => i.Time.TotalMilliseconds)
                .Order()
                .ToArray());

    private static IReadOnlyList<GhostEntity>? Entities(CPlugEntRecordData? record)
    {
        if (record is null)
            return null;

        return record.EntList
            .Select(e => new GhostEntity(
                IsCar: e.Type >= 0 && e.Type < record.EntRecordDescs.Length
                    && record.EntRecordDescs[e.Type].ClassId == VehicleClassId,
                e.U04,
                e.SceneUId,
                e.Samples
                    .OfType<CSceneVehicleVis.EntRecordDelta>()
                    .Select(s => new GhostSample(
                        s.Time.TotalMilliseconds,
                        new Vector3(s.Position.X, s.Position.Y, s.Position.Z),
                        s.Speed,
                        new Vector3(s.Velocity.X, s.Velocity.Y, s.Velocity.Z),
                        s.IsGroundContact,
                        s.IsTopContact,
                        s.ReactorBoostLvl != CSceneVehicleVis.ReactorBoostLvl.None,
                        s.SimulationTimeCoef))
                    .ToArray(),
                e.Samples2
                    .Select(d => new GhostEvent(
                        d.Time.TotalMilliseconds,
                        d.Data.Length >= 8 ? BitConverter.ToInt32(d.Data, 4) : null))
                    .ToArray()))
            .ToArray();
    }
}
